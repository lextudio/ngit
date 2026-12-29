/*
 * Copyright (C) 2011-2013, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using CheckoutConflictException = NGit.Errors.CheckoutConflictException;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RepositoryState = NGit.RepositoryState;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * A class used to execute a {@code Reset} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-reset.html"
 *      >Git documentation about Reset</a>
 */
public class ResetCommand : GitCommand<Ref> {
	/*
	 * Kind of reset
	 */
	public class ResetType : Sharpen.Enum {
		/*
		 * Just change the ref, the index and workdir are not changed.
		 */
		public static readonly ResetType SOFT = (ResetType)new ResetType().Init("SOFT", 0);

		/*
		 * Change the ref and the index, the workdir is not changed.
		 */
		public static readonly ResetType MIXED = (ResetType)new ResetType().Init("MIXED", 1);

		/*
		 * Change the ref, the index and the workdir
		 */
		public static readonly ResetType HARD = (ResetType)new ResetType().Init("HARD", 2);

		/*
		 * Resets the index and updates the files in the working tree that are
		 * different between respective commit and HEAD, but keeps those which
		 * are different between the index and working tree
		 */
		public static readonly ResetType MERGE = (ResetType)new ResetType().Init("MERGE", 3);

		// TODO not implemented yet
		/*
		 * Change the ref, the index and the workdir that are different between
		 * respective commit and HEAD
		 */
		public static readonly ResetType KEEP = (ResetType)new ResetType().Init("KEEP", 4);

		private static readonly ResetType[] values_ = { SOFT, MIXED, HARD, MERGE, KEEP };

		public static ResetType[] Values() {
			return (ResetType[])values_.Clone();
		}

		public static ResetType ValueOf(string name) {
			return (ResetType)Sharpen.Enum.ValueOf(typeof(ResetType), name);
		}
	}

	// We need to be able to distinguish whether the caller set the ref
	// explicitly or not, so we apply the default (HEAD) only later.
	private string @ref = null;

	private ResetCommand.ResetType mode;

	private Collection<string> filepaths = new ArrayList<string>();

