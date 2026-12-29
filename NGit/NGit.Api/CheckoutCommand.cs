/*
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com>
 * Copyright (C) 2011, 2023 Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Checkout = NGit.Dircache.Checkout;
using CheckoutConflictException = NGit.Errors.CheckoutConflictException;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using DirCache = NGit.Dircache.DirCache;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheEditor = NGit.Dircache.DirCacheEditor;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileMode = NGit.FileMode;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathException = NGit.Errors.UnmergedPathException;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/*
 * Checkout a branch to the working tree.
 * <p>
 * Examples (<code>git</code> is a {@link org.eclipse.jgit.api.Git} instance):
 * <p>
 * Check out an existing branch:
 *
 * <pre>
 * git.checkout().setName(&quot;feature&quot;).call();
 * </pre>
 * <p>
 * Check out paths from the index:
 *
 * <pre>
 * git.checkout().addPath(&quot;file1.txt&quot;).addPath(&quot;file2.txt&quot;).call();
 * </pre>
 * <p>
 * Check out a path from a commit:
 *
 * <pre>
 * git.checkout().setStartPoint(&quot;HEAD&circ;&quot;).addPath(&quot;file1.txt&quot;).call();
 * </pre>
 *
 * <p>
 * Create a new branch and check it out:
 *
 * <pre>
 * git.checkout().setCreateBranch(true).setName(&quot;newbranch&quot;).call();
 * </pre>
 * <p>
 * Create a new tracking branch for a remote branch and check it out:
 *
 * <pre>
 * git.checkout().setCreateBranch(true).setName(&quot;stable&quot;)
 * 		.setUpstreamMode(SetupUpstreamMode.SET_UPSTREAM)
 * 		.setStartPoint(&quot;origin/stable&quot;).call();
 * </pre>
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-checkout.html" >Git
 *      documentation about Checkout</a>
 */
public class CheckoutCommand : GitCommand<Ref> {
	/*
	 * Stage to check out, see {@link CheckoutCommand#setStage(Stage)}.
	 */
	public class Stage : Sharpen.Enum {
		/*
		 * Base stage (#1)
		 */
		public static readonly Stage BASE = (Stage)new Stage(DirCacheEntry.STAGE_1).Init("BASE", 0);

		/*
		 * Ours stage (#2)
		 */
		public static readonly Stage OURS = (Stage)new Stage(DirCacheEntry.STAGE_2).Init("OURS", 1);

		/*
		 * Theirs stage (#3)
		 */
		public static readonly Stage THEIRS = (Stage)new Stage(DirCacheEntry.STAGE_3).Init("THEIRS", 2);

		private static readonly Stage[] values_ = { BASE, OURS, THEIRS };

		public static Stage[] Values() {
			return (Stage[])values_.Clone();
		}

		public static Stage ValueOf(string name) {
			return (Stage)Sharpen.Enum.ValueOf(typeof(Stage), name);
		}

		internal readonly int number;

		internal Stage(int number) {
			this.number = number;
		}
	}

	private string name;

	private bool forceRefUpdate = false;

	private bool forced = false;

	private bool createBranch = false;

	private bool orphan = false;

	private CreateBranchCommand.SetupUpstreamMode upstreamMode;

	private string startPoint = null;

	private RevCommit startCommit;

	private CheckoutCommand.Stage checkoutStage = null;

	private CheckoutResult status;

	private List<string> paths;

	private bool checkoutAllPaths;

