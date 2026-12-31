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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RefUpdate = NGit.RefUpdate;
using RepositoryState = NGit.RepositoryState;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// A class used to execute a <c>Reset</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-reset.html"/>
public class ResetCommand : GitCommand<IRef> {
	/// <summary>Kind of reset</summary>
	public class ResetType : Sharpen.Enum {
		/// <summary>Just change the ref, the index and workdir are not changed.</summary>
		[Sharpen.JavaName("SOFT")] public static readonly ResetType Soft = (ResetType)new ResetType().Init("SOFT", 0);

		/// <summary>Change the ref and the index, the workdir is not changed.</summary>
		[Sharpen.JavaName("MIXED")] public static readonly ResetType Mixed = (ResetType)new ResetType().Init("MIXED", 1);

		/// <summary>Change the ref, the index and the workdir</summary>
		[Sharpen.JavaName("HARD")] public static readonly ResetType Hard = (ResetType)new ResetType().Init("HARD", 2);

		/// <summary>
		/// Resets the index and updates the files in the working tree that are
		/// different between respective commit and HEAD, but keeps those which
		/// are different between the index and working tree
		/// </summary>
		[Sharpen.JavaName("MERGE")] public static readonly ResetType Merge = (ResetType)new ResetType().Init("MERGE", 3);

		// TODO not implemented yet
		/// <summary>
		/// Change the ref, the index and the workdir that are different between
		/// respective commit and HEAD
		/// </summary>
		[Sharpen.JavaName("KEEP")] public static readonly ResetType Keep = (ResetType)new ResetType().Init("KEEP", 4);

		private static readonly ResetType[] values_ = { Soft, Mixed, Hard, Merge, Keep };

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

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Constructor for ResetCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public ResetCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Executes the <c>Reset</c> command. Each instance of this class should
	/// only be used for one invocation of the command. Don't call this method
	/// twice on an instance.
	/// </summary>
	public override IRef Call() {
		CheckCallable();
		try {
			RepositoryState state = repo.RepositoryState;
			bool merging = state.Equals(RepositoryState.Merging) || state.Equals(RepositoryState.MergingResolved);
			bool cherryPicking = state.Equals(RepositoryState.CherryPicking) || state.Equals(RepositoryState.CherryPickingResolved);
			bool reverting = state.Equals(RepositoryState.Reverting) || state.Equals(RepositoryState.RevertingResolved);
			ObjectId commitId = ResolveRefToCommitId();
			// When ref is explicitly specified, it has to resolve
			if (@ref != null && commitId == null) {
				// @TODO throw an InvalidRefNameException. We can't do that
				// now because this would break the API
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().invalidRefName, @ref));
			}
			ObjectId commitTree;
			if (commitId != null) {
				commitTree = ParseCommit(commitId).Tree;
			}
			else {
				commitTree = null;
			}
			if (!filepaths.IsEmpty()) {
				// reset [commit] -- paths
				ResetIndexForPaths(commitTree);
				SetCallable(false);
				return repo.ExactRef(Constants.Head);
			}
			IRef result;
			if (commitId != null) {
				// write the ref
				RefUpdate ru = repo.UpdateRef(Constants.Head);
				ru.SetNewObjectId(commitId);
				string refName = global::NGit.Repository.ShortenRefName(RefOrHEAD);
				if (isReflogDisabled) {
					ru.DisableRefLog();
				}
				else {
					string message = refName + ": updating " + Constants.Head;
					//$NON-NLS-1$
					ru.SetRefLogMessage(message, false);
				}
				if (ru.ForceUpdate() == RefUpdate.Result.LockFailure) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotLock, ru.Name));
				}
				ObjectId origHead = ru.OldObjectId;
				if (origHead != null) {
					repo.WriteOrigHead(origHead);
				}
			}
			result = repo.ExactRef(Constants.Head);
			if (mode == null) {
				mode = ResetCommand.ResetType.Mixed;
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
			if (mode != ResetCommand.ResetType.Soft) {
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
			return repo.Resolve(RefOrHEAD + "^{commit}");
			//$NON-NLS-1$
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotRead, RefOrHEAD), e);
		}
	}

	/// <summary>Set the name of the <c>Ref</c> to reset to</summary>
	/// <param name="ref">the ref to reset to, defaults to HEAD if not specified</param>
	/// <returns>this instance</returns>
	public virtual ResetCommand SetRef(string @ref) {
		this.@ref = @ref;
		return this;
	}

	/// <summary>Set the reset mode</summary>
	/// <param name="mode">the mode of the reset command</param>
	/// <returns>this instance</returns>
	public virtual ResetCommand SetMode(ResetCommand.ResetType mode) {
		if (!filepaths.IsEmpty()) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "[--mixed | --soft | --hard]", "<paths>..."));
		}
		//$NON-NLS-1$ //$NON-NLS-2$
		this.mode = mode;
		return this;
	}

	/// <summary>Repository relative path of file or directory to reset</summary>
	/// <param name="path">
	/// repository-relative path of file/directory to reset (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns>this instance</returns>
	public virtual ResetCommand AddPath(string path) {
		if (mode != null) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "<paths>...", "[--mixed | --soft | --hard]"));
		}
		//$NON-NLS-1$
		filepaths.Add(path);
		return this;
	}

	/// <summary>Whether to disable reflog</summary>
	/// <param name="disable">
	/// if <c>true</c> disables writing a reflog entry for this reset
	///            command
	/// </param>
	/// <returns>this instance</returns>
	public virtual ResetCommand DisableRefLog(bool disable) {
		this.isReflogDisabled = disable;
		return this;
	}

	/// <summary>Whether reflog is disabled</summary>
	/// <value><c>true</c> if writing reflog is disabled for this reset command</value>
	public virtual bool IsReflogDisabled => this.isReflogDisabled;

	private string RefOrHEAD {
		get {
			if (@ref != null) {
				return @ref;
			}
			return Constants.Head;
		}
	}

	/// <summary>
	/// The progress monitor associated with the reset operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual ResetCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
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
				tw.Filter = PathFilterGroup.CreateFromStrings(filepaths);
				tw.IsRecursive = true;
				while (tw.Next()) {
					CanonicalTreeParser tree = tw.GetTree<CanonicalTreeParser>(1, typeof(CanonicalTreeParser));
					// only keep file in index if it's in the commit
					if (tree != null) {
						// revert index to commit
						DirCacheEntry entry = new DirCacheEntry(tw.RawPath);
						entry.FileMode = tree.EntryFileMode;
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
				walk.IsRecursive = true;
				while (walk.Next()) {
					AbstractTreeIterator cIter = walk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
					if (cIter == null) {
						// Not in commit, don't add to new index
						continue;
					}
					DirCacheEntry entry = new DirCacheEntry(walk.RawPath);
					entry.FileMode = cIter.EntryFileMode;
					entry.SetObjectIdFromRaw(cIter.IdBuffer(), cIter.IdOffset());
					DirCacheIterator dcIter = walk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
					if (dcIter != null && dcIter.IdEqual(cIter)) {
						DirCacheEntry indexEntry = dcIter.DirCacheEntry;
						entry.SetLastModified(indexEntry.LastModifiedInstant);
						entry.Length = indexEntry.Length;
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
				throw new global::NGit.Api.Errors.CheckoutConflictException(checkout.Conflicts, cce);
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
