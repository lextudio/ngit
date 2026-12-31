/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, 2021 Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using FS = NGit.Util.FS;
using NLS = NGit.Nls.NLS;
using RepositoryBuilder = NGit.RepositoryBuilder;
using RepositoryCache = NGit.RepositoryCache;
using WorkQueue = NGit.Internal.WorkQueue;

/// <summary>Offers a "GitPorcelain"-like API to interact with a git repository.</summary>
/// <remarks>
/// <para>
/// The GitPorcelain commands are described in the <see href="http://www.kernel.org/pub/software/scm/git/docs/git.html#_high_level_commands_porcelain">Git Documentation</see>.
/// </para><para>
/// This class only offers methods to construct so-called command classes. Each
/// GitPorcelain command is represented by one command class.
/// Example: this class offers a <c>commit()</c> method returning an instance of
/// the <c>CommitCommand</c> class. The <c>CommitCommand</c> class has setters
/// for all the arguments and options. The <c>CommitCommand</c> class also has a
/// <c>call</c> method to actually execute the commit. The following code show's
/// how to do a simple commit:
///
/// <code>
/// Git git = new Git(myRepo);
/// git.commit().setMessage(&quot;Fix393&quot;).setAuthor(developerIdent).call();
/// </code>
///
/// All mandatory parameters for commands have to be specified in the methods of
/// this class, the optional parameters have to be specified by the
/// setter-methods of the Command class.
/// </para><para>
/// This class is intended to be used internally (e.g. by JGit tests) or by
/// external components (EGit, third-party tools) when they need exactly the
/// functionality of a GitPorcelain command. There are use-cases where this class
/// is not optimal and where you should use the more low-level JGit classes. The
/// methods in this class may for example offer too much functionality or they
/// offer the functionality with the wrong arguments.</para>
/// </remarks>
public class Git : AutoCloseable {
	/// <summary>The git repository this class is interacting with</summary>
	private readonly global::NGit.Repository repo;

	private readonly bool closeRepo;

	/// <summary>Open repository</summary>
	/// <param name="dir">
	/// the repository to open. May be either the GIT_DIR, or the
	///            working tree directory that contains <c>.git</c>.
	/// </param>
	/// <returns>
	/// a <see cref="Git"/> object for the existing git
	///         repository
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static Git Open(File dir) {
		return Open(dir, FS.Detected);
	}

