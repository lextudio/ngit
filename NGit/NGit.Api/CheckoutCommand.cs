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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RefAlreadyExistsException = NGit.Api.Errors.RefAlreadyExistsException;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathException = NGit.Errors.UnmergedPathException;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;

/// <summary>Checkout a branch to the working tree.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-checkout.html"/>
/// <remarks>
/// <para>
/// Examples (<c>git</c> is a <see cref="Git"/> instance):
/// </para><para>
/// Check out an existing branch:
///
/// <code>
/// git.checkout().setName(&quot;feature&quot;).call();
/// </code>
/// </para><para>
/// Check out paths from the index:
///
/// <code>
/// git.checkout().addPath(&quot;file1.txt&quot;).addPath(&quot;file2.txt&quot;).call();
/// </code>
/// </para><para>
/// Check out a path from a commit:
///
/// <code>
/// git.checkout().setStartPoint(&quot;HEAD&amp;circ;&quot;).addPath(&quot;file1.txt&quot;).call();
/// </code>
///
/// </para><para>
/// Create a new branch and check it out:
///
/// <code>
/// git.checkout().setCreateBranch(true).setName(&quot;newbranch&quot;).call();
/// </code>
/// </para><para>
/// Create a new tracking branch for a remote branch and check it out:
///
/// <code>
/// git.checkout().setCreateBranch(true).setName(&quot;stable&quot;)
/// 		.setUpstreamMode(SetupUpstreamMode.SET_UPSTREAM)
/// 		.setStartPoint(&quot;origin/stable&quot;).call();
/// </code></para>
/// </remarks>
public class CheckoutCommand : GitCommand<IRef> {
	/// <summary>Stage to check out, see <see cref="CheckoutCommand.SetStage"/>.</summary>
	public class Stage : Sharpen.Enum {
		/// <summary>Base stage (#1)</summary>
		[Sharpen.JavaName("BASE")] public static readonly Stage Base = (Stage)new Stage(DirCacheEntry.Stage1).Init("BASE", 0);

		/// <summary>Ours stage (#2)</summary>
		[Sharpen.JavaName("OURS")] public static readonly Stage Ours = (Stage)new Stage(DirCacheEntry.Stage2).Init("OURS", 1);

		/// <summary>Theirs stage (#3)</summary>
		[Sharpen.JavaName("THEIRS")] public static readonly Stage Theirs = (Stage)new Stage(DirCacheEntry.Stage3).Init("THEIRS", 2);

		private static readonly Stage[] values_ = { Base, Ours, Theirs };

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

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Constructor for CheckoutCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal CheckoutCommand(global::NGit.Repository repo) : base(repo) {
		this.paths = new ArrayList<string>();
	}