	private Set<string> actuallyModifiedPaths;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/*
	 * Constructor for CheckoutCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal CheckoutCommand(Repository repo) : base(repo) {
		this.paths = new ArrayList<string>();
	}

	public override Ref Call() {
		CheckCallable();
		try {
			ProcessOptions();
			if (checkoutAllPaths || !paths.IsEmpty()) {
				CheckoutPaths();
				status = new CheckoutResult(CheckoutResult.Status.OK, paths);
				SetCallable(false);
				return null;
			}
			if (createBranch) {
				using (Git git = new Git(repo))
				{
					CreateBranchCommand command = git.BranchCreate();
					command.SetName(name);
					if (startCommit != null) {
						command.SetStartPoint(startCommit);
					}
					else {
						command.SetStartPoint(startPoint);
					}
					if (upstreamMode != null) {
						command.SetUpstreamMode(upstreamMode);
					}
					command.Call();
				}
			}
			Ref headRef = repo.ExactRef(Constants.HEAD);
			if (headRef == null) {
				// TODO Git CLI supports checkout from unborn branch, we should
				// also allow this
				throw new System.NotSupportedException(JGitText.Get().cannotCheckoutFromUnbornBranch);
			}
			string shortHeadRef = GetShortBranchName(headRef);
			string refLogMessage = "checkout: moving from " + shortHeadRef;
			//$NON-NLS-1$
			ObjectId branch;
			if (orphan) {
				if (startPoint == null && startCommit == null) {
					RefUpdate.Result r = repo.UpdateRef(Constants.HEAD).Link(GetBranchName());
					if (!EnumSet.Of<RefUpdate.Result>(RefUpdate.Result.NEW, RefUpdate.Result.FORCED).Contains(r)) {
						throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutUnexpectedResult, r.Name()));
					}
					this.status = CheckoutResult.NOT_TRIED_RESULT;
					return repo.ExactRef(Constants.HEAD);
				}
				branch = GetStartPointObjectId();
			}
			else {
				branch = repo.Resolve(name);
				if (branch == null) {
					throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, name));
				}
			}
			RevCommit headCommit = null;
			RevCommit newCommit = null;
			using (RevWalk revWalk = new RevWalk(repo))
			{
				AnyObjectId headId = headRef.GetObjectId();
				headCommit = headId == null ? null : revWalk.ParseCommit(headId);
				newCommit = revWalk.ParseCommit(branch);
			}
			RevTree headTree = headCommit == null ? null : headCommit.GetTree();
			DirCacheCheckout dco;
			DirCache dc = repo.LockDirCache();
			try {
				dco = new DirCacheCheckout(repo, headTree, dc, newCommit.GetTree());
				dco.SetFailOnConflict(true);
				dco.SetForce(forced);
				if (forced) {
					dco.SetFailOnConflict(false);
				}
				dco.SetProgressMonitor(monitor);
				try {
					dco.Checkout();
				}
				catch (CheckoutConflictException e) {
					status = new CheckoutResult(CheckoutResult.Status.CONFLICTS, dco.GetConflicts());
					throw new global::NGit.Api.Errors.CheckoutConflictException(dco.GetConflicts(), e);
				}
			}
			finally {
				dc.Unlock();
			}
			Ref @ref = repo.FindRef(name);
			if (@ref != null && !@ref.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
				@ref = null;
			}
			string toName = Repository.ShortenRefName(name);
			RefUpdate refUpdate = repo.UpdateRef(Constants.HEAD, @ref == null);
			refUpdate.SetForceUpdate(forceRefUpdate);
			refUpdate.SetRefLogMessage(refLogMessage + " to " + toName, false);
			//$NON-NLS-1$
			RefUpdate.Result updateResult;
			if (@ref != null) {
				updateResult = refUpdate.Link(@ref.GetName());
			}
			else if (orphan) {
				updateResult = refUpdate.Link(GetBranchName());
				@ref = repo.ExactRef(Constants.HEAD);
			}
			else {
				refUpdate.SetNewObjectId(newCommit);
				updateResult = refUpdate.ForceUpdate();
			}
			SetCallable(false);
			bool ok = false;
			switch (updateResult.Ordinal()) {
			case 3 /* NEW */:
				ok = true;
				break;
			case 2 /* NO_CHANGE */:
			case 5 /* FAST_FORWARD */:
			case 4 /* FORCED */:
				ok = true;
				break;
			default:
				break;
			}
			if (!ok) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutUnexpectedResult, updateResult.Name()));
			}
			if (!dco.GetToBeDeleted().IsEmpty()) {
				status = new CheckoutResult(CheckoutResult.Status.NONDELETED, dco.GetToBeDeleted(), new ArrayList<string>(dco.GetUpdated().KeySet()), dco.GetRemoved());
			}
			else {
				status = new CheckoutResult(new ArrayList<string>(dco.GetUpdated().KeySet()), dco.GetRemoved());
			}
			return @ref;
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
		finally {
			if (status == null) {
				status = CheckoutResult.ERROR_RESULT;
			}
		}
	}

	private string GetShortBranchName(Ref headRef) {
		if (headRef.IsSymbolic()) {
			return Repository.ShortenRefName(headRef.GetTarget().GetName());
		}
		// Detached HEAD. Every non-symbolic ref in the ref database has an
		// object id, so this cannot be null.
		ObjectId id = headRef.GetObjectId();
		if (id == null) {
			throw new System.NullReferenceException();
		}
		return id.GetName();
	}

	/*
	 * Set progress monitor
	 *
	 * @param monitor
	 *            a progress monitor
	 * @return this instance
	 * @since 4.11
	 */
	public virtual CheckoutCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Add a single slash-separated path to the list of paths to check out. To
	 * check out all paths, use {@link #setAllPaths(boolean)}.
	 * <p>
	 * If this option is set, neither the {@link #setCreateBranch(boolean)} nor
	 * {@link #setName(String)} option is considered. In other words, these
	 * options are exclusive.
	 *
	 * @param path
	 *            path to update in the working tree and index (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 */
	public virtual CheckoutCommand AddPath(string path) {
		CheckCallable();
		this.paths.Add(path);
		return this;
	}

	/*
	 * Add multiple slash-separated paths to the list of paths to check out. To
	 * check out all paths, use {@link #setAllPaths(boolean)}.
	 * <p>
	 * If this option is set, neither the {@link #setCreateBranch(boolean)} nor
	 * {@link #setName(String)} option is considered. In other words, these
	 * options are exclusive.
	 *
	 * @param p
	 *            paths to update in the working tree and index (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 * @since 4.6
	 */
	public virtual CheckoutCommand AddPaths(List<string> p) {
		CheckCallable();
		this.paths.AddAll(p);
		return this;
	}

	/*
	 * Set whether to checkout all paths.
	 * <p>
	 * This options should be used when you want to do a path checkout on the
	 * entire repository and so calling {@link #addPath(String)} is not possible
	 * since empty paths are not allowed.
	 * <p>
	 * If this option is set, neither the {@link #setCreateBranch(boolean)} nor
	 * {@link #setName(String)} option is considered. In other words, these
	 * options are exclusive.
	 *
	 * @param all
	 *            <code>true</code> to checkout all paths, <code>false</code>
	 *            otherwise
	 * @return {@code this}
	 * @since 2.0
	 */
	public virtual CheckoutCommand SetAllPaths(bool all) {
		checkoutAllPaths = all;
		return this;
	}

	/*
	 * Checkout paths into index and working directory, firing a
	 * {@link org.eclipse.jgit.events.WorkingTreeModifiedEvent} if the working
	 * tree was modified.
	 *
	 * @return this instance
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.api.errors.RefNotFoundException
	 *             if {@code Ref} couldn't be resolved
	 */
	protected internal virtual CheckoutCommand CheckoutPaths() {
		actuallyModifiedPaths = new HashSet<string>();
		Checkout checkout = (new Checkout(repo)).SetRecursiveDeletion(true);
		DirCache dc = repo.LockDirCache();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			using (TreeWalk treeWalk = new TreeWalk(repo, revWalk.GetObjectReader()))
			{
				treeWalk.SetRecursive(true);
				if (!checkoutAllPaths) {
					treeWalk.SetFilter(PathFilterGroup.CreateFromStrings(paths));
				}
				if (IsCheckoutIndex()) {
					CheckoutPathsFromIndex(treeWalk, dc, checkout);
				}
				else {
					RevCommit commit = revWalk.ParseCommit(GetStartPointObjectId());
					CheckoutPathsFromCommit(treeWalk, dc, commit, checkout);
				}
			}
		}
		finally {
			try {
				dc.Unlock();
			}
			finally {
				WorkingTreeModifiedEvent @event = new WorkingTreeModifiedEvent(actuallyModifiedPaths, null);
				actuallyModifiedPaths = null;
				if (!@event.IsEmpty()) {
					repo.FireEvent<WorkingTreeModifiedListener>(@event);
				}
			}
		}
		return this;
	}

	internal sealed class PathEdit_1 : DirCacheEditor.PathEdit {
		internal PathEdit_1(CheckoutCommand outer_, ObjectReader val_r, Checkout val_checkout, string val_path, CoreConfig.EolStreamType val_eolStreamType, string val_filterCommand, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_r = val_r;
			this.val_checkout = val_checkout;
			this.val_path = val_path;
			this.val_eolStreamType = val_eolStreamType;
			this.val_filterCommand = val_filterCommand;
		}

		public override void Apply(DirCacheEntry ent) {
			int stage = ent.GetStage();
			if (stage > DirCacheEntry.STAGE_0) {
				if (outer_.checkoutStage != null) {
					if (stage == outer_.checkoutStage.number) {
						outer_.CheckoutPath(ent, val_r, val_checkout, val_path, new DirCacheCheckout.CheckoutMetadata(val_eolStreamType, val_filterCommand));
						outer_.actuallyModifiedPaths.Add(val_path);
					}
				}
				else {
					UnmergedPathException e = new UnmergedPathException(ent);
					throw new JGitInternalException(e.Message, e);
				}
			}
			else {
				outer_.CheckoutPath(ent, val_r, val_checkout, val_path, new DirCacheCheckout.CheckoutMetadata(val_eolStreamType, val_filterCommand));
				outer_.actuallyModifiedPaths.Add(val_path);
			}
		}

		internal readonly ObjectReader val_r;

		internal readonly Checkout val_checkout;

		internal readonly string val_path;

		internal readonly CoreConfig.EolStreamType val_eolStreamType;

		internal readonly string val_filterCommand;

		internal readonly CheckoutCommand outer_;
	}

	private void CheckoutPathsFromIndex(TreeWalk treeWalk, DirCache dc, Checkout checkout) {
		DirCacheIterator dci = new DirCacheIterator(dc);
		treeWalk.AddTree(dci);
		string previousPath = null;
		ObjectReader r = treeWalk.GetObjectReader();
		DirCacheEditor editor = dc.Editor();
		while (treeWalk.Next()) {
			string path = treeWalk.GetPathString();
			// Only add one edit per path
			if (path.Equals(previousPath)) {
				continue;
			}
			CoreConfig.EolStreamType eolStreamType = treeWalk.GetEolStreamType(TreeWalk.OperationType.CHECKOUT_OP);
			string filterCommand = treeWalk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_SMUDGE);
			editor.Add(new PathEdit_1(this, r, checkout, path, eolStreamType, filterCommand, path));
			previousPath = path;
		}
		editor.Commit();
	}

	internal sealed class PathEdit_2 : DirCacheEditor.PathEdit {
		internal PathEdit_2(CheckoutCommand outer_, ObjectId val_blobId, FileMode val_mode, ObjectReader val_r, Checkout val_checkout, string val_path, CoreConfig.EolStreamType val_eolStreamType, string val_filterCommand, string base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_blobId = val_blobId;
			this.val_mode = val_mode;
			this.val_r = val_r;
			this.val_checkout = val_checkout;
			this.val_path = val_path;
			this.val_eolStreamType = val_eolStreamType;
			this.val_filterCommand = val_filterCommand;
		}

		public override void Apply(DirCacheEntry ent) {
			if (ent.GetStage() != DirCacheEntry.STAGE_0) {
				// A checkout on a conflicting file stages the checked
				// out file and resolves the conflict.
				ent.SetStage(DirCacheEntry.STAGE_0);
			}
			ent.SetObjectId(val_blobId);
			ent.SetFileMode(val_mode);
			outer_.CheckoutPath(ent, val_r, val_checkout, val_path, new DirCacheCheckout.CheckoutMetadata(val_eolStreamType, val_filterCommand));
			outer_.actuallyModifiedPaths.Add(val_path);
		}

		internal readonly ObjectId val_blobId;

		internal readonly FileMode val_mode;

		internal readonly ObjectReader val_r;

		internal readonly Checkout val_checkout;

		internal readonly string val_path;

		internal readonly CoreConfig.EolStreamType val_eolStreamType;

		internal readonly string val_filterCommand;

		internal readonly CheckoutCommand outer_;
	}

	private void CheckoutPathsFromCommit(TreeWalk treeWalk, DirCache dc, RevCommit commit, Checkout checkout) {
		treeWalk.AddTree(commit.GetTree());
		ObjectReader r = treeWalk.GetObjectReader();
		DirCacheEditor editor = dc.Editor();
		while (treeWalk.Next()) {
			ObjectId blobId = treeWalk.GetObjectId(0);
			FileMode mode = treeWalk.GetFileMode(0);
			CoreConfig.EolStreamType eolStreamType = treeWalk.GetEolStreamType(TreeWalk.OperationType.CHECKOUT_OP);
			string filterCommand = treeWalk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_SMUDGE);
			string path = treeWalk.GetPathString();
			editor.Add(new PathEdit_2(this, blobId, mode, r, checkout, path, eolStreamType, filterCommand, path));
		}
		editor.Commit();
	}

	private void CheckoutPath(DirCacheEntry entry, ObjectReader reader, Checkout checkout, string path, DirCacheCheckout.CheckoutMetadata checkoutMetadata) {
		try {
			checkout.DoCheckout(entry, checkoutMetadata, reader, path);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, entry.GetPathString()), e);
		}
	}

	private bool IsCheckoutIndex() {
		return startCommit == null && startPoint == null;
	}

	private ObjectId GetStartPointObjectId() {
		if (startCommit != null) {
			return startCommit.GetId();
		}
		string startPointOrHead = (startPoint != null) ? startPoint : Constants.HEAD;
		ObjectId result = repo.Resolve(startPointOrHead);
		if (result == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, startPointOrHead));
		}
		return result;
	}

	private void ProcessOptions() {
		if (((!checkoutAllPaths && paths.IsEmpty()) || orphan) && (name == null || !Repository.IsValidRefName(Constants.R_HEADS + name))) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, name == null ? "<null>" : name));
		}
		//$NON-NLS-1$
		if (orphan) {
			Ref refToCheck = repo.ExactRef(GetBranchName());
			if (refToCheck != null) {
				throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().refAlreadyExists, name));
			}
		}
	}

	private string GetBranchName() {
		if (name.StartsWithOrdinal(Constants.R_REFS)) {
			return name;
		}
		return Constants.R_HEADS + name;
	}

	/*
	 * Specify the name of the branch or commit to check out, or the new branch
	 * name.
	 * <p>
	 * When only checking out paths and not switching branches, use
	 * {@link #setStartPoint(String)} or {@link #setStartPoint(RevCommit)} to
	 * specify from which branch or commit to check out files.
	 * <p>
	 * When {@link #setCreateBranch(boolean)} is set to <code>true</code>, use
	 * this method to set the name of the new branch to create and
	 * {@link #setStartPoint(String)} or {@link #setStartPoint(RevCommit)} to
	 * specify the start point of the branch.
	 *
	 * @param name
	 *            the name of the branch or commit
	 * @return this instance
	 */
	public virtual CheckoutCommand SetName(string name) {
		CheckCallable();
		this.name = name;
		return this;
	}

	/*
	 * Specify whether to create a new branch.
	 * <p>
	 * If <code>true</code> is used, the name of the new branch must be set
	 * using {@link #setName(String)}. The commit at which to start the new
	 * branch can be set using {@link #setStartPoint(String)} or
	 * {@link #setStartPoint(RevCommit)}; if not specified, HEAD is used. Also
	 * see {@link #setUpstreamMode} for setting up branch tracking.
	 *
	 * @param createBranch
	 *            if <code>true</code> a branch will be created as part of the
	 *            checkout and set to the specified start point
	 * @return this instance
	 */
	public virtual CheckoutCommand SetCreateBranch(bool createBranch) {
		CheckCallable();
		this.createBranch = createBranch;
		return this;
	}

	/*
	 * Specify whether to create a new orphan branch.
	 * <p>
	 * If <code>true</code> is used, the name of the new orphan branch must be
	 * set using {@link #setName(String)}. The commit at which to start the new
	 * orphan branch can be set using {@link #setStartPoint(String)} or
	 * {@link #setStartPoint(RevCommit)}; if not specified, HEAD is used.
	 *
	 * @param orphan
	 *            if <code>true</code> a orphan branch will be created as part
	 *            of the checkout to the specified start point
	 * @return this instance
	 * @since 3.3
	 */
	public virtual CheckoutCommand SetOrphan(bool orphan) {
		CheckCallable();
		this.orphan = orphan;
		return this;
	}

	/*
	 * Specify to force the ref update in case of a branch switch.
	 *
	 * In releases prior to 5.2 this method was called setForce() but this name
	 * was misunderstood to implement native git's --force option, which is not
	 * true.
	 *
	 * @param forceRefUpdate
	 *            if <code>true</code> and the branch with the given name
	 *            already exists, the start-point of an existing branch will be
	 *            set to a new start-point; if false, the existing branch will
	 *            not be changed
	 * @return this instance
	 * @since 5.3
	 */
	public virtual CheckoutCommand SetForceRefUpdate(bool forceRefUpdate) {
		CheckCallable();
		this.forceRefUpdate = forceRefUpdate;
		return this;
	}

	/*
	 * Allow a checkout even if the workingtree or index differs from HEAD. This
	 * matches native git's '--force' option.
	 *
	 * JGit releases before 5.2 had a method <code>setForce()</code> offering
	 * semantics different from this new <code>setForced()</code>. This old
	 * semantic can now be found in {@link #setForceRefUpdate(boolean)}
	 *
	 * @param forced
	 *            if set to <code>true</code> then allow the checkout even if
	 *            workingtree or index doesn't match HEAD. Overwrite workingtree
	 *            files and index content with the new content in this case.
	 * @return this instance
	 * @since 5.3
	 */
	public virtual CheckoutCommand SetForced(bool forced) {
		CheckCallable();
		this.forced = forced;
		return this;
	}

	/*
	 * Set the name of the commit that should be checked out.
	 * <p>
	 * When checking out files and this is not specified or <code>null</code>,
	 * the index is used.
	 * <p>
	 * When creating a new branch, this will be used as the start point. If not
	 * specified or <code>null</code>, the current HEAD is used.
	 *
	 * @param startPoint
	 *            commit name to check out
	 * @return this instance
	 */
	public virtual CheckoutCommand SetStartPoint(string startPoint) {
		CheckCallable();
		this.startPoint = startPoint;
		this.startCommit = null;
		CheckOptions();
		return this;
	}

	/*
	 * Set the commit that should be checked out.
	 * <p>
	 * When creating a new branch, this will be used as the start point. If not
	 * specified or <code>null</code>, the current HEAD is used.
	 * <p>
	 * When checking out files and this is not specified or <code>null</code>,
	 * the index is used.
	 *
	 * @param startCommit
	 *            commit to check out
	 * @return this instance
	 */
	public virtual CheckoutCommand SetStartPoint(RevCommit startCommit) {
		CheckCallable();
		this.startCommit = startCommit;
		this.startPoint = null;
		CheckOptions();
		return this;
	}

	/*
	 * When creating a branch with {@link #setCreateBranch(boolean)}, this can
	 * be used to configure branch tracking.
	 *
	 * @param mode
	 *            corresponds to the --track/--no-track options; may be
	 *            <code>null</code>
	 * @return this instance
	 */
	public virtual CheckoutCommand SetUpstreamMode(CreateBranchCommand.SetupUpstreamMode mode) {
		CheckCallable();
		this.upstreamMode = mode;
		return this;
	}

	/*
	 * When checking out the index, check out the specified stage (ours or
	 * theirs) for unmerged paths.
	 * <p>
	 * This can not be used when checking out a branch, only when checking out
	 * the index.
	 *
	 * @param stage
	 *            the stage to check out
	 * @return this
	 */
	public virtual CheckoutCommand SetStage(CheckoutCommand.Stage stage) {
		CheckCallable();
		this.checkoutStage = stage;
		CheckOptions();
		return this;
	}

	/*
	 * Get the result, never <code>null</code>
	 *
	 * @return the result, never <code>null</code>
	 */
	public virtual CheckoutResult GetResult() {
		if (status == null) {
			return CheckoutResult.NOT_TRIED_RESULT;
		}
		return status;
	}

	private void CheckOptions() {
		if (checkoutStage != null && !IsCheckoutIndex()) {
			throw new System.InvalidOperationException(JGitText.Get().cannotCheckoutOursSwitchBranch);
		}
	}
}
