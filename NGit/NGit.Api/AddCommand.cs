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
using Repository = NGit.Repository;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * A class used to execute a {@code Add} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-add.html"
 *      >Git documentation about Add</a>
 */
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

	/*
	 * Constructor for AddCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public AddCommand(Repository repo) : base(repo) {
		filepatterns = new ArrayList<string>();
	}

	/*
	 * Add a path to a file/directory whose content should be added.
	 * <p>
	 * A directory name (e.g. <code>dir</code> to add <code>dir/file1</code> and
	 * <code>dir/file2</code>) can also be given to add all files in the
	 * directory, recursively. Fileglobs (e.g. *.c) are not yet supported.
	 * </p>
	 * <p>
	 * If a pattern {@code "."} is added, all changes in the git repository's
	 * working tree will be added.
	 * </p>
	 * <p>
	 * File patterns are required unless {@code isUpdate() == true} or
	 * {@link #setAll(boolean)} is called. If so and no file patterns are given,
	 * all changes will be added (i.e., a file pattern of {@code "."} is
	 * implied).
	 * </p>
	 *
	 * @param filepattern
	 *            repository-relative path of file/directory to add (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 */
	public virtual AddCommand AddFilepattern(string filepattern) {
		CheckCallable();
		filepatterns.Add(filepattern);
		return this;
	}

	/*
	 * Add paths to a file/directory whose content should be added.
	 *
	 * @param patterns
	 *            repository-relative paths of file/directory to add (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 * @since 7.6
	 */
	public virtual AddCommand AddFilepatterns(params string[] patterns) {
		List.Of<string>(Objects.RequireNonNull<string[]>(patterns)).ForEach(new ConsumerLambda<string>((a0_) => this.AddFilepattern(a0_)));
		return this;
	}

	/*
	 * Add paths to a file/directory whose content should be added.
	 *
	 * @param patterns
	 *            repository-relative paths of file/directory to add (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 * @since 7.6
	 */
	public virtual AddCommand AddFilepatterns(Collection<string> patterns) {
		if (patterns != null) {
			patterns.ForEach(new ConsumerLambda<string>((a0_) => this.AddFilepattern(a0_)));
		}
		return this;
	}

	/*
	 * Allow clients to provide their own implementation of a FileTreeIterator
	 *
	 * @param f
	 *            a {@link org.eclipse.jgit.treewalk.WorkingTreeIterator}
	 *            object.
	 * @return {@code this}
	 */
	public virtual AddCommand SetWorkingTreeIterator(WorkingTreeIterator f) {
		workingTreeIterator = f;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Add} command. Each instance of this class should only
	 * be used for one invocation of the command. Don't call this method twice
	 * on an instance.
	 * </p>
	 *
	 * @throws JGitInternalException
	 *             on errors, but also if {@code isUpdate() == true} _and_
	 *             {@link #setAll(boolean)} had been called
	 * @throws NoFilepatternException
	 *             if no file patterns are given if {@code isUpdate() == false}
	 *             and {@link #setAll(boolean)} was not called
	 */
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
						tw.SetFilter(new IndexDiffFilter(0, 1));
					}
					else {
						tw.SetFilter(AndTreeFilter.Create(new IndexDiffFilter(0, 1), pathFilter));
					}
				}
				else if (pathFilter != null) {
					tw.SetFilter(pathFilter);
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
					DirCacheEntry entry = c != null ? c.GetDirCacheEntry() : null;
					if (entry != null && entry.GetStage() > 0 && lastAdded != null && lastAdded.Length == tw.GetPathLength() && tw.IsPathPrefix(lastAdded, lastAdded.Length) == 0) {
						// In case of an existing merge conflict the
						// DirCacheBuildIterator iterates over all stages of
						// this path, we however want to add only one
						// new DirCacheEntry per path.
						continue;
					}
					if (tw.IsSubtree() && !tw.IsDirectoryFileConflict()) {
						tw.EnterSubtree();
						continue;
					}
					if (f == null) {
						// working tree file does not exist
						if (entry != null && (!stageDeletions || FileMode.GITLINK == entry.GetFileMode())) {
							builder.Add(entry);
						}
						continue;
					}
					if (entry != null && entry.IsAssumeValid()) {
						// Index entry is marked assume valid. Even though
						// the user specified the file to be added JGit does
						// not consider the file for addition.
						builder.Add(entry);
						continue;
					}
					if ((f.GetEntryRawMode() == FileMode.TYPE_TREE && f.GetIndexFileMode(c) != FileMode.GITLINK) || (f.GetEntryRawMode() == FileMode.TYPE_GITLINK && f.GetIndexFileMode(c) == FileMode.TREE)) {
						// Index entry exists and is symlink, gitlink or file,
						// otherwise the tree would have been entered above.
						// Replace the index entry by diving into tree of files.
						tw.EnterSubtree();
						continue;
					}
					byte[] path = tw.GetRawPath();
					if (entry == null || entry.GetStage() > 0) {
						entry = new DirCacheEntry(path);
					}
					FileMode mode = f.GetIndexFileMode(c);
					entry.SetFileMode(mode);
					if (FileMode.GITLINK != mode) {
						entry.SetLength(f.GetEntryLength());
						entry.SetLastModified(f.GetEntryLastModifiedInstant());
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
						entry.SetLength(0);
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

	/*
	 * Set whether to only match against already tracked files. If
	 * {@code update == true}, re-sets a previous {@link #setAll(boolean)}.
	 *
	 * @param update
	 *            If set to true, the command only matches {@code filepattern}
	 *            against already tracked files in the index rather than the
	 *            working tree. That means that it will never stage new files,
	 *            but that it will stage modified new contents of tracked files
	 *            and that it will remove files from the index if the
	 *            corresponding files in the working tree have been removed. In
	 *            contrast to the git command line a {@code filepattern} must
	 *            exist also if update is set to true as there is no concept of
	 *            a working directory here.
	 * @return {@code this}
	 */
	public virtual AddCommand SetUpdate(bool update) {
		this.update = update;
		return this;
	}

	/*
	 * Whether to only match against already tracked files
	 *
	 * @return whether to only match against already tracked files
	 */
	public virtual bool IsUpdate() {
		return update;
	}

	/*
	 * Defines whether the command will renormalize by re-applying the "clean"
	 * process to tracked files.
	 * <p>
	 * This does not automatically call {@link #setUpdate(boolean)}.
	 * </p>
	 *
	 * @param renormalize
	 *            whether to renormalize tracked files
	 * @return {@code this}
	 * @since 6.6
	 */
	public virtual AddCommand SetRenormalize(bool renormalize) {
		this.renormalize = renormalize;
		return this;
	}

	/*
	 * Tells whether the command will renormalize by re-applying the "clean"
	 * process to tracked files.
	 * <p>
	 * For legacy reasons, this is {@code true} by default.
	 * </p>
	 * <p>
	 * This setting is independent of {@link #isUpdate()}. In C git,
	 * command-line option --renormalize implies --update.
	 * </p>
	 *
	 * @return whether files will be renormalized
	 * @since 6.6
	 */
	public virtual bool IsRenormalize() {
		return renormalize;
	}

	/*
	 * Defines whether the command will use '--all' mode: update existing index
	 * entries, add new entries, and remove index entries for which there is no
	 * file. (In other words: also stage deletions.)
	 * <p>
	 * The setting is independent of {@link #setUpdate(boolean)}.
	 * </p>
	 *
	 * @param all
	 *            whether to enable '--all' mode
	 * @return {@code this}
	 * @since 7.2
	 */
	public virtual AddCommand SetAll(bool all) {
		this.all = Boolean.ValueOf(all);
		return this;
	}

	/*
	 * Tells whether '--all' has been set for this command.
	 *
	 * @return {@code true} if it was set; {@code false} otherwise
	 * @since 7.2
	 */
	public virtual bool IsAll() {
		return all != null && all.BooleanValue();
	}
}