	/// <summary>Open repository</summary>
	/// <param name="dir">
	/// the repository to open. May be either the GIT_DIR, or the
	///            working tree directory that contains <c>.git</c>.
	/// </param>
	/// <param name="fs">filesystem abstraction to use when accessing the repository.</param>
	/// <returns>
	/// a <see cref="Git"/> object for the existing git
	///         repository. Closing this instance will close the repo.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static Git Open(File dir, FS fs) {
		RepositoryCache.FileKey key;
		key = RepositoryCache.FileKey.Lenient(dir, fs);
		global::NGit.Repository db = (new RepositoryBuilder()).SetFS(fs).SetGitDir(key.File).SetMustExist(true).Build();
		return new Git(db, true);
	}

	/// <summary>Wrap repository</summary>
	/// <param name="repo">
	/// the git repository this class is interacting with;
	///            <c>null</c> is not allowed.
	/// </param>
	/// <returns>
	/// a <see cref="Git"/> object for the existing git
	///         repository. The caller is responsible for closing the repository;
	///         <c>close()</c> on this instance does not close the repo.
	/// </returns>
	public static Git Wrap(global::NGit.Repository repo) {
		return new Git(repo);
	}

	/// <summary>Free resources associated with this instance.</summary>
	/// <remarks>
	/// <para>
	/// If the repository was opened by a static factory method in this class,
	/// then this method calls <c>Repository.close()</c> on the underlying
	/// repository instance. (Whether this actually releases underlying
	/// resources, such as file handles, may vary; see <see cref="global::NGit.Repository"/> for
	/// more details.)
	/// </para><para>
	/// If the repository was created by a caller and passed into
	/// <see cref="Git"/> or a static factory method in this class, then
	/// this method does not call close on the underlying repository.
	/// </para><para>
	/// In all cases, after calling this method you should not use this
	/// <see cref="Git"/> instance anymore.</para>
	/// </remarks>
	public virtual void Close() {
		if (closeRepo) {
			repo.Close();
		}
	}

	/// <summary>Return a command object to execute a <c>clone</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-clone.html"/>
	/// <returns>
	/// a <see cref="CloneCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>clone</c>
	///         command
	/// </returns>
	public static CloneCommand CloneRepository() {
		return new CloneCommand();
	}

	/// <summary>Return a command to list remote branches/tags without a local repository.</summary>
	/// <returns>a <see cref="LsRemoteCommand"/></returns>
	public static LsRemoteCommand LsRemoteRepository() {
		return new LsRemoteCommand(null);
	}

	/// <summary>Return a command object to execute a <c>init</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-init.html"/>
	/// <returns>
	/// a <see cref="InitCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>init</c>
	///         command
	/// </returns>
	public static InitCommand Init() {
		return new InitCommand();
	}

	/// <summary>Shutdown JGit and release resources it holds like NLS and thread pools</summary>
	public static void Shutdown() {
		WorkQueue.GetExecutor().ShutdownNow();
		NLS.Clear();
	}

	/// <summary>
	/// Construct a new <see cref="Git"/> object which can
	/// interact with the specified git repository.
	/// </summary>
	/// <param name="repo">
	/// the git repository this class is interacting with;
	///            <c>null</c> is not allowed.
	/// </param>
	/// <remarks>
	/// <para>
	/// All command classes returned by methods of this class will always
	/// interact with this git repository.
	/// </para><para>
	/// The caller is responsible for closing the repository; <c>close()</c> on
	/// this instance does not close the repo.</para>
	/// </remarks>
	public Git(global::NGit.Repository repo) : this(repo, false) {
	}

	/// <summary>
	/// Construct a new <see cref="Git"/> object which can
	/// interact with the specified git repository.
	/// </summary>
	/// <param name="repo">
	/// the git repository this class is interacting with;
	///            <c>null</c> is not allowed.
	/// </param>
	/// <param name="closeRepo">whether to close the repository when this instance is closed</param>
	/// <remarks>
	/// <para>
	/// All command classes returned by methods of this class will always
	/// interact with this git repository.
	/// </para><para>
	/// If <c>closeRepo = false</c> the caller is responsible for closing the
	/// repository.</para>
	/// </remarks>
	public Git(global::NGit.Repository repo, bool closeRepo) {
		this.repo = Objects.RequireNonNull<global::NGit.Repository>(repo);
		this.closeRepo = closeRepo;
	}

	/// <summary>Return a command object to execute a <c>Commit</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-commit.html"/>
	/// <returns>
	/// a <see cref="CommitCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Commit</c>
	///         command
	/// </returns>
	public virtual CommitCommand Commit() {
		return new CommitCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Log</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-log.html"/>
	/// <returns>
	/// a <see cref="LogCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Log</c>
	///         command
	/// </returns>
	public virtual LogCommand Log() {
		return new LogCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Merge</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-merge.html"/>
	/// <returns>
	/// a <see cref="MergeCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Merge</c>
	///         command
	/// </returns>
	public virtual MergeCommand Merge() {
		return new MergeCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Pull</c> command</summary>
	/// <returns>a <see cref="PullCommand"/></returns>
	public virtual PullCommand Pull() {
		return new PullCommand(repo);
	}

	/// <summary>Return a command object used to create branches</summary>
	/// <returns>a <see cref="CreateBranchCommand"/></returns>
	public virtual CreateBranchCommand BranchCreate() {
		return new CreateBranchCommand(repo);
	}

	/// <summary>Return a command object used to delete branches</summary>
	/// <returns>a <see cref="DeleteBranchCommand"/></returns>
	public virtual DeleteBranchCommand BranchDelete() {
		return new DeleteBranchCommand(repo);
	}

	/// <summary>Return a command object used to list branches</summary>
	/// <returns>a <see cref="ListBranchCommand"/></returns>
	public virtual ListBranchCommand BranchList() {
		return new ListBranchCommand(repo);
	}

	/// <summary>Return a command object used to list tags</summary>
	/// <returns>a <see cref="ListTagCommand"/></returns>
	public virtual ListTagCommand TagList() {
		return new ListTagCommand(repo);
	}

	/// <summary>Return a command object used to rename branches</summary>
	/// <returns>a <see cref="RenameBranchCommand"/></returns>
	public virtual RenameBranchCommand BranchRename() {
		return new RenameBranchCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Add</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-add.html"/>
	/// <returns>
	/// a <see cref="AddCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Add</c>
	///         command
	/// </returns>
	public virtual AddCommand Add() {
		return new AddCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Tag</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"/>
	/// <returns>
	/// a <see cref="TagCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Tag</c>
	///         command
	/// </returns>
	public virtual TagCommand Tag() {
		return new TagCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Fetch</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-fetch.html"/>
	/// <returns>
	/// a <see cref="FetchCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Fetch</c>
	///         command
	/// </returns>
	public virtual FetchCommand Fetch() {
		return new FetchCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Push</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-push.html"/>
	/// <returns>
	/// a <see cref="PushCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>Push</c>
	///         command
	/// </returns>
	public virtual PushCommand Push() {
		return new PushCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>cherry-pick</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-cherry-pick.html"/>
	/// <returns>
	/// a <see cref="CherryPickCommand"/> used to collect
	///         all optional parameters and to finally execute the
	///         <c>cherry-pick</c> command
	/// </returns>
	public virtual CherryPickCommand CherryPick() {
		return new CherryPickCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>revert</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-revert.html"/>
	/// <returns>
	/// a <see cref="RevertCommand"/> used to collect all
	///         optional parameters and to finally execute the
	///         <c>cherry-pick</c> command
	/// </returns>
	public virtual RevertCommand Revert() {
		return new RevertCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>Rebase</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-rebase.html"/>
	/// <returns>
	/// a <see cref="RebaseCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>rebase</c>
	///         command
	/// </returns>
	public virtual RebaseCommand Rebase() {
		return new RebaseCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>rm</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-rm.html"/>
	/// <returns>
	/// a <see cref="RmCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>rm</c> command
	/// </returns>
	public virtual RmCommand Rm() {
		return new RmCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>checkout</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-checkout.html"/>
	/// <returns>
	/// a <see cref="CheckoutCommand"/> used to collect
	///         all optional parameters and to finally execute the
	///         <c>checkout</c> command
	/// </returns>
	public virtual CheckoutCommand Checkout() {
		return new CheckoutCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>reset</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-reset.html"/>
	/// <returns>
	/// a <see cref="ResetCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>reset</c>
	///         command
	/// </returns>
	public virtual ResetCommand Reset() {
		return new ResetCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>status</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-status.html"/>
	/// <returns>
	/// a <see cref="StatusCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>status</c>
	///         command
	/// </returns>
	public virtual StatusCommand Status() {
		return new StatusCommand(repo);
	}

	/// <summary>Return a command to create an archive from a tree</summary>
	/// <returns>a <see cref="ArchiveCommand"/></returns>
	public virtual ArchiveCommand Archive() {
		return new ArchiveCommand(repo);
	}

	/// <summary>Return a command to add notes to an object</summary>
	/// <returns>a <see cref="AddNoteCommand"/></returns>
	public virtual AddNoteCommand NotesAdd() {
		return new AddNoteCommand(repo);
	}

	/// <summary>Return a command to remove notes on an object</summary>
	/// <returns>a <see cref="RemoveNoteCommand"/></returns>
	public virtual RemoveNoteCommand NotesRemove() {
		return new RemoveNoteCommand(repo);
	}

	/// <summary>Return a command to list all notes</summary>
	/// <returns>a <see cref="ListNotesCommand"/></returns>
	public virtual ListNotesCommand NotesList() {
		return new ListNotesCommand(repo);
	}

	/// <summary>Return a command to show notes on an object</summary>
	/// <returns>a <see cref="ShowNoteCommand"/></returns>
	public virtual ShowNoteCommand NotesShow() {
		return new ShowNoteCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>ls-remote</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-ls-remote.html"/>
	/// <returns>
	/// a <see cref="LsRemoteCommand"/> used to collect
	///         all optional parameters and to finally execute the <c>status</c>
	///         command
	/// </returns>
	public virtual LsRemoteCommand LsRemote() {
		return new LsRemoteCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>clean</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-clean.html"/>
	/// <returns>
	/// a <see cref="CleanCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>clean</c>
	///         command
	/// </returns>
	public virtual CleanCommand Clean() {
		return new CleanCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>blame</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-blame.html"/>
	/// <returns>
	/// a <see cref="BlameCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>blame</c>
	///         command
	/// </returns>
	public virtual BlameCommand Blame() {
		return new BlameCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>reflog</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-reflog.html"/>
	/// <returns>
	/// a <see cref="ReflogCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>reflog</c>
	///         command
	/// </returns>
	public virtual ReflogCommand Reflog() {
		return new ReflogCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>diff</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-diff.html"/>
	/// <returns>
	/// a <see cref="DiffCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>diff</c>
	///         command
	/// </returns>
	public virtual DiffCommand Diff() {
		return new DiffCommand(repo);
	}

	/// <summary>Return a command object used to delete tags</summary>
	/// <returns>a <see cref="DeleteTagCommand"/></returns>
	public virtual DeleteTagCommand TagDelete() {
		return new DeleteTagCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>submodule add</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleAddCommand"/> used to add a
	///         new submodule to a parent repository
	/// </returns>
	public virtual SubmoduleAddCommand SubmoduleAdd() {
		return new SubmoduleAddCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>submodule init</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleInitCommand"/> used to
	///         initialize the repository's config with settings from the
	///         .gitmodules file in the working tree
	/// </returns>
	public virtual SubmoduleInitCommand SubmoduleInit() {
		return new SubmoduleInitCommand(repo);
	}

	/// <summary>Returns a command object to execute a <c>submodule deinit</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleDeinitCommand"/> used to
	///         remove a submodule's working tree manifestation
	/// </returns>
	public virtual SubmoduleDeinitCommand SubmoduleDeinit() {
		return new SubmoduleDeinitCommand(repo);
	}

	/// <summary>Returns a command object to execute a <c>submodule status</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleStatusCommand"/> used to
	///         report the status of a repository's configured submodules
	/// </returns>
	public virtual SubmoduleStatusCommand SubmoduleStatus() {
		return new SubmoduleStatusCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>submodule sync</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleSyncCommand"/> used to
	///         update the URL of a submodule from the parent repository's
	///         .gitmodules file
	/// </returns>
	public virtual SubmoduleSyncCommand SubmoduleSync() {
		return new SubmoduleSyncCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>submodule update</c> command</summary>
	/// <returns>
	/// a <see cref="SubmoduleUpdateCommand"/> used to
	///         update the submodules in a repository to the configured revision
	/// </returns>
	public virtual SubmoduleUpdateCommand SubmoduleUpdate() {
		return new SubmoduleUpdateCommand(repo);
	}

	/// <summary>Return a command object used to list stashed commits</summary>
	/// <returns>a <see cref="StashListCommand"/></returns>
	public virtual StashListCommand StashList() {
		return new StashListCommand(repo);
	}

	/// <summary>Return a command object used to create a stashed commit</summary>
	/// <returns>a <see cref="StashCreateCommand"/></returns>
	public virtual StashCreateCommand StashCreate() {
		return new StashCreateCommand(repo);
	}

	/// <summary>Returs a command object used to apply a stashed commit</summary>
	/// <returns>a <see cref="StashApplyCommand"/></returns>
	public virtual StashApplyCommand StashApply() {
		return new StashApplyCommand(repo);
	}

	/// <summary>Return a command object used to drop a stashed commit</summary>
	/// <returns>a <see cref="StashDropCommand"/></returns>
	public virtual StashDropCommand StashDrop() {
		return new StashDropCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>apply</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-apply.html"/>
	/// <returns>
	/// a <see cref="ApplyCommand"/> used to collect all
	///         optional parameters and to finally execute the <c>apply</c>
	///         command
	/// </returns>
	public virtual ApplyCommand Apply() {
		return new ApplyCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>gc</c> command</summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-gc.html"/>
	/// <returns>
	/// a <see cref="GarbageCollectCommand"/> used to
	///         collect all optional parameters and to finally execute the
	///         <c>gc</c> command
	/// </returns>
	public virtual GarbageCollectCommand Gc() {
		return new GarbageCollectCommand(repo);
	}

	/// <summary>Return a command object to execute a <c>PackRefs</c> command</summary>
	/// <returns>a <see cref="PackRefsCommand"/></returns>
	public virtual PackRefsCommand PackRefs() {
		return new PackRefsCommand(repo);
	}

	/// <summary>Return a command object to find human-readable names of revisions.</summary>
	/// <returns>a <see cref="NameRevCommand"/>.</returns>
	public virtual NameRevCommand NameRev() {
		return new NameRevCommand(repo);
	}

	/// <summary>
	/// Return a command object to come up with a short name that describes a
	/// commit in terms of the nearest git tag.
	/// </summary>
	/// <returns>a <see cref="DescribeCommand"/>.</returns>
	public virtual DescribeCommand Describe() {
		return new DescribeCommand(repo);
	}

	/// <summary>Return a command used to list the available remotes.</summary>
	/// <returns>a <see cref="RemoteListCommand"/></returns>
	public virtual RemoteListCommand RemoteList() {
		return new RemoteListCommand(repo);
	}

	/// <summary>Return a command used to add a new remote.</summary>
	/// <returns>a <see cref="RemoteAddCommand"/></returns>
	public virtual RemoteAddCommand RemoteAdd() {
		return new RemoteAddCommand(repo);
	}

	/// <summary>Return a command used to remove an existing remote.</summary>
	/// <returns>a <see cref="RemoteRemoveCommand"/></returns>
	public virtual RemoteRemoveCommand RemoteRemove() {
		return new RemoteRemoveCommand(repo);
	}

	/// <summary>Return a command used to change the URL of an existing remote.</summary>
	/// <returns>a <see cref="RemoteSetUrlCommand"/></returns>
	public virtual RemoteSetUrlCommand RemoteSetUrl() {
		return new RemoteSetUrlCommand(repo);
	}

	/// <summary>Return a command to verify signatures of tags or commits.</summary>
	/// <returns>a <see cref="VerifySignatureCommand"/></returns>
	public virtual VerifySignatureCommand VerifySignature() {
		return new VerifySignatureCommand(repo);
	}

	/// <summary>Get repository</summary>
	/// <value>
	/// the git repository this class is interacting with; see
	///         <c>close()</c> for notes on closing this repository.
	/// </value>
	public virtual global::NGit.Repository Repository => repo;

	public override string ToString() {
		return "Git[" + repo + "]";
		//$NON-NLS-1$//$NON-NLS-2$
	}
}
