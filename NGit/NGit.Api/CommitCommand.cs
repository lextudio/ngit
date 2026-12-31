/*
 * Copyright (C) 2010-2012, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using ChangeIdUtil = NGit.Util.ChangeIdUtil;
using CommitBuilder = NGit.CommitBuilder;
using CommitConfig = NGit.CommitConfig;
using CommitMsgHook = NGit.Hooks.CommitMsgHook;
using ConcurrentRefUpdateException = NGit.Api.Errors.ConcurrentRefUpdateException;
using Constants = NGit.Constants;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EmptyCommitException = NGit.Api.Errors.EmptyCommitException;
using FileMode = NGit.FileMode;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using GpgConfig = NGit.GpgConfig;
using Hooks = NGit.Hooks.Hooks;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoFilepatternException = NGit.Api.Errors.NoFilepatternException;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NoMessageException = NGit.Api.Errors.NoMessageException;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;
using PostCommitHook = NGit.Hooks.PostCommitHook;
using PreCommitHook = NGit.Hooks.PreCommitHook;
using PrepareCommitMsgHook = NGit.Hooks.PrepareCommitMsgHook;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using RepositoryState = NGit.RepositoryState;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using ServiceUnavailableException = NGit.Api.Errors.ServiceUnavailableException;
using Signer = NGit.Signer;
using Signers = NGit.Signers;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathException = NGit.Errors.UnmergedPathException;
using UnmergedPathsException = NGit.Api.Errors.UnmergedPathsException;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;
using WrongRepositoryStateException = NGit.Api.Errors.WrongRepositoryStateException;

/// <summary>
/// A class used to execute a <c>Commit</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-commit.html"/>
public class CommitCommand : GitCommand<RevCommit> {
	private static readonly Logger log = LoggerFactory.GetLogger(typeof(CommitCommand));

	private PersonIdent author;

	private PersonIdent committer;

	private string message;

	private bool all;

	private List<string> only = new ArrayList<string>();

	private bool[] onlyProcessed;

	private bool amend;

	private bool insertChangeId;

	/// <summary>
	/// parents this commit should have. The current HEAD will be in this list
	/// and also all commits mentioned in .git/MERGE_HEAD
	/// </summary>
	private List<ObjectId> parents = new ArrayList<ObjectId>();

	private string reflogComment;

	private bool useDefaultReflogMessage = true;

	/// <summary>Setting this option bypasses the pre-commit and commit-msg hooks.</summary>
	private bool noVerify;

	/// <summary>
	/// Whether to skip the prepare-commit-msg hook. Only set by JGit commands
	/// that commit internally and can't stop in a resumable state if the hook
	/// fails.
	/// </summary>
	private bool skipPrepareCommitMsgHook;

	private HashMap<string, PrintStream> hookOutRedirect = new HashMap<string, PrintStream>(3);

	private HashMap<string, PrintStream> hookErrRedirect = new HashMap<string, PrintStream>(3);

	private bool? allowEmpty;

	private bool? signCommit;

	private string signingKey;

	private Signer signer;

	private GpgConfig gpgConfig;

	private CredentialsProvider credentialsProvider;

	private CommitConfig.CleanupMode cleanupMode = CommitConfig.CleanupMode.VERBATIM;

	private bool cleanDefaultIsStrip = true;

	private char? commentChar;

	/// <summary>Constructor for CommitCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal CommitCommand(global::NGit.Repository repo) : base(repo) {
		this.credentialsProvider = CredentialsProvider.GetDefault();
	}

	/// <summary>
	/// Executes the <c>commit</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command (means: one
	/// call to <c>call()</c>)
	/// </summary>
	/// <exception cref="ServiceUnavailableException">
	/// if signing service is not available e.g. since it isn't
	///             installed
	/// </exception>
	public override RevCommit Call() {
		CheckCallable();
		Collections.Sort<string>(only);
		try {
			using (RevWalk rw = new RevWalk(repo))
			{
				RepositoryState state = repo.RepositoryState;
				if (!state.CanCommit()) {
					throw new WrongRepositoryStateException(MessageFormat.Format(JGitText.Get().cannotCommitOnARepoWithState, state.Name()));
				}
				if (!noVerify) {
					Hooks.PreCommit(repo, hookOutRedirect.Get(PreCommitHook.NAME), hookErrRedirect.Get(PreCommitHook.NAME)).Call();
				}
				PrepareCommitMsgHook.MessageSource messageSource = ProcessOptions(state, rw);
				if (all && !repo.IsBare) {
					try {
						using (Git git = new Git(repo))
						{
							git.Add().AddFilepattern(".").SetUpdate(true).Call();
						}
					}
					catch (NoFilepatternException e) {
						// should really not happen
						throw new JGitInternalException(e.Message, e);
					}
				}
				Ref head = repo.ExactRef(Constants.HEAD);
				if (head == null) {
					throw new NoHeadException(JGitText.Get().commitOnRepoWithoutHEADCurrentlyNotSupported);
				}
				// determine the current HEAD and the commit it is referring to
				ObjectId headId = repo.Resolve(Constants.HEAD + "^{commit}");
				//$NON-NLS-1$
				if (headId == null && amend) {
					throw new WrongRepositoryStateException(JGitText.Get().commitAmendOnInitialNotPossible);
				}
				if (headId != null) {
					if (amend) {
						RevCommit previousCommit = rw.ParseCommit(headId);
						foreach (RevCommit p in previousCommit.Parents) {
							parents.Add(p.Id);
						}
						if (author == null) {
							author = previousCommit.AuthorIdent;
						}
					}
					else {
						parents.Add(0, headId);
					}
				}
				// prepare-commit-msg is not skipped by --no-verify
				bool modifiedByPrepareCommitMessageHook = false;
				if (!skipPrepareCommitMsgHook) {
					string originalMessage = message;
					message = Hooks.PrepareCommitMsg(repo, hookOutRedirect.Get(PrepareCommitMsgHook.NAME), hookErrRedirect.Get(PrepareCommitMsgHook.NAME)).SetCommitMessage(message).SetMessageSource(messageSource).Call();
					// null if the hook deleted COMMIT_EDITMSG
					if (message == null) {
						throw new NoMessageException(JGitText.Get().commitMessageNotSpecified);
					}
					modifiedByPrepareCommitMessageHook = !message.Equals(originalMessage);
				}
				if (!noVerify) {
					message = Hooks.CommitMsg(repo, hookOutRedirect.Get(CommitMsgHook.NAME), hookErrRedirect.Get(CommitMsgHook.NAME)).SetCommitMessage(message).Call();
				}
				CommitConfig config = null;
				if (CommitConfig.CleanupMode.DEFAULT.Equals(cleanupMode)) {
					config = repo.GetConfig().Get<CommitConfig>(CommitConfig.KEY);
					cleanupMode = config.Resolve(cleanupMode, cleanDefaultIsStrip);
				}
				char comments = unchecked((char)(0));
				if (CommitConfig.CleanupMode.STRIP.Equals(cleanupMode) || CommitConfig.CleanupMode.SCISSORS.Equals(cleanupMode)) {
					if (commentChar == null) {
						if (config == null) {
							config = repo.GetConfig().Get<CommitConfig>(CommitConfig.KEY);
						}
						if (config.IsAutoCommentChar) {
							// We're supposed to pick a character that isn't used,
							// but then cleaning up won't remove any lines. So don't
							// bother.
							comments = unchecked((char)(0));
							cleanupMode = CommitConfig.CleanupMode.WHITESPACE;
						}
						else {
							comments = config.CommentChar;
						}
					}
					else {
						comments = commentChar.CharValue();
					}
				}
				message = CommitConfig.CleanText(message, cleanupMode, comments);
				// Abort if prepare-commit-msg left nothing but
				// whitespace or comments. An explicitly empty message is still
				// accepted.
				if (modifiedByPrepareCommitMessageHook && message.IsBlank()) {
					throw new NoMessageException(JGitText.Get().commitMessageNotSpecified);
				}
				RevCommit revCommit;
				DirCache index = repo.LockDirCache();
				try {
					using (ObjectInserter odi = repo.NewObjectInserter())
					{
						if (!only.IsEmpty()) {
							index = CreateTemporaryIndex(headId, index, rw);
						}
						// Write the index as tree to the object database. This may
						// fail for example when the index contains unmerged paths
						// (unresolved conflicts)
						ObjectId indexTreeId = index.WriteTree(odi);
						if (insertChangeId) {
							InsertChangeId(indexTreeId);
						}
						CheckIfEmpty(rw, headId, indexTreeId);
						// Create a Commit object, populate it and write it
						CommitBuilder commit = new CommitBuilder();
						commit.Committer = committer;
						commit.Author = author;
						commit.Message = message;
						commit.SetParentIds(parents);
						commit.SetTreeId(indexTreeId);
						if (signCommit.BooleanValue()) {
							Sign(commit);
						}
						ObjectId commitId = odi.Insert(commit);
						odi.Flush();
						revCommit = rw.ParseCommit(commitId);
						UpdateRef(state, headId, revCommit, commitId);
					}
				}
				finally {
					index.Unlock();
				}
				try {
					Hooks.PostCommit(repo, hookOutRedirect.Get(PostCommitHook.NAME), hookErrRedirect.Get(PostCommitHook.NAME)).Call();
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					log.Error(MessageFormat.Format(JGitText.Get().postCommitHookFailed, e.Message), e);
				}
				return revCommit;
			}
		}
		catch (UnmergedPathException e) {
			throw new UnmergedPathsException(e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfCommitCommand, e);
		}
	}

	private void CheckIfEmpty(RevWalk rw, ObjectId headId, ObjectId indexTreeId) {
		if (headId != null && !allowEmpty.BooleanValue()) {
			RevCommit headCommit = rw.ParseCommit(headId);
			_ = headCommit.Tree;
			if (indexTreeId.Equals(headCommit.Tree)) {
				throw new EmptyCommitException(JGitText.Get().emptyCommit);
			}
		}
	}

	private void Sign(CommitBuilder commit) {
		if (signer == null) {
			signer = Signers.Get(gpgConfig.KeyFormat);
			if (signer == null) {
				throw new UnsupportedSigningFormatException(MessageFormat.Format(JGitText.Get().signatureTypeUnknown, gpgConfig.KeyFormat.ToConfigValue()));
			}
		}
		if (signingKey == null) {
			signingKey = gpgConfig.SigningKey;
		}
		signer.SignObject(repo, gpgConfig, commit, committer, signingKey, credentialsProvider);
	}

	private void UpdateRef(RepositoryState state, ObjectId headId, RevCommit revCommit, ObjectId commitId) {
		RefUpdate ru = repo.UpdateRef(Constants.HEAD);
		ru.SetNewObjectId(commitId);
		if (!useDefaultReflogMessage) {
			ru.SetRefLogMessage(reflogComment, false);
		}
		else {
			string prefix = amend ? "commit (amend): " : parents.IsEmpty() ? "commit (initial): " : "commit: ";
			//$NON-NLS-1$
			ru.SetRefLogMessage(prefix + revCommit.ShortMessage, false);
		}
		if (headId != null) {
			ru.SetExpectedOldObjectId(headId);
		}
		else {
			ru.SetExpectedOldObjectId(ObjectId.ZeroId());
		}
		RefUpdate.Result rc = ru.ForceUpdate();
		switch (rc.Ordinal()) {
		case 3 /* NEW */:
		case 4 /* FORCED */:
		case 5 /* FAST_FORWARD */:
			{
				SetCallable(false);
				if (state == RepositoryState.MERGING_RESOLVED || IsMergeDuringRebase(state)) {
					// Commit was successful. Now delete the files
					// used for merge commits
					repo.WriteMergeCommitMsg(null);
					repo.WriteMergeHeads((List<ObjectId>)null);
				}
				else if (state == RepositoryState.CHERRY_PICKING_RESOLVED) {
					repo.WriteMergeCommitMsg(null);
					repo.WriteCherryPickHead(null);
				}
				else if (state == RepositoryState.REVERTING_RESOLVED) {
					repo.WriteMergeCommitMsg(null);
					repo.WriteRevertHead(null);
				}
				else if (state == RepositoryState.SAFE) {
					// As in native git, any successful commit concludes a squash
					// merge, also one with an explicit message
					repo.WriteSquashCommitMsg(null);
				}
				break;
			}
		case 6 /* REJECTED */:
		case 1 /* LOCK_FAILURE */:
			throw new ConcurrentRefUpdateException(JGitText.Get().couldNotLockHEAD, ru.Ref, rc);
		default:
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, Constants.HEAD, commitId.ToString(), rc));
		}
	}

	private void InsertChangeId(ObjectId treeId) {
		ObjectId firstParentId = null;
		if (!parents.IsEmpty()) {
			firstParentId = parents.Get(0);
		}
		ObjectId changeId = ChangeIdUtil.ComputeChangeId(treeId, firstParentId, author, committer, message);
		message = ChangeIdUtil.InsertId(message, changeId);
		if (changeId != null) {
			message = message.ReplaceAll("\nChange-Id: I" + ObjectId.ZeroId().GetName() + "\n", "\nChange-Id: I" + changeId.GetName() + "\n");
		}
		//$NON-NLS-1$
	}

	private DirCache CreateTemporaryIndex(ObjectId headId, DirCache index, RevWalk rw) {
		ObjectInserter inserter = null;
		// get DirCacheBuilder for existing index
		DirCacheBuilder existingBuilder = index.Builder();
		// get DirCacheBuilder for newly created in-core index to build a
		// temporary index for this commit
		DirCache inCoreIndex = DirCache.NewInCore();
		DirCacheBuilder tempBuilder = inCoreIndex.Builder();
		onlyProcessed = new bool[only.Size()];
		bool emptyCommit = true;
		using (TreeWalk treeWalk = new TreeWalk(repo))
		{
			treeWalk.SetOperationType(TreeWalk.OperationType.CHECKIN_OP);
			int dcIdx = treeWalk.AddTree(new DirCacheBuildIterator(existingBuilder));
			FileTreeIterator fti = new FileTreeIterator(repo);
			fti.SetDirCacheIterator(treeWalk, 0);
			int fIdx = treeWalk.AddTree(fti);
			int hIdx = -1;
			if (headId != null) {
				hIdx = treeWalk.AddTree(rw.ParseTree(headId));
			}
			treeWalk.IsRecursive = true;
			string lastAddedFile = null;
			while (treeWalk.Next()) {
				string path = treeWalk.PathString;
				// check if current entry's path matches a specified path
				int pos = LookupOnly(path);
				CanonicalTreeParser hTree = null;
				if (hIdx != -1) {
					hTree = treeWalk.GetTree<CanonicalTreeParser>(hIdx, typeof(CanonicalTreeParser));
				}
				DirCacheIterator dcTree = treeWalk.GetTree<DirCacheIterator>(dcIdx, typeof(DirCacheIterator));
				if (pos >= 0) {
					// include entry in commit
					FileTreeIterator fTree = treeWalk.GetTree<FileTreeIterator>(fIdx, typeof(FileTreeIterator));
					// check if entry refers to a tracked file
					bool tracked = dcTree != null || hTree != null;
					if (!tracked) {
						continue;
					}
					// for an unmerged path, DirCacheBuildIterator will yield 3
					// entries, we only want to add one
					if (path.Equals(lastAddedFile)) {
						continue;
					}
					lastAddedFile = path;
					if (fTree != null) {
						// create a new DirCacheEntry with data retrieved from
						// disk
						DirCacheEntry dcEntry = new DirCacheEntry(path);
						long entryLength = fTree.EntryLength;
						dcEntry.SetLength(entryLength);
						dcEntry.SetLastModified(fTree.EntryLastModifiedInstant);
						dcEntry.FileMode = fTree.GetIndexFileMode(dcTree);
						bool objectExists = (dcTree != null && fTree.IdEqual(dcTree)) || (hTree != null && fTree.IdEqual(hTree));
						if (objectExists) {
							dcEntry.SetObjectId(fTree.GetEntryObjectId());
						}
						else {
							if (FileMode.GITLINK.Equals(dcEntry.FileMode)) {
								dcEntry.SetObjectId(fTree.GetEntryObjectId());
							}
							else {
								// insert object
								if (inserter == null) {
									inserter = repo.NewObjectInserter();
								}
								long contentLength = fTree.GetEntryContentLength();
								using (InputStream inputStream = fTree.OpenEntryStream())
								{
									dcEntry.SetObjectId(inserter.Insert(Constants.OBJ_BLOB, contentLength, inputStream));
								}
							}
						}
						// add to existing index
						existingBuilder.Add(dcEntry);
						// add to temporary in-core index
						tempBuilder.Add(dcEntry);
						if (emptyCommit && (hTree == null || !hTree.IdEqual(fTree) || hTree.EntryRawMode != fTree.EntryRawMode)) {
							emptyCommit = false;
						}
					}
					else {
						// if no file exists on disk, neither add it to
						// index nor to temporary in-core index
						if (emptyCommit && hTree != null) {
							emptyCommit = false;
						}
					}
					// keep track of processed path
					onlyProcessed[pos] = true;
				}
				else {
					// add entries from HEAD for all other paths
					if (hTree != null) {
						// create a new DirCacheEntry with data retrieved from
						// HEAD
						DirCacheEntry dcEntry = new DirCacheEntry(path);
						dcEntry.SetObjectId(hTree.GetEntryObjectId());
						dcEntry.FileMode = hTree.EntryFileMode;
						// add to temporary in-core index
						tempBuilder.Add(dcEntry);
					}
					// preserve existing entry in index
					if (dcTree != null) {
						existingBuilder.Add(dcTree.DirCacheEntry);
					}
				}
			}
		}
		// there must be no unprocessed paths left at this point; otherwise an
		// untracked or unknown path has been specified
		for (int i = 0; i < onlyProcessed.Length; i++) {
			if (!onlyProcessed[i]) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().entryNotFoundByPath, only.Get(i)));
			}
		}
		// there must be at least one change
		if (emptyCommit && !allowEmpty.BooleanValue()) {
			throw new JGitInternalException(JGitText.Get().emptyCommit);
		}
		// update index
		existingBuilder.Commit();
		// finish temporary in-core index used for this commit
		tempBuilder.Finish();
		return inCoreIndex;
	}

	/// <summary>
	/// Look an entry's path up in the list of paths specified by the --only/ -o
	/// option
	///
	/// In case the complete (file) path (e.g. "d1/d2/f1") cannot be found in
	/// <c>only</c>, lookup is also tried with (parent) directory paths
	/// (e.g. "d1/d2" and "d1").
	/// </summary>
	/// <param name="pathString">entry's path</param>
	/// <returns>the item's index in <c>only</c>; -1 if no item matches</returns>
	private int LookupOnly(string pathString) {
		string p = pathString;
		while (true) {
			int position = Collections.BinarySearch(only, p);
			if (position >= 0) {
				return position;
			}
			int l = p.LastIndexOfOrdinal('/');
			if (l < 1) {
				break;
			}
			p = p.SubstringTo(0, l);
		}
		return -1;
	}

	/// <summary>
	/// Sets default values for not explicitly specified options. Then validates
	/// that all required data has been provided.
	/// </summary>
	/// <param name="state">the state of the repository we are working on</param>
	/// <param name="rw">the RevWalk to use</param>
	/// <returns>the source of the commit message, or <c>null</c> if none</returns>
	/// <exception cref="NoMessageException">if the commit message has not been specified</exception>
	/// <exception cref="UnsupportedSigningFormatException">if the configured gpg.format is not supported</exception>
	private PrepareCommitMsgHook.MessageSource ProcessOptions(RepositoryState state, RevWalk rw) {
		PrepareCommitMsgHook.MessageSource messageSource = message != null ? PrepareCommitMsgHook.MessageSource.MESSAGE : null;
		if (committer == null) {
			committer = new PersonIdent(repo);
		}
		if (author == null && !amend) {
			author = committer;
		}
		if (allowEmpty == null) {
			allowEmpty = only.IsEmpty() ? Boolean.TRUE : Boolean.FALSE;
		}
		// when doing a merge commit parse MERGE_HEAD and MERGE_MSG files
		if (state == RepositoryState.MERGING_RESOLVED || IsMergeDuringRebase(state)) {
			try {
				parents = repo.ReadMergeHeads();
				if (parents != null) {
					for (int i = 0; i < parents.Size(); i++) {
						RevObject ro = rw.ParseAny(parents.Get(i));
						if (ro is RevTag) {
							parents.Set(i, rw.Peel(ro));
						}
					}
				}
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionOccurredDuringReadingOfGIT_DIR, Constants.MERGE_HEAD, e), e);
			}
			if (message == null) {
				messageSource = PrepareCommitMsgHook.MessageSource.MERGE;
				try {
					message = repo.ReadMergeCommitMsg();
				}
				catch (System.IO.IOException e) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionOccurredDuringReadingOfGIT_DIR, Constants.MERGE_MSG, e), e);
				}
			}
		}
		else if (state == RepositoryState.SAFE && message == null) {
			try {
				message = repo.ReadSquashCommitMsg();
				if (message != null) {
					messageSource = PrepareCommitMsgHook.MessageSource.SQUASH;
				}
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionOccurredDuringReadingOfGIT_DIR, Constants.SQUASH_MSG, e), e);
			}
		}
		if (message == null) {
			throw new NoMessageException(JGitText.Get().commitMessageNotSpecified);
		}
		if (gpgConfig == null) {
			gpgConfig = new GpgConfig(repo.GetConfig());
		}
		if (signCommit == null) {
			signCommit = gpgConfig.IsSignCommits ? Boolean.TRUE : Boolean.FALSE;
		}
		return messageSource;
	}

	private bool IsMergeDuringRebase(RepositoryState state) {
		if (state != RepositoryState.REBASING_INTERACTIVE && state != RepositoryState.REBASING_MERGE) {
			return false;
		}
		try {
			return repo.ReadMergeHeads() != null;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionOccurredDuringReadingOfGIT_DIR, Constants.MERGE_HEAD, e), e);
		}
	}

	/// <summary>Set the commit message</summary>
	/// <param name="message">the commit message used for the <c>commit</c></param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetMessage(string message) {
		CheckCallable();
		this.message = message;
		return this;
	}

	/// <summary>
	/// Sets the <see cref="CommitConfig.CleanupMode"/> to apply to the commit message. If not
	/// called, <see cref="CommitCommand"/> applies <see cref="CommitConfig.CleanupMode.VERBATIM"/>.
	/// </summary>
	/// <param name="mode"><see cref="CommitConfig.CleanupMode"/> to set</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetCleanupMode(CommitConfig.CleanupMode mode) {
		CheckCallable();
		this.cleanupMode = mode;
		return this;
	}

	/// <summary>
	/// Sets the default clean mode if <see cref="CommitCommand.SetCleanupMode">setCleanupMode(CleanupMode.DEFAULT)</see> is set and git config
	/// <c>commit.cleanup = default</c> or is not set.
	/// </summary>
	/// <param name="strip">
	/// if <c>true</c>, default to <see cref="CommitConfig.CleanupMode.STRIP"/>;
	///            otherwise default to <see cref="CommitConfig.CleanupMode.WHITESPACE"/>
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetDefaultClean(bool strip) {
		CheckCallable();
		this.cleanDefaultIsStrip = strip;
		return this;
	}

	/// <summary>
	/// Sets the comment character to apply when cleaning a commit message. If
	/// <c>null</c> (the default) and the <see cref="CommitCommand.SetCleanupMode">clean-up mode</see> is <see cref="CommitConfig.CleanupMode.STRIP"/> or
	/// <see cref="CommitConfig.CleanupMode.SCISSORS"/>, the value of git config
	/// <c>core.commentChar</c> will be used.
	/// </summary>
	/// <param name="commentChar">
	/// the comment character, or <c>null</c> to use the value from
	///            the git config
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetCommentCharacter(char? commentChar) {
		CheckCallable();
		this.commentChar = commentChar;
		return this;
	}

	/// <summary>Set whether to allow to create an empty commit</summary>
	/// <param name="allowEmpty">
	/// whether it should be allowed to create a commit which has the
	///            same tree as it's sole predecessor (a commit which doesn't
	///            change anything). By default when creating standard commits
	///            (without specifying paths) JGit allows to create such commits.
	///            When this flag is set to false an attempt to create an "empty"
	///            standard commit will lead to an EmptyCommitException.
	///            <para>
	///            By default when creating a commit containing only specified
	///            paths an attempt to create an empty commit leads to a
	///            <see cref="JGitInternalException"/>. By
	///            setting this flag to <c>true</c> this exception will not
	///            be thrown.</para>
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetAllowEmpty(bool allowEmpty) {
		this.allowEmpty = Boolean.ValueOf(allowEmpty);
		return this;
	}

	/// <summary>Get the commit message</summary>
	/// <value>the commit message used for the <c>commit</c></value>
	public virtual string Message => message;

	/// <summary>
	/// Sets the committer for this <c>commit</c>. If no committer is explicitly
	/// specified because this method is never called or called with <c>null</c>
	/// value then the committer will be deduced from config info in repository,
	/// with current time.
	/// </summary>
	/// <param name="committer">the committer used for the <c>commit</c></param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetCommitter(PersonIdent committer) {
		CheckCallable();
		this.committer = committer;
		return this;
	}

	/// <summary>
	/// Sets the committer for this <c>commit</c>. If no committer is explicitly
	/// specified because this method is never called then the committer will be
	/// deduced from config info in repository, with current time.
	/// </summary>
	/// <param name="name">the name of the committer used for the <c>commit</c></param>
	/// <param name="email">the email of the committer used for the <c>commit</c></param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetCommitter(string name, string email) {
		CheckCallable();
		return SetCommitter(new PersonIdent(name, email));
	}

	/// <summary>Get the committer</summary>
	/// <value>
	/// the committer used for the <c>commit</c>. If no committer was
	///         specified <c>null</c> is returned and the default
	///         <see cref="PersonIdent"/> of this repo is used
	///         during execution of the command
	/// </value>
	public virtual PersonIdent Committer => committer;

	/// <summary>
	/// Sets the author for this <c>commit</c>. If no author is explicitly
	/// specified because this method is never called or called with <c>null</c>
	/// value then the author will be set to the committer or to the original
	/// author when amending.
	/// </summary>
	/// <param name="author">the author used for the <c>commit</c></param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetAuthor(PersonIdent author) {
		CheckCallable();
		this.author = author;
		return this;
	}

	/// <summary>
	/// Sets the author for this <c>commit</c>. If no author is explicitly
	/// specified because this method is never called then the author will be set
	/// to the committer or to the original author when amending.
	/// </summary>
	/// <param name="name">the name of the author used for the <c>commit</c></param>
	/// <param name="email">the email of the author used for the <c>commit</c></param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetAuthor(string name, string email) {
		CheckCallable();
		return SetAuthor(new PersonIdent(name, email));
	}

	/// <summary>Get the author</summary>
	/// <value>
	/// the author used for the <c>commit</c>. If no author was
	///         specified <c>null</c> is returned and the default
	///         <see cref="PersonIdent"/> of this repo is used
	///         during execution of the command
	/// </value>
	public virtual PersonIdent Author => author;

	/// <summary>
	/// If set to true the Commit command automatically stages files that have
	/// been modified and deleted, but new files not known by the repository are
	/// not affected. This corresponds to the parameter -a on the command line.
	/// </summary>
	/// <param name="all">
	/// whether to auto-stage all files that have been modified and
	///            deleted
	/// </param>
	/// <returns><c>this</c></returns>
	/// <exception cref="JGitInternalException">in case of an illegal combination of arguments/ options</exception>
	public virtual CommitCommand SetAll(bool all) {
		CheckCallable();
		if (all && !only.IsEmpty()) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "--all", "--only"));
		}
		//$NON-NLS-1$
		this.all = all;
		return this;
	}

	/// <summary>
	/// Used to amend the tip of the current branch. If set to <c>true</c>, the
	/// previous commit will be amended. This is equivalent to --amend on the
	/// command line.
	/// </summary>
	/// <param name="amend">whether to amend the tip of the current branch</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetAmend(bool amend) {
		CheckCallable();
		this.amend = amend;
		return this;
	}

	/// <summary>Commit dedicated path only.</summary>
	/// <param name="only">path to commit (with <c>/</c> as separator)</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// This method can be called several times to add multiple paths. Full file
	/// paths are supported as well as directory paths; in the latter case this
	/// commits all files/directories below the specified path.
	/// </remarks>
	public virtual CommitCommand SetOnly(string only) {
		CheckCallable();
		if (all) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "--only", "--all"));
		}
		//$NON-NLS-1$
		string o = only.EndsWithOrdinal("/") ? only.SubstringTo(0, only.Length - 1) : only;
		// ignore duplicates
		if (!this.only.Contains(o)) {
			this.only.Add(o);
		}
		return this;
	}

	/// <summary>
	/// If set to true a change id will be inserted into the commit message
	///
	/// An existing change id is not replaced. An initial change id (I000...)
	/// will be replaced by the change id.
	/// </summary>
	/// <param name="insertChangeId">whether to insert a change id</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetInsertChangeId(bool insertChangeId) {
		CheckCallable();
		this.insertChangeId = insertChangeId;
		return this;
	}

	/// <summary>Override the message written to the reflog</summary>
	/// <param name="reflogComment">
	/// the comment to be written into the reflog or <c>null</c>
	///            to specify that no reflog should be written
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetReflogComment(string reflogComment) {
		this.reflogComment = reflogComment;
		useDefaultReflogMessage = false;
		return this;
	}

	/// <summary>Sets the <c>noVerify</c> option on this commit command.</summary>
	/// <param name="noVerify">
	/// Whether this commit should be verified by the pre-commit and
	///            commit-msg hooks.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// Both the pre-commit and commit-msg hooks can block a commit by their
	/// return value; setting this option to <c>true</c> will bypass these
	/// two hooks.
	/// </remarks>
	public virtual CommitCommand SetNoVerify(bool noVerify) {
		this.noVerify = noVerify;
		return this;
	}

	/// <summary>
	/// Skips the prepare-commit-msg hook for commits that JGit commands create
	/// internally (cherry-pick, rebase) and that can't yet stop in a resumable
	/// state when the hook fails.
	/// </summary>
	/// <returns><c>this</c></returns>
	internal virtual CommitCommand SkipPrepareCommitMsgHook() {
		this.skipPrepareCommitMsgHook = true;
		return this;
	}

	/// <summary>
	/// Set the output stream for all hook scripts executed by this command
	/// (pre-commit, prepare-commit-msg, commit-msg, post-commit). If not set
	/// it defaults to <c>System.out</c>.
	/// </summary>
	/// <param name="hookStdOut">the output stream for hook scripts executed by this command</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetHookOutputStream(PrintStream hookStdOut) {
		SetHookOutputStream(PreCommitHook.NAME, hookStdOut);
		SetHookOutputStream(PrepareCommitMsgHook.NAME, hookStdOut);
		SetHookOutputStream(CommitMsgHook.NAME, hookStdOut);
		SetHookOutputStream(PostCommitHook.NAME, hookStdOut);
		return this;
	}

	/// <summary>
	/// Set the error stream for all hook scripts executed by this command
	/// (pre-commit, prepare-commit-msg, commit-msg, post-commit). If not set
	/// it defaults to <c>System.err</c>.
	/// </summary>
	/// <param name="hookStdErr">the error stream for hook scripts executed by this command</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetHookErrorStream(PrintStream hookStdErr) {
		SetHookErrorStream(PreCommitHook.NAME, hookStdErr);
		SetHookErrorStream(PrepareCommitMsgHook.NAME, hookStdErr);
		SetHookErrorStream(CommitMsgHook.NAME, hookStdErr);
		SetHookErrorStream(PostCommitHook.NAME, hookStdErr);
		return this;
	}

	/// <summary>
	/// Set the output stream for a selected hook script executed by this command
	/// (pre-commit, prepare-commit-msg, commit-msg, post-commit). If not set
	/// it defaults to <c>System.out</c>.
	/// </summary>
	/// <param name="hookName">name of the hook to set the output stream for</param>
	/// <param name="hookStdOut">the output stream to use for the selected hook</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetHookOutputStream(string hookName, PrintStream hookStdOut) {
		if (!(PreCommitHook.NAME.Equals(hookName) || PrepareCommitMsgHook.NAME.Equals(hookName) || CommitMsgHook.NAME.Equals(hookName) || PostCommitHook.NAME.Equals(hookName))) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().illegalHookName, hookName));
		}
		hookOutRedirect.Put(hookName, hookStdOut);
		return this;
	}

	/// <summary>
	/// Set the error stream for a selected hook script executed by this command
	/// (pre-commit, prepare-commit-msg, commit-msg, post-commit). If not set
	/// it defaults to <c>System.err</c>.
	/// </summary>
	/// <param name="hookName">name of the hook to set the output stream for</param>
	/// <param name="hookStdErr">the output stream to use for the selected hook</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetHookErrorStream(string hookName, PrintStream hookStdErr) {
		if (!(PreCommitHook.NAME.Equals(hookName) || PrepareCommitMsgHook.NAME.Equals(hookName) || CommitMsgHook.NAME.Equals(hookName) || PostCommitHook.NAME.Equals(hookName))) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().illegalHookName, hookName));
		}
		hookErrRedirect.Put(hookName, hookStdErr);
		return this;
	}

	/// <summary>Sets the signing key</summary>
	/// <param name="signingKey">signing key (maybe <c>null</c>)</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// Per spec of user.signingKey: this will be sent to the GPG program as is,
	/// i.e. can be anything supported by the GPG program.
	/// </para>
	/// <para>
	/// Note, if none was set or <c>null</c> is specified a default will be
	/// obtained from the configuration.
	/// </para>
	/// </remarks>
	public virtual CommitCommand SetSigningKey(string signingKey) {
		CheckCallable();
		this.signingKey = signingKey;
		return this;
	}

	/// <summary>Sets whether the commit should be signed.</summary>
	/// <param name="sign">
	/// <c>true</c> to sign, <c>false</c> to not sign and
	///            <c>null</c> for default behavior (read from
	///            configuration)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetSign(bool? sign) {
		CheckCallable();
		this.signCommit = sign;
		return this;
	}

	/// <summary>Sets the <see cref="Signer"/> to use if the commit is to be signed.</summary>
	/// <param name="signer">to use; if <c>null</c>, the default signer will be used</param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetSigner(Signer signer) {
		CheckCallable();
		this.signer = signer;
		return this;
	}

	/// <summary>
	/// Sets an external <see cref="GpgConfig"/> to use. Whether it will be used is at
	/// the discretion of the <see cref="CommitCommand.SetSigner"/>.
	/// </summary>
	/// <param name="config">
	/// to set; if <c>null</c>, the config will be loaded from the
	///            git config of the repository
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetGpgConfig(GpgConfig config) {
		CheckCallable();
		this.gpgConfig = config;
		return this;
	}

	/// <summary>Sets a <see cref="CredentialsProvider"/></summary>
	/// <param name="credentialsProvider">
	/// the provider to use when querying for credentials (eg., during
	///            signing)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual CommitCommand SetCredentialsProvider(CredentialsProvider credentialsProvider) {
		this.credentialsProvider = credentialsProvider;
		return this;
	}
}
