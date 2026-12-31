/*
 * Copyright (C) 2012, GitHub Inc. and others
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
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using CommitBuilder = NGit.CommitBuilder;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheEditor = NGit.Dircache.DirCacheEditor;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using FileUtils = NGit.Util.FileUtils;
using IRef = NGit.IRef;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using IndexDiffFilter = NGit.Treewalk.Filter.IndexDiffFilter;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PersonIdent = NGit.PersonIdent;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SkipWorkTreeFilter = NGit.Treewalk.Filter.SkipWorkTreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using UnmergedPathException = NGit.Errors.UnmergedPathException;
using UnmergedPathsException = NGit.Api.Errors.UnmergedPathsException;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;

/// <summary>
/// Command class to stash changes in the working directory and index in a
/// commit.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"/>
public class StashCreateCommand : GitCommand<RevCommit> {
	[Sharpen.JavaName("MSG_INDEX")] private const string MsgIndex = "index on {0}: {1} {2}";

	//$NON-NLS-1$
	[Sharpen.JavaName("MSG_UNTRACKED")] private const string MsgUntracked = "untracked files on {0}: {1} {2}";

	//$NON-NLS-1$
	[Sharpen.JavaName("MSG_WORKING_DIR")] private const string MsgWorkingDir = "WIP on {0}: {1} {2}";

	//$NON-NLS-1$
	private string indexMessage = MsgIndex;

	private string workingDirectoryMessage = MsgWorkingDir;

	private string @ref = Constants.RStash;

	private PersonIdent person;

	private bool includeUntracked;

	/// <summary>Create a command to stash changes in the working directory and index</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public StashCreateCommand(global::NGit.Repository repo) : base(repo) {
		person = new PersonIdent(repo);
	}

	/// <summary>Set the message used when committing index changes</summary>
	/// <param name="message">the stash message</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// The message will be formatted with the current branch, abbreviated commit
	/// id, and short commit message when used.
	/// </remarks>
	public virtual StashCreateCommand SetIndexMessage(string message) {
		indexMessage = message;
		return this;
	}

	/// <summary>Set the message used when committing working directory changes</summary>
	/// <param name="message">the working directory message</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// The message will be formatted with the current branch, abbreviated commit
	/// id, and short commit message when used.
	/// </remarks>
	public virtual StashCreateCommand SetWorkingDirectoryMessage(string message) {
		workingDirectoryMessage = message;
		return this;
	}

	/// <summary>Set the person to use as the author and committer in the commits made</summary>
	/// <param name="person">
	/// the <see cref="PersonIdent"/> of the person who
	///            creates the stash.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual StashCreateCommand SetPerson(PersonIdent person) {
		this.person = person;
		return this;
	}

	/// <summary>
	/// Set the reference to update with the stashed commit id If null, no
	/// reference is updated
	/// </summary>
	/// <param name="ref">the name of the <c>Ref</c> to update</param>
	/// <returns><c>this</c></returns>
	/// <remarks>This value defaults to <see cref="Constants.RStash"/></remarks>
	public virtual StashCreateCommand SetRef(string @ref) {
		this.@ref = @ref;
		return this;
	}

	/// <summary>Whether to include untracked files in the stash.</summary>
	/// <param name="includeUntracked">whether to include untracked files in the stash</param>
	/// <returns><c>this</c></returns>
	public virtual StashCreateCommand SetIncludeUntracked(bool includeUntracked) {
		this.includeUntracked = includeUntracked;
		return this;
	}

	private RevCommit ParseCommit(ObjectReader reader, ObjectId headId) {
		using (RevWalk walk = new RevWalk(reader))
		{
			return walk.ParseCommit(headId);
		}
	}

	private CommitBuilder CreateBuilder() {
		CommitBuilder builder = new CommitBuilder();
		PersonIdent author = person;
		if (author == null) {
			author = new PersonIdent(repo);
		}
		builder.Author = author;
		builder.Committer = author;
		return builder;
	}

	private void UpdateStashRef(ObjectId commitId, PersonIdent refLogIdent, string refLogMessage) {
		if (@ref == null) {
			return;
		}
		IRef currentRef = repo.FindRef(@ref);
		RefUpdate refUpdate = repo.UpdateRef(@ref);
		refUpdate.SetNewObjectId(commitId);
		refUpdate.SetRefLogIdent(refLogIdent);
		refUpdate.SetRefLogMessage(refLogMessage, false);
		refUpdate.SetForceRefLog(true);
		if (currentRef != null) {
			refUpdate.SetExpectedOldObjectId(currentRef.ObjectId);
		}
		else {
			refUpdate.SetExpectedOldObjectId(ObjectId.ZeroId());
		}
		refUpdate.ForceUpdate();
	}

	private IRef Head {
		get {
			try {
				IRef head = repo.ExactRef(Constants.Head);
				if (head == null || head.ObjectId == null) {
					throw new NoHeadException(JGitText.Get().headRequiredToStash);
				}
				return head;
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(JGitText.Get().stashFailed, e);
			}
		}
	}

	internal sealed class PathEdit_1 : DirCacheEditor.PathEdit {
		internal PathEdit_1(StashCreateCommand outer_, DirCacheEntry val_entry, DirCacheEntry base0_) : base(base0_) {
			this.outer_ = outer_;
			this.val_entry = val_entry;
		}

		public override void Apply(DirCacheEntry ent) {
			ent.CopyMetaData(val_entry);
		}

		internal readonly DirCacheEntry val_entry;

		internal readonly StashCreateCommand outer_;
	}

	/// <summary>
	/// Stash the contents on the working directory and index in separate commits
	/// and reset to the current HEAD commit.
	/// </summary>
	public override RevCommit Call() {
		CheckCallable();
		List<string> deletedFiles = new ArrayList<string>();
		IRef head = Head;
		try {
			using (ObjectReader reader = repo.NewObjectReader())
			{
				RevCommit headCommit = ParseCommit(reader, head.ObjectId);
				DirCache cache = repo.LockDirCache();
				ObjectId commitId;
				try {
					using (ObjectInserter inserter = repo.NewObjectInserter())
					using (TreeWalk treeWalk = new TreeWalk(repo, reader))
					{
						treeWalk.IsRecursive = true;
						treeWalk.AddTree(headCommit.Tree);
						treeWalk.AddTree(new DirCacheIterator(cache));
						treeWalk.AddTree(new FileTreeIterator(repo));
						treeWalk.GetTree<FileTreeIterator>(2, typeof(FileTreeIterator)).SetDirCacheIterator(treeWalk, 1);
						treeWalk.Filter = AndTreeFilter.Create(new SkipWorkTreeFilter(1), new IndexDiffFilter(1, 2));
						// Return null if no local changes to stash
						if (!treeWalk.Next()) {
							return null;
						}
						MutableObjectId id = new MutableObjectId();
						List<DirCacheEditor.PathEdit> wtEdits = new ArrayList<DirCacheEditor.PathEdit>();
						List<string> wtDeletes = new ArrayList<string>();
						List<DirCacheEntry> untracked = new ArrayList<DirCacheEntry>();
						bool hasChanges = false;
						do {
							AbstractTreeIterator headIter = treeWalk.GetTree<AbstractTreeIterator>(0, typeof(AbstractTreeIterator));
							DirCacheIterator indexIter = treeWalk.GetTree<DirCacheIterator>(1, typeof(DirCacheIterator));
							WorkingTreeIterator wtIter = treeWalk.GetTree<WorkingTreeIterator>(2, typeof(WorkingTreeIterator));
							if (indexIter != null && !indexIter.DirCacheEntry.IsMerged) {
								throw new UnmergedPathsException(new UnmergedPathException(indexIter.DirCacheEntry));
							}
							if (wtIter != null) {
								if (indexIter == null && headIter == null && !includeUntracked) {
									continue;
								}
								hasChanges = true;
								if (indexIter != null && wtIter.IdEqual(indexIter)) {
									continue;
								}
								if (headIter != null && wtIter.IdEqual(headIter)) {
									continue;
								}
								treeWalk.GetObjectId(id, 0);
								DirCacheEntry entry = new DirCacheEntry(treeWalk.RawPath);
								entry.SetLength(wtIter.EntryLength);
								entry.SetLastModified(wtIter.EntryLastModifiedInstant);
								entry.FileMode = wtIter.EntryFileMode;
								long contentLength = wtIter.GetEntryContentLength();
								using (InputStream @in = wtIter.OpenEntryStream())
								{
									entry.SetObjectId(inserter.Insert(Constants.ObjBlob, contentLength, @in));
								}
								if (indexIter == null && headIter == null) {
									untracked.Add(entry);
								}
								else {
									wtEdits.Add(new PathEdit_1(this, entry, entry));
								}
							}
							hasChanges = true;
							if (wtIter == null && headIter != null) {
								wtDeletes.Add(treeWalk.PathString);
							}
						} while (treeWalk.Next());
						if (!hasChanges) {
							return null;
						}
						string branch = global::NGit.Repository.ShortenRefName(head.Target.Name);
						// Commit index changes
						CommitBuilder builder = CreateBuilder();
						builder.SetParentId(headCommit);
						builder.SetTreeId(cache.WriteTree(inserter));
						builder.Message = MessageFormat.Format(indexMessage, branch, headCommit.Abbreviate(Constants.ObjectIdAbbrevStringLength).Name(), headCommit.ShortMessage);
						ObjectId indexCommit = inserter.Insert(builder);
						// Commit untracked changes
						ObjectId untrackedCommit = null;
						if (!untracked.IsEmpty()) {
							DirCache untrackedDirCache = DirCache.NewInCore();
							DirCacheBuilder untrackedBuilder = untrackedDirCache.Builder();
							foreach (DirCacheEntry entry in untracked) {
								untrackedBuilder.Add(entry);
							}
							untrackedBuilder.Finish();
							builder.SetParentIds(new ObjectId[0]);
							builder.SetTreeId(untrackedDirCache.WriteTree(inserter));
							builder.Message = MessageFormat.Format(MsgUntracked, branch, headCommit.Abbreviate(Constants.ObjectIdAbbrevStringLength).Name(), headCommit.ShortMessage);
							untrackedCommit = inserter.Insert(builder);
						}
						// Commit working tree changes
						if (!wtEdits.IsEmpty() || !wtDeletes.IsEmpty()) {
							DirCacheEditor editor = cache.Editor();
							foreach (DirCacheEditor.PathEdit edit in wtEdits) {
								editor.Add(edit);
							}
							foreach (string path in wtDeletes) {
								editor.Add(new DirCacheEditor.DeletePath(path));
							}
							editor.Finish();
						}
						builder.SetParentId(headCommit);
						builder.AddParentId(indexCommit);
						if (untrackedCommit != null) {
							builder.AddParentId(untrackedCommit);
						}
						builder.Message = MessageFormat.Format(workingDirectoryMessage, branch, headCommit.Abbreviate(Constants.ObjectIdAbbrevStringLength).Name(), headCommit.ShortMessage);
						builder.SetTreeId(cache.WriteTree(inserter));
						commitId = inserter.Insert(builder);
						inserter.Flush();
						UpdateStashRef(commitId, builder.Author, builder.Message);
						// Remove untracked files
						if (includeUntracked) {
							foreach (DirCacheEntry entry in untracked) {
								string repoRelativePath = entry.PathString;
								File file = new File(repo.WorkTree, repoRelativePath);
								FileUtils.Delete(file);
								deletedFiles.Add(repoRelativePath);
							}
						}
					}
				}
				finally {
					cache.Unlock();
				}
				// Hard reset to HEAD
				(new ResetCommand(repo)).SetMode(ResetCommand.ResetType.Hard).Call();
				// Return stashed commit
				return ParseCommit(reader, commitId);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashFailed, e);
		}
		finally {
			if (!deletedFiles.IsEmpty()) {
				repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(null, deletedFiles));
			}
		}
	}
}