	private bool isReflogDisabled;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/*
	 * <p>
	 * Constructor for ResetCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public ResetCommand(Repository repo) : base(repo) {
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Reset} command. Each instance of this class should
	 * only be used for one invocation of the command. Don't call this method
	 * twice on an instance.
	 */
	public override Ref Call() {
		CheckCallable();
		try {
			RepositoryState state = repo.GetRepositoryState();
			bool merging = state.Equals(RepositoryState.MERGING) || state.Equals(RepositoryState.MERGING_RESOLVED);
			bool cherryPicking = state.Equals(RepositoryState.CHERRY_PICKING) || state.Equals(RepositoryState.CHERRY_PICKING_RESOLVED);
			bool reverting = state.Equals(RepositoryState.REVERTING) || state.Equals(RepositoryState.REVERTING_RESOLVED);
			ObjectId commitId = ResolveRefToCommitId();
			// When ref is explicitly specified, it has to resolve
			if (@ref != null && commitId == null) {
				// @TODO throw an InvalidRefNameException. We can't do that
				// now because this would break the API
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().invalidRefName, @ref));
			}
			ObjectId commitTree;
			if (commitId != null) {
				commitTree = ParseCommit(commitId).GetTree();
			}
			else {
				commitTree = null;
			}
			if (!filepaths.IsEmpty()) {
				// reset [commit] -- paths
				ResetIndexForPaths(commitTree);
				SetCallable(false);
				return repo.ExactRef(Constants.HEAD);
			}
			Ref result;
			if (commitId != null) {
				// write the ref
				RefUpdate ru = repo.UpdateRef(Constants.HEAD);
				ru.SetNewObjectId(commitId);
				string refName = Repository.ShortenRefName(GetRefOrHEAD());
				if (isReflogDisabled) {
					ru.DisableRefLog();
				}
				else {
					string message = refName + ": updating " + Constants.HEAD;
					//$NON-NLS-1$
					ru.SetRefLogMessage(message, false);
				}
				if (ru.ForceUpdate() == RefUpdate.Result.LOCK_FAILURE) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotLock, ru.GetName()));
				}
				ObjectId origHead = ru.GetOldObjectId();
				if (origHead != null) {
					repo.WriteOrigHead(origHead);
				}
			}
			result = repo.ExactRef(Constants.HEAD);
			if (mode == null) {
				mode = ResetCommand.ResetType.MIXED;
			}
			switch (mode.Ordinal()) {
			case 2 /* HARD */:
				CheckoutIndex(commitTree);
				break;
			case 1 /* MIXED */:
				ResetIndex(commitTree);
				break;
			case 0 /* SOFT */:
				// do nothing, only the ref was changed
				break;
			case 4 /* KEEP */:
			// TODO
			case 3 /* MERGE */:
				// TODO
				throw new System.NotSupportedException();
			}
			if (mode != ResetCommand.ResetType.SOFT) {
				if (merging) {
					ResetMerge();
				}
				else if (cherryPicking) {
					ResetCherryPick();
				}
				else if (reverting) {
					ResetRevert();
				}
				else if (repo.ReadSquashCommitMsg() != null) {
					repo.WriteSquashCommitMsg(null);
				}
			}
			SetCallable(false);
			return result;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionCaughtDuringExecutionOfResetCommand, e.Message), e);
		}
	}

	private RevCommit ParseCommit(ObjectId commitId) {
		try {
			using (RevWalk rw = new RevWalk(repo))
			{
				return rw.ParseCommit(commitId);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotReadCommit, commitId.ToString()), e);
		}
	}

	private ObjectId ResolveRefToCommitId() {
		try {
			return repo.Resolve(GetRefOrHEAD() + "^{commit}");
			//$NON-NLS-1$
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotRead, GetRefOrHEAD()), e);
		}
	}

	/*
	 * Set the name of the <code>Ref</code> to reset to
	 *
	 * @param ref
	 *            the ref to reset to, defaults to HEAD if not specified
	 * @return this instance
	 */
	public virtual ResetCommand SetRef(string @ref) {
		this.@ref = @ref;
		return this;
	}

	/*
	 * Set the reset mode
	 *
	 * @param mode
	 *            the mode of the reset command
	 * @return this instance
	 */
	public virtual ResetCommand SetMode(ResetCommand.ResetType mode) {
		if (!filepaths.IsEmpty()) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "[--mixed | --soft | --hard]", "<paths>..."));
		}
		//$NON-NLS-1$ //$NON-NLS-2$
		this.mode = mode;
		return this;
	}

	/*
	 * Repository relative path of file or directory to reset
	 *
	 * @param path
	 *            repository-relative path of file/directory to reset (with
	 *            <code>/</code> as separator)
	 * @return this instance
	 */
	public virtual ResetCommand AddPath(string path) {
		if (mode != null) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "<paths>...", "[--mixed | --soft | --hard]"));
		}
		//$NON-NLS-1$
		filepaths.Add(path);
		return this;
	}

	/*
	 * Whether to disable reflog
	 *
	 * @param disable
	 *            if {@code true} disables writing a reflog entry for this reset
	 *            command
	 * @return this instance
	 * @since 4.5
	 */
	public virtual ResetCommand DisableRefLog(bool disable) {
		this.isReflogDisabled = disable;
		return this;
	}

	/*
	 * Whether reflog is disabled
	 *
	 * @return {@code true} if writing reflog is disabled for this reset command
	 * @since 4.5
	 */
	public virtual bool IsReflogDisabled() {
		return this.isReflogDisabled;
	}

	private string GetRefOrHEAD() {
		if (@ref != null) {
			return @ref;
		}
		return Constants.HEAD;
	}

	/*
	 * The progress monitor associated with the reset operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return {@code this}
	 * @since 4.11
	 */
	public virtual ResetCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	private void ResetIndexForPaths(ObjectId commitTree) {
		DirCache dc = null;
		try {
			using (TreeWalk tw = new TreeWalk(repo))
			{
				dc = repo.LockDirCache();
				DirCacheBuilder builder = dc.Builder();
				tw.AddTree(new DirCacheBuildIterator(builder));
				if (commitTree != null) {
					tw.AddTree(commitTree);
				}
				else {
					tw.AddTree(new EmptyTreeIterator());
				}
				tw.SetFilter(PathFilterGroup.CreateFromStrings(filepaths));
				tw.SetRecursive(true);
				while (tw.Next()) {
					CanonicalTreeParser tree = tw.GetTree<CanonicalTreeParser>(1, typeof(CanonicalTreeParser));
					// only keep file in index if it's in the commit
					if (tree != null) {
						// revert index to commit
						DirCacheEntry entry = new DirCacheEntry(tw.GetRawPath());
						entry.SetFileMode(tree.GetEntryFileMode());
						entry.SetObjectId(tree.GetEntryObjectId());
						builder.Add(entry);
					}
				}
				builder.Commit();
			}
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
		finally {
			if (dc != null) {
				dc.Unlock();
			}
		}
	}

	private void ResetIndex(ObjectId commitTree) {
		DirCache dc = repo.LockDirCache();
		try {
			using (TreeWalk walk = new TreeWalk(repo))
			{
				DirCacheBuilder builder = dc.Builder();
				if (commitTree != null) {
					walk.AddTree(commitTree);
				}
				else {
					walk.AddTree(new EmptyTreeIterator());
				}
				walk.AddTree(new DirCacheIterator(dc));
				walk.SetRecursive(true);
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						// Not in commit, don't add to new index
						continue;
					}
					DirCacheEntry entry = new DirCacheEntry(walk.GetRawPath());
					entry.SetFileMode(cIter.GetEntryFileMode());
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					DirCacheIterator dcIter = walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
					if (dcIter != null && dcIter.IdEqual(cIter)) {
						DirCacheEntry indexEntry = dcIter.GetDirCacheEntry();
						entry.SetLastModified(indexEntry.GetLastModifiedInstant());
						entry.SetLength(indexEntry.GetLength());
					}
					builder.Add(entry);
				}
				builder.Commit();
			}
		}
		finally {
			dc.Unlock();
		}
	}

	private void CheckoutIndex(ObjectId commitTree) {
		DirCache dc = repo.LockDirCache();
		try {
			DirCacheCheckout checkout = new DirCacheCheckout(repo, dc, commitTree);
			checkout.SetFailOnConflict(false);
			checkout.SetProgressMonitor(monitor);
			try {
				checkout.Checkout();
			}
			catch (CheckoutConflictException cce) {
				throw new global::NGit.Api.Errors.CheckoutConflictException(checkout.GetConflicts(), cce);
			}
		}
		finally {
			dc.Unlock();
		}
	}

	private void ResetMerge() {
		repo.WriteMergeHeads((List<ObjectId>)null);
		repo.WriteMergeCommitMsg(null);
	}

	private void ResetCherryPick() {
		repo.WriteCherryPickHead(null);
		repo.WriteMergeCommitMsg(null);
	}

	private void ResetRevert() {
		repo.WriteRevertHead(null);
		repo.WriteMergeCommitMsg(null);
	}

	public override string ToString() {
		return "ResetCommand [repo=" + repo + ", ref=" + @ref + ", mode=" + mode + ", isReflogDisabled=" + Strings.Of(isReflogDisabled) + ", filepaths=" + filepaths + "]";
	}
}