	public override IRef Call() {
		CheckCallable();
		try {
			ProcessOptions();
			if (checkoutAllPaths || !paths.IsEmpty()) {
				CheckoutPaths();
				status = new CheckoutResult(CheckoutResult.Status.Ok, paths);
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
			IRef headRef = repo.ExactRef(Constants.Head);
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
					RefUpdate.Result r = repo.UpdateRef(Constants.Head).Link(BranchName);
					if (!EnumSet.Of<RefUpdate.Result>(RefUpdate.Result.New, RefUpdate.Result.Forced).Contains(r)) {
						throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutUnexpectedResult, r.Name()));
					}
					this.status = CheckoutResult.NotTriedResult;
					return repo.ExactRef(Constants.Head);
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
				AnyObjectId headId = headRef.ObjectId;
				headCommit = headId == null ? null : revWalk.ParseCommit(headId);
				newCommit = revWalk.ParseCommit(branch);
			}
			RevTree headTree = headCommit == null ? null : headCommit.Tree;
			DirCacheCheckout dco;
			DirCache dc = repo.LockDirCache();
			try {
				dco = new DirCacheCheckout(repo, headTree, dc, newCommit.Tree);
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
					status = new CheckoutResult(CheckoutResult.Status.Conflicts, dco.Conflicts);
					throw new global::NGit.Api.Errors.CheckoutConflictException(dco.Conflicts, e);
				}
			}
			finally {
				dc.Unlock();
			}
			IRef @ref = repo.FindRef(name);
			if (@ref != null && !@ref.Name.StartsWithOrdinal(Constants.RHeads)) {
				@ref = null;
			}
			string toName = global::NGit.Repository.ShortenRefName(name);
			RefUpdate refUpdate = repo.UpdateRef(Constants.Head, @ref == null);
			refUpdate.IsForceUpdate = forceRefUpdate;
			refUpdate.SetRefLogMessage(refLogMessage + " to " + toName, false);
			//$NON-NLS-1$
			RefUpdate.Result updateResult;
			if (@ref != null) {
				updateResult = refUpdate.Link(@ref.Name);
			}
			else if (orphan) {
				updateResult = refUpdate.Link(BranchName);
				@ref = repo.ExactRef(Constants.Head);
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
			if (!dco.ToBeDeleted.IsEmpty()) {
				status = new CheckoutResult(CheckoutResult.Status.Nondeleted, dco.ToBeDeleted, new ArrayList<string>(dco.Updated.KeySet()), dco.Removed);
			}
			else {
				status = new CheckoutResult(new ArrayList<string>(dco.Updated.KeySet()), dco.Removed);
			}
			return @ref;
		}
		catch (System.IO.IOException ioe) {
			throw new JGitInternalException(ioe.Message, ioe);
		}
		finally {
			if (status == null) {
				status = CheckoutResult.ErrorResult;
			}
		}
	}

	private string GetShortBranchName(IRef headRef) {
		if (headRef.IsSymbolic) {
			return global::NGit.Repository.ShortenRefName(headRef.Target.Name);
		}
		// Detached HEAD. Every non-symbolic ref in the ref database has an
		// object id, so this cannot be null.
		ObjectId id = headRef.ObjectId;
		if (id == null) {
			throw new System.NullReferenceException();
		}
		return id.GetName();
	}

	/// <summary>Set progress monitor</summary>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual CheckoutCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>
	/// Add a single slash-separated path to the list of paths to check out. To
	/// check out all paths, use <see cref="CheckoutCommand.SetAllPaths"/>.
	/// </summary>
	/// <param name="path">
	/// path to update in the working tree and index (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If this option is set, neither the <see cref="CheckoutCommand.SetCreateBranch"/> nor
	/// <see cref="CheckoutCommand.SetName"/> option is considered. In other words, these
	/// options are exclusive.
	/// </remarks>
	public virtual CheckoutCommand AddPath(string path) {
		CheckCallable();
		this.paths.Add(path);
		return this;
	}

	/// <summary>
	/// Add multiple slash-separated paths to the list of paths to check out. To
	/// check out all paths, use <see cref="CheckoutCommand.SetAllPaths"/>.
	/// </summary>
	/// <param name="p">
	/// paths to update in the working tree and index (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If this option is set, neither the <see cref="CheckoutCommand.SetCreateBranch"/> nor
	/// <see cref="CheckoutCommand.SetName"/> option is considered. In other words, these
	/// options are exclusive.
	/// </remarks>
	public virtual CheckoutCommand AddPaths(List<string> p) {
		CheckCallable();
		this.paths.AddAll(p);
		return this;
	}

	/// <summary>Set whether to checkout all paths.</summary>
	/// <param name="all">
	/// <c>true</c> to checkout all paths, <c>false</c>
	///            otherwise
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// This options should be used when you want to do a path checkout on the
	/// entire repository and so calling <see cref="CheckoutCommand.AddPath"/> is not possible
	/// since empty paths are not allowed.
	/// </para><para>
	/// If this option is set, neither the <see cref="CheckoutCommand.SetCreateBranch"/> nor
	/// <see cref="CheckoutCommand.SetName"/> option is considered. In other words, these
	/// options are exclusive.</para>
	/// </remarks>
	public virtual CheckoutCommand SetAllPaths(bool all) {
		checkoutAllPaths = all;
		return this;
	}

	/// <summary>
	/// Checkout paths into index and working directory, firing a
	/// <see cref="WorkingTreeModifiedEvent"/> if the working
	/// tree was modified.
	/// </summary>
	/// <returns>this instance</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="RefNotFoundException">if <c>Ref</c> couldn't be resolved</exception>
	protected internal virtual CheckoutCommand CheckoutPaths() {
		actuallyModifiedPaths = new HashSet<string>();
		Checkout checkout = (new Checkout(repo)).SetRecursiveDeletion(true);
		DirCache dc = repo.LockDirCache();
		try {
			using (RevWalk revWalk = new RevWalk(repo))
			using (TreeWalk treeWalk = new TreeWalk(repo, revWalk.ObjectReader))
			{
				treeWalk.IsRecursive = true;
				if (!checkoutAllPaths) {
					treeWalk.Filter = PathFilterGroup.CreateFromStrings(paths);
				}
				if (IsCheckoutIndex) {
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
					repo.FireEvent<IWorkingTreeModifiedListener>(@event);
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
			int stage = ent.Stage;
			if (stage > DirCacheEntry.Stage0) {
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
		ObjectReader r = treeWalk.ObjectReader;
		DirCacheEditor editor = dc.Editor();
		while (treeWalk.Next()) {
			string path = treeWalk.PathString;
			// Only add one edit per path
			if (path.Equals(previousPath)) {
				continue;
			}
			CoreConfig.EolStreamType eolStreamType = treeWalk.GetEolStreamType(TreeWalk.OperationType.CheckoutOp);
			string filterCommand = treeWalk.GetFilterCommand(Constants.AttrFilterTypeSmudge);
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
			if (ent.Stage != DirCacheEntry.Stage0) {
				// A checkout on a conflicting file stages the checked
				// out file and resolves the conflict.
				ent.Stage = DirCacheEntry.Stage0;
			}
			ent.SetObjectId(val_blobId);
			ent.FileMode = val_mode;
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
		treeWalk.AddTree(commit.Tree);
		ObjectReader r = treeWalk.ObjectReader;
		DirCacheEditor editor = dc.Editor();
		while (treeWalk.Next()) {
			ObjectId blobId = treeWalk.GetObjectId(0);
			FileMode mode = treeWalk.GetFileMode(0);
			CoreConfig.EolStreamType eolStreamType = treeWalk.GetEolStreamType(TreeWalk.OperationType.CheckoutOp);
			string filterCommand = treeWalk.GetFilterCommand(Constants.AttrFilterTypeSmudge);
			string path = treeWalk.PathString;
			editor.Add(new PathEdit_2(this, blobId, mode, r, checkout, path, eolStreamType, filterCommand, path));
		}
		editor.Commit();
	}

	private void CheckoutPath(DirCacheEntry entry, ObjectReader reader, Checkout checkout, string path, DirCacheCheckout.CheckoutMetadata checkoutMetadata) {
		try {
			checkout.DoCheckout(entry, checkoutMetadata, reader, path);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().checkoutConflictWithFile, entry.PathString), e);
		}
	}

	private bool IsCheckoutIndex => startCommit == null && startPoint == null;

	private ObjectId GetStartPointObjectId() {
		if (startCommit != null) {
			return startCommit.Id;
		}
		string startPointOrHead = (startPoint != null) ? startPoint : Constants.Head;
		ObjectId result = repo.Resolve(startPointOrHead);
		if (result == null) {
			throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, startPointOrHead));
		}
		return result;
	}

	private void ProcessOptions() {
		if (((!checkoutAllPaths && paths.IsEmpty()) || orphan) && (name == null || !global::NGit.Repository.IsValidRefName(Constants.RHeads + name))) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().branchNameInvalid, name == null ? "<null>" : name));
		}
		//$NON-NLS-1$
		if (orphan) {
			IRef refToCheck = repo.ExactRef(BranchName);
			if (refToCheck != null) {
				throw new RefAlreadyExistsException(MessageFormat.Format(JGitText.Get().refAlreadyExists, name));
			}
		}
	}

	private string BranchName {
		get {
			if (name.StartsWithOrdinal(Constants.RRefs)) {
				return name;
			}
			return Constants.RHeads + name;
		}
	}

	/// <summary>
	/// Specify the name of the branch or commit to check out, or the new branch
	/// name.
	/// </summary>
	/// <param name="name">the name of the branch or commit</param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// <para>
	/// When only checking out paths and not switching branches, use
	/// <see cref="CheckoutCommand.SetStartPoint"/> or <see cref="CheckoutCommand.SetStartPoint"/> to
	/// specify from which branch or commit to check out files.
	/// </para><para>
	/// When <see cref="CheckoutCommand.SetCreateBranch"/> is set to <c>true</c>, use
	/// this method to set the name of the new branch to create and
	/// <see cref="CheckoutCommand.SetStartPoint"/> or <see cref="CheckoutCommand.SetStartPoint"/> to
	/// specify the start point of the branch.</para>
	/// </remarks>
	public virtual CheckoutCommand SetName(string name) {
		CheckCallable();
		this.name = name;
		return this;
	}

	/// <summary>Specify whether to create a new branch.</summary>
	/// <param name="createBranch">
	/// if <c>true</c> a branch will be created as part of the
	///            checkout and set to the specified start point
	/// </param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// If <c>true</c> is used, the name of the new branch must be set
	/// using <see cref="CheckoutCommand.SetName"/>. The commit at which to start the new
	/// branch can be set using <see cref="CheckoutCommand.SetStartPoint"/> or
	/// <see cref="CheckoutCommand.SetStartPoint"/>; if not specified, HEAD is used. Also
	/// see <see cref="CheckoutCommand.SetUpstreamMode"/> for setting up branch tracking.
	/// </remarks>
	public virtual CheckoutCommand SetCreateBranch(bool createBranch) {
		CheckCallable();
		this.createBranch = createBranch;
		return this;
	}

	/// <summary>Specify whether to create a new orphan branch.</summary>
	/// <param name="orphan">
	/// if <c>true</c> a orphan branch will be created as part
	///            of the checkout to the specified start point
	/// </param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// If <c>true</c> is used, the name of the new orphan branch must be
	/// set using <see cref="CheckoutCommand.SetName"/>. The commit at which to start the new
	/// orphan branch can be set using <see cref="CheckoutCommand.SetStartPoint"/> or
	/// <see cref="CheckoutCommand.SetStartPoint"/>; if not specified, HEAD is used.
	/// </remarks>
	public virtual CheckoutCommand SetOrphan(bool orphan) {
		CheckCallable();
		this.orphan = orphan;
		return this;
	}

	/// <summary>
	/// Specify to force the ref update in case of a branch switch.
	///
	/// In releases prior to 5.2 this method was called setForce() but this name
	/// was misunderstood to implement native git's --force option, which is not
	/// true.
	/// </summary>
	/// <param name="forceRefUpdate">
	/// if <c>true</c> and the branch with the given name
	///            already exists, the start-point of an existing branch will be
	///            set to a new start-point; if false, the existing branch will
	///            not be changed
	/// </param>
	/// <returns>this instance</returns>
	public virtual CheckoutCommand SetForceRefUpdate(bool forceRefUpdate) {
		CheckCallable();
		this.forceRefUpdate = forceRefUpdate;
		return this;
	}

	/// <summary>
	/// Allow a checkout even if the workingtree or index differs from HEAD. This
	/// matches native git's '--force' option.
	///
	/// JGit releases before 5.2 had a method <c>setForce()</c> offering
	/// semantics different from this new <c>setForced()</c>. This old
	/// semantic can now be found in <see cref="CheckoutCommand.SetForceRefUpdate"/>
	/// </summary>
	/// <param name="forced">
	/// if set to <c>true</c> then allow the checkout even if
	///            workingtree or index doesn't match HEAD. Overwrite workingtree
	///            files and index content with the new content in this case.
	/// </param>
	/// <returns>this instance</returns>
	public virtual CheckoutCommand SetForced(bool forced) {
		CheckCallable();
		this.forced = forced;
		return this;
	}

	/// <summary>Set the name of the commit that should be checked out.</summary>
	/// <param name="startPoint">commit name to check out</param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// <para>
	/// When checking out files and this is not specified or <c>null</c>,
	/// the index is used.
	/// </para><para>
	/// When creating a new branch, this will be used as the start point. If not
	/// specified or <c>null</c>, the current HEAD is used.</para>
	/// </remarks>
	public virtual CheckoutCommand SetStartPoint(string startPoint) {
		CheckCallable();
		this.startPoint = startPoint;
		this.startCommit = null;
		CheckOptions();
		return this;
	}

	/// <summary>Set the commit that should be checked out.</summary>
	/// <param name="startCommit">commit to check out</param>
	/// <returns>this instance</returns>
	/// <remarks>
	/// <para>
	/// When creating a new branch, this will be used as the start point. If not
	/// specified or <c>null</c>, the current HEAD is used.
	/// </para><para>
	/// When checking out files and this is not specified or <c>null</c>,
	/// the index is used.</para>
	/// </remarks>
	public virtual CheckoutCommand SetStartPoint(RevCommit startCommit) {
		CheckCallable();
		this.startCommit = startCommit;
		this.startPoint = null;
		CheckOptions();
		return this;
	}

	/// <summary>
	/// When creating a branch with <see cref="CheckoutCommand.SetCreateBranch"/>, this can
	/// be used to configure branch tracking.
	/// </summary>
	/// <param name="mode">
	/// corresponds to the --track/--no-track options; may be
	///            <c>null</c>
	/// </param>
	/// <returns>this instance</returns>
	public virtual CheckoutCommand SetUpstreamMode(CreateBranchCommand.SetupUpstreamMode mode) {
		CheckCallable();
		this.upstreamMode = mode;
		return this;
	}

	/// <summary>
	/// When checking out the index, check out the specified stage (ours or
	/// theirs) for unmerged paths.
	/// </summary>
	/// <param name="stage">the stage to check out</param>
	/// <returns>this</returns>
	/// <remarks>
	/// This can not be used when checking out a branch, only when checking out
	/// the index.
	/// </remarks>
	public virtual CheckoutCommand SetStage(CheckoutCommand.Stage stage) {
		CheckCallable();
		this.checkoutStage = stage;
		CheckOptions();
		return this;
	}

	/// <summary>Get the result, never <c>null</c></summary>
	/// <value>the result, never <c>null</c></value>
	public virtual CheckoutResult Result {
		get {
			if (status == null) {
				return CheckoutResult.NotTriedResult;
			}
			return status;
		}
	}

	private void CheckOptions() {
		if (checkoutStage != null && !IsCheckoutIndex) {
			throw new System.InvalidOperationException(JGitText.Get().cannotCheckoutOursSwitchBranch);
		}
	}
}
