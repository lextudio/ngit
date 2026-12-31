/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, 2025 Stefan Lay <stefan.lay@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileMode = NGit.FileMode;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using FilterFailedException = NGit.Api.Errors.FilterFailedException;
using IndexDiffFilter = NGit.Treewalk.Filter.IndexDiffFilter;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NameConflictTreeWalk = NGit.Treewalk.NameConflictTreeWalk;
using NoFilepatternException = NGit.Api.Errors.NoFilepatternException;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>
/// A class used to execute a <c>Add</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-add.html"/>
public class AddCommand : GitCommand<DirCache> {
	private List<string> filepatterns;

	private WorkingTreeIterator workingTreeIterator;

	// Update only known index entries, don't add new ones. If there's no file
	// for an index entry, remove it: stage deletions.
	private bool update = false;

	// If TRUE, also stage deletions, otherwise only update and add index
	// entries.
	// If not set explicitly
	private bool? all;

	// This defaults to true because it's what JGit has been doing
	// traditionally. The C git default would be false.
	private bool renormalize = true;

	/// <summary>Constructor for AddCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public AddCommand(global::NGit.Repository repo) : base(repo) {
		filepatterns = new ArrayList<string>();
	}

	/// <summary>Add a path to a file/directory whose content should be added.</summary>
	/// <param name="filepattern">
	/// repository-relative path of file/directory to add (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// <para>
	/// A directory name (e.g. <c>dir</c> to add <c>dir/file1</c> and
	/// <c>dir/file2</c>) can also be given to add all files in the
	/// directory, recursively. Fileglobs (e.g. *.c) are not yet supported.
	/// </para>
	/// <para>
	/// If a pattern <c>"."</c> is added, all changes in the git repository's
	/// working tree will be added.
	/// </para>
	/// <para>
	/// File patterns are required unless <c>isUpdate() == true</c> or
	/// <see cref="AddCommand.SetAll"/> is called. If so and no file patterns are given,
	/// all changes will be added (i.e., a file pattern of <c>"."</c> is
	/// implied).
	/// </para>
	/// </remarks>
	public virtual AddCommand AddFilepattern(string filepattern) {
		CheckCallable();
		filepatterns.Add(filepattern);
		return this;
	}

	/// <summary>Add paths to a file/directory whose content should be added.</summary>
	/// <param name="patterns">
	/// repository-relative paths of file/directory to add (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual AddCommand AddFilepatterns(params string[] patterns) {
		List.Of<string>(Objects.RequireNonNull<string[]>(patterns)).ForEach(new ConsumerLambda<string>((a0_) => this.AddFilepattern(a0_)));
		return this;
	}

	/// <summary>Add paths to a file/directory whose content should be added.</summary>
	/// <param name="patterns">
	/// repository-relative paths of file/directory to add (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual AddCommand AddFilepatterns(Collection<string> patterns) {
		if (patterns != null) {
			patterns.ForEach(new ConsumerLambda<string>((a0_) => this.AddFilepattern(a0_)));
		}
		return this;
	}

	/// <summary>Allow clients to provide their own implementation of a FileTreeIterator</summary>
	/// <param name="f">
	/// a <see cref="WorkingTreeIterator"/>
	///            object.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual AddCommand SetWorkingTreeIterator(WorkingTreeIterator f) {
		workingTreeIterator = f;
		return this;
	}

	/// <summary>
	/// Executes the <c>Add</c> command. Each instance of this class should only
	/// be used for one invocation of the command. Don't call this method twice
	/// on an instance.
	/// </summary>
	/// <exception cref="JGitInternalException">
	/// on errors, but also if <c>isUpdate() == true</c> _and_
	///             <see cref="AddCommand.SetAll"/> had been called
	/// </exception>
	/// <exception cref="NoFilepatternException">
	/// if no file patterns are given if <c>isUpdate() == false</c>
	///             and <see cref="AddCommand.SetAll"/> was not called
	/// </exception>
	public override DirCache Call() {
		CheckCallable();
		if (update && all != null) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().illegalCombinationOfArguments, "--update", "--all/--no-all"));
			//$NON-NLS-1$ //$NON-NLS-2$
		}
		bool addAll;
		if (filepatterns.IsEmpty()) {
			if (update || all != null) {
				addAll = true;
			}
			else {
				throw new NoFilepatternException(JGitText.Get().atLeastOnePatternIsRequired);
			}
		}
		else {
			addAll = filepatterns.Contains(".");
			//$NON-NLS-1$
			if (all == null && !update) {
				all = Boolean.TRUE;
			}
		}
		bool stageDeletions = update || (all != null && all.BooleanValue());
		DirCache dc = null;
		try {
			using (ObjectInserter inserter = repo.NewObjectInserter())
			using (NameConflictTreeWalk tw = new NameConflictTreeWalk(repo))
			{
				tw.SetOperationType(TreeWalk.OperationType.CHECKIN_OP);
				dc = repo.LockDirCache();
				DirCacheBuilder builder = dc.Builder();
				tw.AddTree(new DirCacheBuildIterator(builder));
				if (workingTreeIterator == null) {
					workingTreeIterator = new FileTreeIterator(repo);
				}
				workingTreeIterator.SetDirCacheIterator(tw, 0);
				tw.AddTree(workingTreeIterator);
				TreeFilter pathFilter = null;
				if (!addAll) {
					pathFilter = PathFilterGroup.CreateFromStrings(filepatterns);
				}
				if (!renormalize) {
					if (pathFilter == null) {
						tw.Filter = new IndexDiffFilter(0, 1);
					}
					else {
						tw.Filter = AndTreeFilter.Create(new IndexDiffFilter(0, 1), pathFilter);
					}
				}
				else if (pathFilter != null) {
					tw.Filter = pathFilter;
				}
				byte[] lastAdded = null;
				while (tw.Next()) {
					DirCacheIterator c = tw.GetTree<DirCacheIterator>(0, typeof(DirCacheIterator));
					WorkingTreeIterator f = tw.GetTree<WorkingTreeIterator>(1, typeof(WorkingTreeIterator));
					if (c == null && f != null && f.IsEntryIgnored()) {
						// file is not in index but is ignored, do nothing
						continue;
					}
					else if (c == null && update) {
						// Only update of existing entries was requested.
						continue;
					}
					DirCacheEntry entry = c != null ? c.DirCacheEntry : null;
					if (entry != null && entry.Stage > 0 && lastAdded != null && lastAdded.Length == tw.PathLength && tw.IsPathPrefix(lastAdded, lastAdded.Length) == 0) {
						// In case of an existing merge conflict the
						// DirCacheBuildIterator iterates over all stages of
						// this path, we however want to add only one
						// new DirCacheEntry per path.
						continue;
					}
					if (tw.IsSubtree && !tw.IsDirectoryFileConflict) {
						tw.EnterSubtree();
						continue;
					}
					if (f == null) {
						// working tree file does not exist
						if (entry != null && (!stageDeletions || FileMode.GITLINK == entry.FileMode)) {
							builder.Add(entry);
						}
						continue;
					}
					if (entry != null && entry.IsAssumeValid) {
						// Index entry is marked assume valid. Even though
						// the user specified the file to be added JGit does
						// not consider the file for addition.
						builder.Add(entry);
						continue;
					}
					if ((f.EntryRawMode == FileMode.TYPE_TREE && f.GetIndexFileMode(c) != FileMode.GITLINK) || (f.EntryRawMode == FileMode.TYPE_GITLINK && f.GetIndexFileMode(c) == FileMode.TREE)) {
						// Index entry exists and is symlink, gitlink or file,
						// otherwise the tree would have been entered above.
						// Replace the index entry by diving into tree of files.
						tw.EnterSubtree();
						continue;
					}
					byte[] path = tw.RawPath;
					if (entry == null || entry.Stage > 0) {
						entry = new DirCacheEntry(path);
					}
					FileMode mode = f.GetIndexFileMode(c);
					entry.FileMode = mode;
					if (FileMode.GITLINK != mode) {
						entry.SetLength(f.EntryLength);
						entry.SetLastModified(f.EntryLastModifiedInstant);
						long len = f.GetEntryContentLength();
						// We read and filter the content multiple times.
						// f.getEntryContentLength() reads and filters the input and
						// inserter.insert(...) does it again. That's because an
						// ObjectInserter needs to know the length before it starts
						// inserting. TODO: Fix this by using Buffers.
						using (InputStream @in = f.OpenEntryStream())
						{
							ObjectId id = inserter.Insert(Constants.OBJ_BLOB, len, @in);
							entry.SetObjectId(id);
						}
					}
					else {
						entry.Length = 0;
						entry.SetLastModified(Instant.OfEpochSecond(0));
						entry.SetObjectId(f.GetEntryObjectId());
					}
					builder.Add(entry);
					lastAdded = path;
				}
				inserter.Flush();
				builder.Commit();
				SetCallable(false);
			}
		}
		catch (System.IO.IOException e) {
			System.Exception cause = e.GetCause();
			if (cause != null && cause is FilterFailedException) {
				throw (FilterFailedException)cause;
			}
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfAddCommand, e);
		}
		finally {
			if (dc != null) {
				dc.Unlock();
			}
		}
		return dc;
	}

	/// <summary>
	/// Set whether to only match against already tracked files. If
	/// <c>update == true</c>, re-sets a previous <see cref="AddCommand.SetAll"/>.
	/// </summary>
	/// <param name="update">
	/// If set to true, the command only matches <c>filepattern</c>
	///            against already tracked files in the index rather than the
	///            working tree. That means that it will never stage new files,
	///            but that it will stage modified new contents of tracked files
	///            and that it will remove files from the index if the
	///            corresponding files in the working tree have been removed. In
	///            contrast to the git command line a <c>filepattern</c> must
	///            exist also if update is set to true as there is no concept of
	///            a working directory here.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual AddCommand SetUpdate(bool update) {
		this.update = update;
		return this;
	}

	/// <summary>Whether to only match against already tracked files</summary>
	/// <value>whether to only match against already tracked files</value>
	public virtual bool IsUpdate => update;

	/// <summary>
	/// Defines whether the command will renormalize by re-applying the "clean"
	/// process to tracked files.
	/// </summary>
	/// <param name="renormalize">whether to renormalize tracked files</param>
	/// <returns><c>this</c></returns>
	/// <remarks>This does not automatically call <see cref="AddCommand.SetUpdate"/>.</remarks>
	public virtual AddCommand SetRenormalize(bool renormalize) {
		this.renormalize = renormalize;
		return this;
	}

	/// <summary>
	/// Tells whether the command will renormalize by re-applying the "clean"
	/// process to tracked files.
	/// </summary>
	/// <value>whether files will be renormalized</value>
	/// <remarks>
	/// <para>
	/// For legacy reasons, this is <c>true</c> by default.
	/// </para>
	/// <para>
	/// This setting is independent of <see cref="AddCommand.IsUpdate"/>. In C git,
	/// command-line option --renormalize implies --update.
	/// </para>
	/// </remarks>
	public virtual bool IsRenormalize => renormalize;

	/// <summary>
	/// Defines whether the command will use '--all' mode: update existing index
	/// entries, add new entries, and remove index entries for which there is no
	/// file. (In other words: also stage deletions.)
	/// </summary>
	/// <param name="all">whether to enable '--all' mode</param>
	/// <returns><c>this</c></returns>
	/// <remarks>The setting is independent of <see cref="AddCommand.SetUpdate"/>.</remarks>
	public virtual AddCommand SetAll(bool all) {
		this.all = Boolean.ValueOf(all);
		return this;
	}

	/// <summary>Tells whether '--all' has been set for this command.</summary>
	/// <value><c>true</c> if it was set; <c>false</c> otherwise</value>
	public virtual bool IsAll => all != null && all.BooleanValue();
}
