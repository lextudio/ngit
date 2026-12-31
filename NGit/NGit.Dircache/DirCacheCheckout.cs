/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Roger C. Soares <rogersoares@intelinet.com.br>
 * Copyright (C) 2006, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, Chrisian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2019, 2020, Andre Bossert <andre.bossert@siemens.com>
 * Copyright (C) 2017, 2025, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using CanceledException = NGit.Api.Errors.CanceledException;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using CheckoutConflictException = NGit.Errors.CheckoutConflictException;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using FilterFailedException = NGit.Api.Errors.FilterFailedException;
using IProgressMonitor = NGit.IProgressMonitor;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using IndexWriteException = NGit.Errors.IndexWriteException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NameConflictTreeWalk = NGit.Treewalk.NameConflictTreeWalk;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using Repository = NGit.Repository;
using SystemReader = NGit.Util.SystemReader;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/// <summary>This class handles checking out one or two trees merging with the index.</summary>
public class DirCacheCheckout {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(DirCacheCheckout));

	[Sharpen.JavaName("MAX_EXCEPTION_TEXT_SIZE")] private const int MaxExceptionTextSize = 10 * 1024;

	/// <summary>Metadata used in checkout process</summary>
	public class CheckoutMetadata {
		/// <summary>git attributes</summary>
		public readonly CoreConfig.EolStreamType eolStreamType;

		/// <summary>filter command to apply</summary>
		public readonly string smudgeFilterCommand;

		/// <param name="eolStreamType">how to convert EOL characters during stream conversion</param>
		/// <param name="smudgeFilterCommand">command used as smudge filter during checkout</param>
		public CheckoutMetadata(CoreConfig.EolStreamType eolStreamType, string smudgeFilterCommand) {
			this.eolStreamType = eolStreamType;
			this.smudgeFilterCommand = smudgeFilterCommand;
		}

		internal static DirCacheCheckout.CheckoutMetadata EMPTY = new DirCacheCheckout.CheckoutMetadata(CoreConfig.EolStreamType.Direct, null);
	}

	private Repository repo;

	private Map<string, DirCacheCheckout.CheckoutMetadata> updated = new LinkedHashMap<string, DirCacheCheckout.CheckoutMetadata>();

	private Set<string> existing;

	private ArrayList<string> conflicts = new ArrayList<string>();

	private TreeSet<string> removed;

	private ArrayList<string> kept = new ArrayList<string>();

	private ObjectId mergeCommitTree;

	private DirCache dc;

	private DirCacheBuilder builder;

	private NameConflictTreeWalk walk;

	private ObjectId headCommitTree;

	private WorkingTreeIterator workingTree;

	private bool failOnConflict = true;

	private bool force = false;

	private ArrayList<string> toBeDeleted = new ArrayList<string>();

	private bool initialCheckout;

	private bool performingCheckout;

	private global::NGit.Dircache.Checkout checkout;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Get list of updated paths and smudgeFilterCommands</summary>
	/// <value>a list of updated paths and smudgeFilterCommands</value>
	public virtual Map<string, DirCacheCheckout.CheckoutMetadata> Updated => updated;

	/// <summary>Get a list of conflicts created by this checkout</summary>
	/// <value>a list of conflicts created by this checkout</value>
	public virtual List<string> Conflicts => conflicts;

	/// <summary>
	/// Get list of paths of files which couldn't be deleted during last call to
	/// <see cref="DirCacheCheckout.Checkout"/>
	/// </summary>
	/// <value>
	/// a list of paths (relative to the start of the working tree) of
	///         files which couldn't be deleted during last call to
	///         <see cref="DirCacheCheckout.Checkout"/> . <see cref="DirCacheCheckout.Checkout"/> detected that these
	///         files should be deleted but the deletion in the filesystem failed
	///         (e.g. because a file was locked). To have a consistent state of
	///         the working tree these files have to be deleted by the callers of
	///         <see cref="DirCacheCheckout"/>.
	/// </value>
	public virtual List<string> ToBeDeleted => toBeDeleted;

	/// <summary>Get list of all files removed by this checkout</summary>
	/// <value>a list of all files removed by this checkout</value>
	public virtual List<string> Removed => new ArrayList<string>(removed);

	/// <summary>
	/// Constructs a DirCacheCeckout for merging and checking out two trees (HEAD
	/// and mergeCommitTree) and the index.
	/// </summary>
	/// <param name="repo">the repository in which we do the checkout</param>
	/// <param name="headCommitTree">the id of the tree of the head commit</param>
	/// <param name="dc">the (already locked) Dircache for this repo</param>
	/// <param name="mergeCommitTree">the id of the tree we want to fast-forward to</param>
	/// <param name="workingTree">an iterator over the repositories Working Tree</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public DirCacheCheckout(Repository repo, ObjectId headCommitTree, DirCache dc, ObjectId mergeCommitTree, WorkingTreeIterator workingTree) {
		this.repo = repo;
		this.dc = dc;
		this.headCommitTree = headCommitTree;
		this.mergeCommitTree = mergeCommitTree;
		this.workingTree = workingTree;
		this.initialCheckout = !repo.IsBare && !repo.IndexFile.Exists();
		bool caseInsensitive = !repo.IsBare && repo.IsWorkTreeCaseInsensitive;
		this.removed = caseInsensitive ? new TreeSet<string>(new ComparatorLambda<string>((a0_, a1_) => a0_.CompareToIgnoreCase(a1_))) : new TreeSet<string>();
		this.existing = caseInsensitive ? new TreeSet<string>(new ComparatorLambda<string>((a0_, a1_) => a0_.CompareToIgnoreCase(a1_))) : null;
	}

	/// <summary>
	/// Constructs a DirCacheCeckout for merging and checking out two trees (HEAD
	/// and mergeCommitTree) and the index. As iterator over the working tree
	/// this constructor creates a standard
	/// <see cref="FileTreeIterator"/>
	/// </summary>
	/// <param name="repo">the repository in which we do the checkout</param>
	/// <param name="headCommitTree">the id of the tree of the head commit</param>
	/// <param name="dc">the (already locked) Dircache for this repo</param>
	/// <param name="mergeCommitTree">the id of the tree we want to fast-forward to</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public DirCacheCheckout(Repository repo, ObjectId headCommitTree, DirCache dc, ObjectId mergeCommitTree) : this(repo, headCommitTree, dc, mergeCommitTree, new FileTreeIterator(repo)) {
	}

	/// <summary>
	/// Constructs a DirCacheCeckout for checking out one tree, merging with the
	/// index.
	/// </summary>
	/// <param name="repo">the repository in which we do the checkout</param>
	/// <param name="dc">the (already locked) Dircache for this repo</param>
	/// <param name="mergeCommitTree">the id of the tree we want to fast-forward to</param>
	/// <param name="workingTree">an iterator over the repositories Working Tree</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public DirCacheCheckout(Repository repo, DirCache dc, ObjectId mergeCommitTree, WorkingTreeIterator workingTree) : this(repo, null, dc, mergeCommitTree, workingTree) {
	}

	/// <summary>
	/// Constructs a DirCacheCeckout for checking out one tree, merging with the
	/// index. As iterator over the working tree this constructor creates a
	/// standard <see cref="FileTreeIterator"/>
	/// </summary>
	/// <param name="repo">the repository in which we do the checkout</param>
	/// <param name="dc">the (already locked) Dircache for this repo</param>
	/// <param name="mergeCommitTree">the id of the tree of the</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public DirCacheCheckout(Repository repo, DirCache dc, ObjectId mergeCommitTree) : this(repo, null, dc, mergeCommitTree, new FileTreeIterator(repo)) {
	}

	/// <summary>
	/// Set a progress monitor which can be passed to built-in filter commands,
	/// providing progress information for long running tasks.
	/// </summary>
	/// <param name="monitor">the <see cref="IProgressMonitor"/></param>
	public virtual void SetProgressMonitor(IProgressMonitor monitor) {
		this.monitor = monitor != null ? monitor : NullProgressMonitor.Instance;
	}

	/// <summary>
	/// Scan head, index and merge tree. Used during normal checkout or merge
	/// operations.
	/// </summary>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void PreScanTwoTrees() {
		removed.Clear();
		updated.Clear();
		conflicts.Clear();
		walk = new NameConflictTreeWalk(repo);
		builder = dc.Builder();
		walk.SetHead(AddTree(walk, headCommitTree));
		AddTree(walk, mergeCommitTree);
		int dciPos = walk.AddTree(new DirCacheBuildIterator(builder));
		walk.AddTree(workingTree);
		workingTree.SetDirCacheIterator(walk, dciPos);
		while (walk.Next()) {
			ProcessEntry(walk.GetTree<CanonicalTreeParser>(0, typeof(CanonicalTreeParser)), walk.GetTree<CanonicalTreeParser>(1, typeof(CanonicalTreeParser)), walk.GetTree<DirCacheBuildIterator>(2, typeof(DirCacheBuildIterator)), walk.GetTree<WorkingTreeIterator>(3, typeof(WorkingTreeIterator)));
			if (walk.IsSubtree) {
				walk.EnterSubtree();
			}
		}
	}

	/// <summary>
	/// Scan index and merge tree (no HEAD). Used e.g. for initial checkout when
	/// there is no head yet.
	/// </summary>
	/// <exception cref="MissingObjectException">if an object was found missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if an object didn't have the expected type</exception>
	/// <exception cref="CorruptObjectException">if an object is corrupt</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void PrescanOneTree() {
		removed.Clear();
		updated.Clear();
		conflicts.Clear();
		builder = dc.Builder();
		walk = new NameConflictTreeWalk(repo);
		walk.SetHead(AddTree(walk, mergeCommitTree));
		int dciPos = walk.AddTree(new DirCacheBuildIterator(builder));
		walk.AddTree(workingTree);
		workingTree.SetDirCacheIterator(walk, dciPos);
		while (walk.Next()) {
			ProcessEntry(walk.GetTree<CanonicalTreeParser>(0, typeof(CanonicalTreeParser)), walk.GetTree<DirCacheBuildIterator>(1, typeof(DirCacheBuildIterator)), walk.GetTree<WorkingTreeIterator>(2, typeof(WorkingTreeIterator)));
			if (walk.IsSubtree) {
				walk.EnterSubtree();
			}
		}
		conflicts.RemoveAll(removed);
	}

	private int AddTree(TreeWalk tw, ObjectId id) {
		if (id == null) {
			return tw.AddTree(new EmptyTreeIterator());
		}
		return tw.AddTree(id);
	}

	/// <summary>
	/// Processing an entry in the context of <see cref="DirCacheCheckout.PrescanOneTree"/> when only
	/// one tree is given
	/// </summary>
	/// <param name="m">the tree to merge</param>
	/// <param name="i">the index</param>
	/// <param name="f">the working tree</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual void ProcessEntry(CanonicalTreeParser m, DirCacheBuildIterator i, WorkingTreeIterator f) {
		if (m != null) {
			CheckValidPath(m);
			// There is an entry in the merge commit. Means: we want to update
			// what's currently in the index and working-tree to that one
			if (i == null) {
				// The index entry is missing
				if (f != null && !FileMode.Tree.Equals(f.EntryFileMode) && !f.IsEntryIgnored()) {
					if (failOnConflict) {
						// don't overwrite an untracked and not ignored file
						conflicts.Add(walk.PathString);
					}
					else {
						// failOnConflict is false. Putting something to conflicts
						// would mean we delete it. Instead we want the mergeCommit
						// content to be checked out.
						Update(m);
					}
				}
				else {
					Update(m);
				}
			}
			else if (f == null || !m.IdEqual(i) || m.EntryRawMode != i.EntryRawMode) {
				// The working tree file is missing or the merge content differs
				// from index content
				Update(m);
			}
			else if (i.DirCacheEntry != null) {
				// The index contains a file (and not a folder)
				if (f.IsModified(i.DirCacheEntry, true, this.walk.ObjectReader) || i.DirCacheEntry.Stage != 0) {
					// The working tree file is dirty or the index contains a
					// conflict
					Update(m);
				}
				else {
					// update the timestamp of the index with the one from the
					// file if not set, as we are sure to be in sync here.
					DirCacheEntry entry = i.DirCacheEntry;
					Instant mtime = entry.LastModifiedInstant;
					if (mtime == null || mtime.Equals(Instant.EPOCH)) {
						entry.SetLastModified(f.EntryLastModifiedInstant);
					}
					Keep(i.EntryPathString, entry, f);
				}
			}
			else {
				// The index contains a folder
				Keep(i.EntryPathString, i.DirCacheEntry, f);
			}
		}
		else {
			// There is no entry in the merge commit. Means: we want to delete
			// what's currently in the index and working tree
			if (f != null) {
				// There is a file/folder for that path in the working tree
				if (walk.IsDirectoryFileConflict) {
					// We put it in conflicts. Even if failOnConflict is false
					// this would cause the path to be deleted. Thats exactly what
					// we want in this situation
					conflicts.Add(walk.PathString);
				}
				else {
					// No file/folder conflict exists. All entries are files or
					// all entries are folders
					if (i != null) {
						// ... and the working tree contained a file or folder
						// -> add it to the removed set and remove it from
						// conflicts set
						Remove(i.EntryPathString);
						conflicts.Remove(i.EntryPathString);
					}
					else {
						// untracked file, neither contained in tree to merge
						// nor in index
					}
				}
			}
			else {
				// There is no file/folder for that path in the working tree,
				// nor in the merge head.
				// The only entry we have is the index entry. Like the case
				// where there is a file with the same name, remove it,
			}
		}
	}

	/// <summary>
	/// Execute this checkout. A
	/// <see cref="WorkingTreeModifiedEvent"/> is fired if the
	/// working tree was modified; even if the checkout fails.
	/// </summary>
	/// <returns>
	/// <c>false</c> if this method could not delete all the files
	///         which should be deleted (e.g. because one of the files was
	///         locked). In this case <see cref="DirCacheCheckout.ToBeDeleted"/> lists the files
	///         which should be tried to be deleted outside of this method.
	///         Although <c>false</c> is returned the checkout was
	///         successful and the working tree was updated for all other files.
	///         <c>true</c> is returned when no such problem occurred
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool Checkout() {
		try {
			return DoCheckout();
		}
		catch (CanceledException ce) {
			// should actually be propagated, but this would change a LOT of
			// APIs
			throw new System.IO.IOException(Throwables.TextOf(ce), ce);
		}
		finally {
			try {
				dc.Unlock();
			}
			finally {
				if (performingCheckout) {
					Set<string> touched = new HashSet<string>(conflicts);
					touched.AddAll(Updated.KeySet());
					touched.AddAll(kept);
					WorkingTreeModifiedEvent @event = new WorkingTreeModifiedEvent(touched, Removed);
					if (!@event.IsEmpty()) {
						repo.FireEvent<IWorkingTreeModifiedListener>(@event);
					}
				}
			}
		}
	}

	private bool DoCheckout() {
		toBeDeleted.Clear();
		using (ObjectReader objectReader = repo.ObjectDatabase.NewReader())
		{
			checkout = new global::NGit.Dircache.Checkout(repo, null);
			if (headCommitTree != null) {
				PreScanTwoTrees();
			}
			else {
				PrescanOneTree();
			}
			if (!conflicts.IsEmpty()) {
				if (failOnConflict) {
					throw new CheckoutConflictException(conflicts.ToArray<string>(new string[0]));
				}
				CleanUpConflicts();
			}
			// update our index
			builder.Finish();
			// On case-insensitive file systems we may have a case variant kept
			// and another one removed. In that case, don't remove it.
			if (existing != null) {
				removed.RemoveAll(existing);
				existing.Clear();
			}
			// init progress reporting
			int numTotal = removed.Size() + updated.Size() + conflicts.Size();
			monitor.BeginTask(JGitText.Get().checkingOutFiles, numTotal);
			performingCheckout = true;
			File file = null;
			string last = null;
			// when deleting files process them in the opposite order as they have
			// been reported. This ensures the files are deleted before we delete
			// their parent folders
			Iterator<string> iter = removed.DescendingIterator();
			while (iter.HasNext()) {
				string r = iter.Next();
				file = new File(repo.WorkTree, r);
				if (!file.Delete() && repo.FS.Exists(file)) {
					// The list of stuff to delete comes from the index
					// which will only contain a directory if it is
					// a submodule, in which case we shall not attempt
					// to delete it. A submodule is not empty, so it
					// is safe to check this after a failed delete.
					if (!repo.FS.IsDirectory(file)) {
						iter.Remove();
						toBeDeleted.Add(r);
					}
				}
				else {
					if (last != null && !IsSamePrefix(r, last)) {
						RemoveEmptyParents(new File(repo.WorkTree, last));
					}
					last = r;
				}
				monitor.Update(1);
				if (monitor.IsCancelled) {
					throw new CanceledException(MessageFormat.Format(JGitText.Get().operationCanceled, JGitText.Get().checkingOutFiles));
				}
			}
			if (file != null) {
				RemoveEmptyParents(file);
			}
			Iterator<Map.Entry<string, DirCacheCheckout.CheckoutMetadata>> toUpdate = updated.EntrySet().Iterator();
			Map.Entry<string, DirCacheCheckout.CheckoutMetadata> e = null;
			try {
				while (toUpdate.HasNext()) {
					e = toUpdate.Next();
					string path = e.GetKey();
					DirCacheCheckout.CheckoutMetadata meta = e.GetValue();
					DirCacheEntry entry = dc.GetEntry(path);
					if (FileMode.Gitlink.Equals(entry.RawMode)) {
						checkout.CheckoutGitlink(entry, path);
					}
					else {
						checkout.DoCheckout(entry, meta, objectReader, path);
					}
					e = null;
					monitor.Update(1);
					if (monitor.IsCancelled) {
						throw new CanceledException(MessageFormat.Format(JGitText.Get().operationCanceled, JGitText.Get().checkingOutFiles));
					}
				}
			}
			catch (System.Exception ex) when (!Sharpen.Throwables.IsError(ex)) {
				// We didn't actually modify the current entry nor any that
				// might follow.
				if (e != null) {
					toUpdate.Remove();
				}
				while (toUpdate.HasNext()) {
					e = toUpdate.Next();
					toUpdate.Remove();
				}
				throw ex;
			}
			foreach (string conflict in conflicts) {
				// the conflicts are likely to have multiple entries in the
				// dircache, we only want to check out the one for the "theirs"
				// tree
				int entryIdx = dc.FindEntry(conflict);
				if (entryIdx >= 0) {
					while (entryIdx < dc.EntryCount) {
						DirCacheEntry entry = dc.GetEntry(entryIdx);
						if (!entry.PathString.Equals(conflict)) {
							break;
						}
						if (entry.Stage == DirCacheEntry.Stage3) {
							checkout.DoCheckout(entry, null, objectReader, conflict);
							break;
						}
						++entryIdx;
					}
				}
				monitor.Update(1);
				if (monitor.IsCancelled) {
					throw new CanceledException(MessageFormat.Format(JGitText.Get().operationCanceled, JGitText.Get().checkingOutFiles));
				}
			}
			monitor.EndTask();
			// commit the index builder - a new index is persisted
			if (!builder.Commit()) {
				throw new IndexWriteException();
			}
		}
		return toBeDeleted.IsEmpty();
	}

	private static bool IsSamePrefix(string a, string b) {
		int @as = a.LastIndexOfOrdinal('/');
		int bs = b.LastIndexOfOrdinal('/');
		return a.SubstringTo(0, @as + 1).Equals(b.SubstringTo(0, bs + 1));
	}

	private void RemoveEmptyParents(File f) {
		File parentFile = f.GetParentFile();
		while (parentFile != null && !parentFile.Equals(repo.WorkTree)) {
			if (!parentFile.Delete()) {
				break;
			}
			parentFile = parentFile.GetParentFile();
		}
	}

	/// <summary>Compares whether two pairs of ObjectId and FileMode are equal.</summary>
	/// <param name="id1">id of first object</param>
	/// <param name="mode1">mode of first object</param>
	/// <param name="id2">id of second object</param>
	/// <param name="mode2">mode of second object</param>
	/// <returns>
	/// <c>true</c> if FileModes and ObjectIds are equal.
	///         <c>false</c> otherwise
	/// </returns>
	private bool EqualIdAndMode(ObjectId id1, FileMode mode1, ObjectId id2, FileMode mode2) {
		if (!mode1.Equals(mode2)) {
			return false;
		}
		return id1 != null ? id1.Equals(id2) : id2 == null;
	}

	/// <summary>
	/// Here the main work is done. This method is called for each existing path
	/// in head, index and merge. This method decides what to do with the
	/// corresponding index entry: keep it, update it, remove it or mark a
	/// conflict.
	/// </summary>
	/// <param name="h">the entry for the head</param>
	/// <param name="m">the entry for the merge</param>
	/// <param name="i">the entry for the index</param>
	/// <param name="f">the file in the working tree</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual void ProcessEntry(CanonicalTreeParser h, CanonicalTreeParser m, DirCacheBuildIterator i, WorkingTreeIterator f) {
		DirCacheEntry dce = i != null ? i.DirCacheEntry : null;
		string name = walk.PathString;
		if (m != null) {
			CheckValidPath(m);
		}
		if (i == null && m == null && h == null) {
			// File/Directory conflict case #20
			if (walk.IsDirectoryFileConflict) {
				Conflict(name, null, null, null);
			}
			// file only exists in working tree -> ignore it
			return;
		}
		ObjectId iId = (i == null ? null : i.GetEntryObjectId());
		ObjectId mId = (m == null ? null : m.GetEntryObjectId());
		ObjectId hId = (h == null ? null : h.GetEntryObjectId());
		FileMode iMode = (i == null ? null : i.EntryFileMode);
		FileMode mMode = (m == null ? null : m.EntryFileMode);
		FileMode hMode = (h == null ? null : h.EntryFileMode);
		/*
		 * <pre>
		 *  File/Directory conflicts:
		 *  the following table from ReadTreeTest tells what to do in case of directory/file
		 *  conflicts. I give comments here
		 *
		 *      H        I       M     Clean     H==M     H==I    I==M         Result
		 *      ------------------------------------------------------------------
		 * 1    D        D       F       Y         N       Y       N           Update
		 * 2    D        D       F       N         N       Y       N           Conflict
		 * 3    D        F       D                 Y       N       N           Keep
		 * 4    D        F       D                 N       N       N           Conflict
		 * 5    D        F       F       Y         N       N       Y           Keep
		 * 5b   D        F       F       Y         N       N       N           Conflict
		 * 6    D        F       F       N         N       N       Y           Keep
		 * 6b   D        F       F       N         N       N       N           Conflict
		 * 7    F        D       F       Y         Y       N       N           Update
		 * 8    F        D       F       N         Y       N       N           Conflict
		 * 9    F        D       F                 N       N       N           Conflict
		 * 10   F        D       D                 N       N       Y           Keep
		 * 11   F        D       D                 N       N       N           Conflict
		 * 12   F        F       D       Y         N       Y       N           Update
		 * 13   F        F       D       N         N       Y       N           Conflict
		 * 14   F        F       D                 N       N       N           Conflict
		 * 15   0        F       D                 N       N       N           Conflict
		 * 16   0        D       F       Y         N       N       N           Update
		 * 17   0        D       F                 N       N       N           Conflict
		 * 18   F        0       D                                             Update
		 * 19   D        0       F                                             Update
		 * 20   0        0       F       N (worktree=dir)                      Conflict
		 * </pre>
		 */
		// The information whether head,index,merge iterators are currently
		// pointing to file/folder/non-existing is encoded into this variable.
		//
		// To decode write down ffMask in hexadecimal form. The last digit
		// represents the state for the merge iterator, the second last the
		// state for the index iterator and the third last represents the state
		// for the head iterator. The hexadecimal constant "F" stands for
		// "file", a "D" stands for "directory" (tree), and a "0" stands for
		// non-existing. Symbolic links and git links are treated as File here.
		//
		// Examples:
		// ffMask == 0xFFD -> Head=File, Index=File, Merge=Tree
		// ffMask == 0xDD0 -> Head=Tree, Index=Tree, Merge=Non-Existing
		int ffMask = 0;
		if (h != null) {
			ffMask = FileMode.Tree.Equals(hMode) ? 0xD00 : 0xF00;
		}
		if (i != null) {
			ffMask |= FileMode.Tree.Equals(iMode) ? 0x0D0 : 0x0F0;
		}
		if (m != null) {
			ffMask |= FileMode.Tree.Equals(mMode) ? 0x00D : 0x00F;
		}
		// Check whether we have a possible file/folder conflict. Therefore we
		// need a least one file and one folder.
		if (((ffMask & 0x222) != 0x000) && (((ffMask & 0x00F) == 0x00D) || ((ffMask & 0x0F0) == 0x0D0) || ((ffMask & 0xF00) == 0xD00))) {
			// There are 3*3*3=27 possible combinations of file/folder
			// conflicts. Some of them are not-relevant because
			// they represent no conflict, e.g. 0xFFF, 0xDDD, ... The following
			// switch processes all relevant cases.
			switch (ffMask) {
			case 0xDDF:
				// 1 2
				if (f != null && IsModifiedSubtree_IndexWorkingtree(name)) {
					Conflict(name, dce, h, m);
					// 1
				}
				else {
					Update(1, name, mId, mMode);
					// 2
				}
				break;
			case 0xDFD:
				// 3 4
				Keep(name, dce, f);
				break;
			case 0xF0D:
				// 18
				Remove(name);
				break;
			case 0xDFF:
				// 5 5b 6 6b
				if (EqualIdAndMode(iId, iMode, mId, mMode)) {
					Keep(name, dce, f);
				}
				else {
					Conflict(name, dce, h, m);
				}
				// 5b 6b
				break;
			case 0xFDD:
				// 10 11
				// TODO: make use of tree extension as soon as available in jgit
				// we would like to do something like
				// if (!equalIdAndMode(iId, iMode, mId, mMode)
				//   conflict(name, i.getDirCacheEntry(), h, m);
				// But since we don't know the id of a tree in the index we do
				// nothing here and wait that conflicts between index and merge
				// are found later
				break;
			case 0xD0F:
				// 19
				Update(1, name, mId, mMode);
				break;
			case 0xDF0:
			// conflict without a rule
			case 0x0FD:
				// 15
				Conflict(name, dce, h, m);
				break;
			case 0xFDF:
				// 7 8 9
				if (EqualIdAndMode(hId, hMode, mId, mMode)) {
					if (IsModifiedSubtree_IndexWorkingtree(name)) {
						Conflict(name, dce, h, m);
					}
					else {
						Update(1, name, mId, mMode);
					}
					// 7
				}
				else {
					Conflict(name, dce, h, m);
				}
				// 9
				break;
			case 0xFD0:
				// keep without a rule
				Keep(name, dce, f);
				break;
			case 0xFFD:
				// 12 13 14
				if (EqualIdAndMode(hId, hMode, iId, iMode)) {
					if (f != null && f.IsModified(dce, true, this.walk.ObjectReader)) {
						Conflict(name, dce, h, m);
					}
					else {
						Remove(name);
					}
				}
				else {
					Conflict(name, dce, h, m);
				}
				// 14
				break;
			case 0x0DF:
				// 16 17
				if (!IsModifiedSubtree_IndexWorkingtree(name)) {
					Update(1, name, mId, mMode);
				}
				else {
					Conflict(name, dce, h, m);
				}
				break;
			default:
				Keep(name, dce, f);
				break;
			}
			return;
		}
		if ((ffMask & 0x222) == 0) {
			// HEAD, MERGE and index don't contain a file (e.g. all contain a
			// folder)
			if (f == null || FileMode.Tree.Equals(f.EntryFileMode)) {
				// the workingtree entry doesn't exist or also contains a folder
				// -> no problem
				return;
			}
			// the workingtree entry exists and is not a folder
			if (!IdEqual(h, m)) {
				// Because HEAD and MERGE differ we will try to update the
				// workingtree with a folder -> return a conflict
				Conflict(name, null, null, null);
			}
			return;
		}
		if ((ffMask == 0x00F) && f != null && FileMode.Tree.Equals(f.EntryFileMode)) {
			// File/Directory conflict case #20
			Conflict(name, null, h, m);
			return;
		}
		if (i == null) {
			// Nothing in Index
			// At least one of Head, Index, Merge is not empty
			// make sure not to overwrite untracked files
			if (f != null && !f.IsEntryIgnored()) {
				// A submodule is not a file. We should ignore it
				if (!FileMode.Gitlink.Equals(mMode)) {
					// a dirty worktree: the index is empty but we have a
					// workingtree-file
					if (mId == null || !EqualIdAndMode(mId, mMode, f.GetEntryObjectId(), f.EntryFileMode)) {
						Conflict(name, null, h, m);
						return;
					}
				}
			}
			/*
			 * <pre>
			 * 	          I (index)     H        M     H==M  Result
			 * 	        -------------------------------------------
			 * 	        0 nothing    nothing  nothing        (does not happen)
			 * 	        1 nothing    nothing  exists         use M
			 * 	        2 nothing    exists   nothing        remove path from index
			 * 	        3 nothing    exists   exists   yes   keep index if not in initial checkout
			 *                                               , otherwise use M
			 * 	          nothing    exists   exists   no    fail
			 * </pre>
			 */
			if (h == null) {
				Update(1, name, mId, mMode);
			}
			else if (m == null) {
				Remove(name);
			}
			else {
				// 3
				// Something in Merge
				// Something in Head
				// Nothing in Index
				// -> Head and Merge contain something (maybe not the same) and
				// in the index there is nothing (e.g. 'git rm ...' was
				// called before). Ignore the cached deletion and use what we
				// find in Merge. Potentially updates the file.
				if (EqualIdAndMode(hId, hMode, mId, mMode)) {
					if (initialCheckout || force) {
						Update(1, name, mId, mMode);
					}
					else {
						Keep(name, dce, f);
					}
				}
				else {
					Conflict(name, dce, h, m);
				}
			}
		}
		else {
			// Something in Index
			if (h == null) {
				// Nothing in Head
				// Something in Index
				/*
				 * <pre>
				 * 	          clean I==H  I==M       H        M        Result
				 * 	         -----------------------------------------------------
				 * 	        4 yes   N/A   N/A     nothing  nothing  keep index
				 * 	        5 no    N/A   N/A     nothing  nothing  keep index
				 *
				 * 	        6 yes   N/A   yes     nothing  exists   keep index
				 * 	        7 no    N/A   yes     nothing  exists   keep index
				 * 	        8 yes   N/A   no      nothing  exists   fail
				 * 	        9 no    N/A   no      nothing  exists   fail
				 * </pre>
				 */
				if (m == null || !IsModified_IndexTree(name, iId, iMode, mId, mMode, mergeCommitTree)) {
					// Merge contains nothing or the same as Index
					// Nothing in Head
					// Something in Index
					if (m == null && walk.IsDirectoryFileConflict) {
						// Nothing in Merge and current path is part of
						// File/Folder conflict
						// Nothing in Head
						// Something in Index
						if (dce != null && (f == null || f.IsModified(dce, true, this.walk.ObjectReader))) {
							Conflict(name, dce, h, m);
						}
						else {
							Remove(name);
						}
					}
					else {
						Keep(name, dce, f);
					}
				}
				else {
					Conflict(name, dce, h, m);
				}
			}
			else if (m == null) {
				// Nothing in Merge
				// Something in Head
				// Something in Index
				/*
				 * <pre>
				 * 	           clean I==H  I==M       H        M        Result
				 * 	         -----------------------------------------------------
				 * 	        10 yes   yes   N/A     exists   nothing  remove path from index
				 * 	        11 no    yes   N/A     exists   nothing  keep file
				 * 	        12 yes   no    N/A     exists   nothing  fail
				 * 	        13 no    no    N/A     exists   nothing  fail
				 * </pre>
				 */
				if (iMode == FileMode.Gitlink) {
					// A submodule in Index
					// Nothing in Merge
					// Something in Head
					// Submodules that disappear from the checkout must
					// be removed from the index, but not deleted from disk.
					Remove(name);
				}
				else {
					// Something different from a submodule in Index
					// Nothing in Merge
					// Something in Head
					if (!IsModified_IndexTree(name, iId, iMode, hId, hMode, headCommitTree)) {
						// Index contains the same as Head
						// Something different from a submodule in Index
						// Nothing in Merge
						// Something in Head
						if (f != null && f.IsModified(dce, true, this.walk.ObjectReader)) {
							// file is dirty
							// Index contains the same as Head
							// Something different from a submodule in Index
							// Nothing in Merge
							// Something in Head
							if (!FileMode.Tree.Equals(f.EntryFileMode) && FileMode.Tree.Equals(iMode)) {
								// The workingtree contains a file and the index semantically contains a folder.
								// Git considers the workingtree file as untracked. Just keep the untracked file.
								return;
							}
							// -> file is dirty and tracked but is should be
							// removed. That's a conflict
							Conflict(name, dce, h, m);
						}
						else {
							// file doesn't exist or is clean
							// Index contains the same as Head
							// Something different from a submodule in Index
							// Nothing in Merge
							// Something in Head
							// -> Remove from index and delete the file
							Remove(name);
						}
					}
					else {
						// Index contains something different from Head
						// Something different from a submodule in Index
						// Nothing in Merge
						// Something in Head
						// -> Something new is in index (and maybe even on the
						// filesystem). But Merge wants the path to be removed.
						// Report a conflict
						Conflict(name, dce, h, m);
					}
				}
			}
			else {
				// Something in Merge
				// Something in Head
				// Something in Index
				if (!EqualIdAndMode(hId, hMode, mId, mMode) && IsModified_IndexTree(name, iId, iMode, hId, hMode, headCommitTree) && IsModified_IndexTree(name, iId, iMode, mId, mMode, mergeCommitTree)) {
					Conflict(name, dce, h, m);
				}
				else if (!IsModified_IndexTree(name, iId, iMode, hId, hMode, headCommitTree) && IsModified_IndexTree(name, iId, iMode, mId, mMode, mergeCommitTree)) {
					// Head contains the same as Index. Merge differs
					// Something in Merge
					// For submodules just update the index with the new SHA-1
					if (dce != null && FileMode.Gitlink.Equals(dce.FileMode)) {
						// Index and Head contain the same submodule. Merge
						// differs
						// Something in Merge
						// -> Nothing new in index. Move to merge.
						// Potentially updates the file
						// TODO check that we don't overwrite some unsaved
						// file content
						Update(1, name, mId, mMode);
					}
					else if (dce != null && (f != null && f.IsModified(dce, true, this.walk.ObjectReader))) {
						// File exists and is dirty
						// Head and Index don't contain a submodule
						// Head contains the same as Index. Merge differs
						// Something in Merge
						// -> Merge wants the index and file to be updated
						// but the file is dirty. Report a conflict
						Conflict(name, dce, h, m);
					}
					else {
						// File doesn't exist or is clean
						// Head and Index don't contain a submodule
						// Head contains the same as Index. Merge differs
						// Something in Merge
						// -> Standard case when switching between branches:
						// Nothing new in index but something different in
						// Merge. Update index and file
						Update(1, name, mId, mMode);
					}
				}
				else {
					// Head differs from index or merge is same as index
					// At least two of the contents of Head, Index, Merge
					// are the same
					// Something in Merge
					// Something in Head
					// Something in Index
					// Can be formulated as: Either all three states are
					// equal or Merge is equal to Head or Index and differs
					// to the other one.
					// -> In all three cases we don't touch index and file.
					Keep(name, dce, f);
				}
			}
		}
	}

	private static bool IdEqual(AbstractTreeIterator a, AbstractTreeIterator b) {
		if (a == b) {
			return true;
		}
		if (a == null || b == null) {
			return false;
		}
		return a.GetEntryObjectId().Equals(b.GetEntryObjectId());
	}

	/// <summary>A conflict is detected - add the three different stages to the index</summary>
	/// <param name="path">the path of the conflicting entry</param>
	/// <param name="e">the previous index entry</param>
	/// <param name="h">the first tree you want to merge (the HEAD)</param>
	/// <param name="m">the second tree you want to merge</param>
	private void Conflict(string path, DirCacheEntry e, AbstractTreeIterator h, AbstractTreeIterator m) {
		conflicts.Add(path);
		DirCacheEntry entry;
		if (e != null) {
			entry = new DirCacheEntry(e.PathString, DirCacheEntry.Stage1);
			entry.CopyMetaData(e, true);
			builder.Add(entry);
		}
		if (h != null && !FileMode.Tree.Equals(h.EntryFileMode)) {
			entry = new DirCacheEntry(h.EntryPathString, DirCacheEntry.Stage2);
			entry.FileMode = h.EntryFileMode;
			entry.SetObjectId(h.GetEntryObjectId());
			builder.Add(entry);
		}
		if (m != null && !FileMode.Tree.Equals(m.EntryFileMode)) {
			entry = new DirCacheEntry(m.EntryPathString, DirCacheEntry.Stage3);
			entry.FileMode = m.EntryFileMode;
			entry.SetObjectId(m.GetEntryObjectId());
			builder.Add(entry);
		}
	}

	private void Keep(string path, DirCacheEntry e, WorkingTreeIterator f) {
		if (e == null) {
			return;
		}
		if (!FileMode.Tree.Equals(e.FileMode)) {
			builder.Add(e);
		}
		if (existing != null) {
			existing.Add(path);
		}
		if (force) {
			if (f == null || f.IsModified(e, true, walk.ObjectReader)) {
				kept.Add(path);
				checkout.DoCheckout(e, new DirCacheCheckout.CheckoutMetadata(walk.GetEolStreamType(TreeWalk.OperationType.CheckoutOp), walk.GetFilterCommand(Constants.AttrFilterTypeSmudge)), walk.ObjectReader, path);
			}
		}
	}

	private void Remove(string path) {
		removed.Add(path);
	}

	private void Update(CanonicalTreeParser tree) {
		Update(0, tree.EntryPathString, tree.GetEntryObjectId(), tree.EntryFileMode);
	}

	private void Update(int index, string path, ObjectId mId, FileMode mode) {
		if (!FileMode.Tree.Equals(mode)) {
			updated.Put(path, new DirCacheCheckout.CheckoutMetadata(walk.GetCheckoutEolStreamType(index), walk.GetSmudgeCommand(index)));
			DirCacheEntry entry = new DirCacheEntry(path, DirCacheEntry.Stage0);
			entry.SetObjectId(mId);
			entry.FileMode = mode;
			builder.Add(entry);
		}
	}

	/// <summary>
	/// If <c>true</c>, will scan first to see if it's possible to check
	/// out, otherwise throw
	/// <see cref="CheckoutConflictException"/>. If
	/// <c>false</c>, it will silently deal with the problem.
	/// </summary>
	/// <param name="failOnConflict">a boolean.</param>
	public virtual void SetFailOnConflict(bool failOnConflict) {
		this.failOnConflict = failOnConflict;
	}

	/// <summary>
	/// If <c>true</c>, dirty worktree files may be overridden. If
	/// <c>false</c> dirty worktree files will not be overridden in order
	/// not to delete unsaved content. This corresponds to native git's 'git
	/// checkout -f' option. By default this option is set to false.
	/// </summary>
	/// <param name="force">a boolean.</param>
	public virtual void SetForce(bool force) {
		this.force = force;
	}

	/// <summary>
	/// This method implements how to handle conflicts when
	/// <c>failOnConflict</c> is false
	/// </summary>
	/// <exception cref="CheckoutConflictException">if a conflict occurred during merge checkout</exception>
	private void CleanUpConflicts() {
		// TODO: couldn't we delete unsaved worktree content here?
		foreach (string c in conflicts) {
			File conflict = new File(repo.WorkTree, c);
			if (!conflict.Delete()) {
				throw new CheckoutConflictException(MessageFormat.Format(JGitText.Get().cannotDeleteFile, c));
			}
			RemoveEmptyParents(conflict);
		}
	}

	/// <summary>
	/// Checks whether the subtree starting at a given path differs between Index
	/// and workingtree.
	/// </summary>
	/// <param name="path">given subtree path</param>
	/// <returns>true if the subtrees differ</returns>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private bool IsModifiedSubtree_IndexWorkingtree(string path) {
		using (NameConflictTreeWalk tw = new NameConflictTreeWalk(repo))
		{
			int dciPos = tw.AddTree(new DirCacheIterator(dc));
			FileTreeIterator fti = new FileTreeIterator(repo);
			tw.AddTree(fti);
			fti.SetDirCacheIterator(tw, dciPos);
			tw.IsRecursive = true;
			tw.Filter = PathFilter.Create(path);
			DirCacheIterator dcIt;
			WorkingTreeIterator wtIt;
			while (tw.Next()) {
				dcIt = tw.GetTree<DirCacheIterator>(0, typeof(DirCacheIterator));
				wtIt = tw.GetTree<WorkingTreeIterator>(1, typeof(WorkingTreeIterator));
				if (dcIt == null || wtIt == null) {
					return true;
				}
				if (wtIt.IsModified(dcIt.DirCacheEntry, true, this.walk.ObjectReader)) {
					return true;
				}
			}
			return false;
		}
	}

	private bool IsModified_IndexTree(string path, ObjectId iId, FileMode iMode, ObjectId tId, FileMode tMode, ObjectId rootTree) {
		if (iMode != tMode) {
			return true;
		}
		if (FileMode.Tree.Equals(iMode) && (iId == null || ObjectId.ZeroId().Equals(iId))) {
			return IsModifiedSubtree_IndexTree(path, rootTree);
		}
		return !EqualIdAndMode(iId, iMode, tId, tMode);
	}

	/// <summary>
	/// Checks whether the subtree starting at a given path differs between Index
	/// and some tree.
	/// </summary>
	/// <param name="path">given path</param>
	/// <param name="tree">the tree to compare</param>
	/// <returns>true if the subtrees differ</returns>
	/// <exception cref="CorruptObjectException">if a corrupt object was found</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private bool IsModifiedSubtree_IndexTree(string path, ObjectId tree) {
		using (NameConflictTreeWalk tw = new NameConflictTreeWalk(repo))
		{
			tw.AddTree(new DirCacheIterator(dc));
			tw.AddTree(tree);
			tw.IsRecursive = true;
			tw.Filter = PathFilter.Create(path);
			while (tw.Next()) {
				AbstractTreeIterator dcIt = tw.GetTree<DirCacheIterator>(0, typeof(DirCacheIterator));
				AbstractTreeIterator treeIt = tw.GetTree<AbstractTreeIterator>(1, typeof(AbstractTreeIterator));
				if (dcIt == null || treeIt == null) {
					return true;
				}
				if (dcIt.EntryRawMode != treeIt.EntryRawMode) {
					return true;
				}
				if (!dcIt.GetEntryObjectId().Equals(treeIt.GetEntryObjectId())) {
					return true;
				}
			}
			return false;
		}
	}

	/// <summary>
	/// Return filtered content for a specific object (blob). EOL handling and
	/// smudge-filter handling are applied in the same way as it would be done
	/// during a checkout.
	/// </summary>
	/// <param name="repo">the repository</param>
	/// <param name="path">the path used to determine the correct filters for the object</param>
	/// <param name="checkoutMetadata">
	/// containing
	///            <list type="bullet">
	///            <item><description>smudgeFilterCommand to be run for smudging the object</description></item>
	///            <item><description>eolStreamType used for stream conversion (can be
	///            null)</description></item>
	///            </list>
	/// </param>
	/// <param name="ol">the object loader to read raw content of the object</param>
	/// <param name="opt">
	/// the working tree options where only 'core.autocrlf' is used
	///            for EOL handling if 'checkoutMetadata.eolStreamType' is not
	///            valid
	/// </param>
	/// <param name="os">
	/// the output stream the filtered content is written to. The
	///            caller is responsible to close the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static void GetContent(Repository repo, string path, DirCacheCheckout.CheckoutMetadata checkoutMetadata, ObjectLoader ol, WorkingTreeOptions opt, OutputStream os) {
		GetContent(repo, path, checkoutMetadata, new DirCacheCheckout.StreamSupplierLambda(() => ol.OpenStream()), opt, os);
	}

	/// <summary>Something that can supply an <c>InputStream</c>.</summary>
	[Sharpen.JavaName("StreamSupplier")]
	public interface IStreamSupplier {
		/// <summary>Loads the input stream.</summary>
		/// <returns>the loaded stream</returns>
		/// <exception cref="System.IO.IOException">if any reading error occurs</exception>
		InputStream Load();
	}

	public sealed class StreamSupplierLambda(System.Func<InputStream> body) : IStreamSupplier {
		public InputStream Load() {
			return body();
		}
	}

	/// <summary>
	/// Return filtered content for blob contents. EOL handling and smudge-filter
	/// handling are applied in the same way as it would be done during a
	/// checkout.
	/// </summary>
	/// <param name="repo">the repository</param>
	/// <param name="path">the path used to determine the correct filters for the object</param>
	/// <param name="checkoutMetadata">
	/// containing
	///            <list type="bullet">
	///            <item><description>smudgeFilterCommand to be run for smudging the object</description></item>
	///            <item><description>eolStreamType used for stream conversion (can be
	///            null)</description></item>
	///            </list>
	/// </param>
	/// <param name="inputStream">
	/// A supplier for the raw content of the object. Each call should
	///            yield a fresh stream of the same object.
	/// </param>
	/// <param name="opt">
	/// the working tree options where only 'core.autocrlf' is used
	///            for EOL handling if 'checkoutMetadata.eolStreamType' is not
	///            valid
	/// </param>
	/// <param name="os">
	/// the output stream the filtered content is written to. The
	///            caller is responsible to close the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static void GetContent(Repository repo, string path, DirCacheCheckout.CheckoutMetadata checkoutMetadata, DirCacheCheckout.IStreamSupplier inputStream, WorkingTreeOptions opt, OutputStream os) {
		CoreConfig.EolStreamType nonNullEolStreamType;
		if (checkoutMetadata.eolStreamType != null) {
			nonNullEolStreamType = checkoutMetadata.eolStreamType;
		}
		else if (opt.AutoCRLF == CoreConfig.AutoCRLF.True) {
			nonNullEolStreamType = CoreConfig.EolStreamType.AutoCrlf;
		}
		else {
			nonNullEolStreamType = CoreConfig.EolStreamType.Direct;
		}
		using (OutputStream channel = EolStreamTypeUtil.WrapOutputStream(os, nonNullEolStreamType))
		{
			if (checkoutMetadata.smudgeFilterCommand != null) {
				if (FilterCommandRegistry.IsRegistered(checkoutMetadata.smudgeFilterCommand)) {
					RunBuiltinFilterCommand(repo, checkoutMetadata, inputStream, channel);
				}
				else {
					RunExternalFilterCommand(repo, path, checkoutMetadata, inputStream, channel);
				}
			}
			else {
				using (InputStream @in = inputStream.Load())
				{
					@in.TransferTo(channel);
				}
			}
		}
	}

	// Run an external filter command
	private static void RunExternalFilterCommand(Repository repo, string path, DirCacheCheckout.CheckoutMetadata checkoutMetadata, DirCacheCheckout.IStreamSupplier inputStream, OutputStream channel) {
		FS fs = repo.FS;
		ProcessBuilder filterProcessBuilder = fs.RunInShell(checkoutMetadata.smudgeFilterCommand, new string[0]);
		filterProcessBuilder.Directory(repo.WorkTree);
		filterProcessBuilder.Environment().Put(Constants.GitDirKey, repo.Directory.GetAbsolutePath());
		filterProcessBuilder.Environment().Put(Constants.GitCommonDirKey, repo.CommonDirectory.GetAbsolutePath());
		FS.ExecutionResult result;
		int rc;
		try {
			// TODO: wire correctly with AUTOCRLF
			using (InputStream @in = inputStream.Load())
			{
				result = fs.Execute(filterProcessBuilder, @in);
			}
			rc = result.Rc;
			if (rc == 0) {
				result.Stdout.WriteTo(channel, NullProgressMonitor.Instance);
			}
		}
		catch (System.IO.IOException e) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, checkoutMetadata.smudgeFilterCommand, path)), new FilterFailedException(e, checkoutMetadata.smudgeFilterCommand, path));
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, checkoutMetadata.smudgeFilterCommand, path)), new FilterFailedException(e, checkoutMetadata.smudgeFilterCommand, path));
		}
		if (rc != 0) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(rc, checkoutMetadata.smudgeFilterCommand, path, result.Stdout.ToByteArray(MaxExceptionTextSize), result.Stderr.ToString(MaxExceptionTextSize))), new FilterFailedException(rc, checkoutMetadata.smudgeFilterCommand, path, result.Stdout.ToByteArray(MaxExceptionTextSize), result.Stderr.ToString(MaxExceptionTextSize)));
		}
	}

	// Run a builtin filter command
	private static void RunBuiltinFilterCommand(Repository repo, DirCacheCheckout.CheckoutMetadata checkoutMetadata, DirCacheCheckout.IStreamSupplier inputStream, OutputStream channel) {
		bool isMandatory = repo.GetConfig().GetBoolean(ConfigConstants.ConfigFilterSection, ConfigConstants.ConfigSectionLfs, ConfigConstants.ConfigKeyRequired, false);
		FilterCommand command = null;
		using (InputStream @in = inputStream.Load())
		{
			try {
				command = FilterCommandRegistry.CreateFilterCommand(checkoutMetadata.smudgeFilterCommand, repo, @in, channel);
			}
			catch (System.IO.IOException e) {
				Log.Error(JGitText.Get().failedToDetermineFilterDefinition, e);
				if (!isMandatory) {
					// In case an IOException occurred during creating of the
					// command then proceed as if there would not have been a
					// builtin filter (only if the filter is not mandatory).
					using (InputStream again = inputStream.Load())
					{
						again.TransferTo(channel);
					}
				}
				else {
					throw e;
				}
			}
			if (command != null) {
				while (command.Run() != -1) {
					// loop as long as command.run() tells there is work to do
				}
			}
		}
	}

	private static void CheckValidPath(CanonicalTreeParser t) {
		ObjectChecker chk = (new ObjectChecker()).SetSafeForWindows(SystemReader.GetInstance().IsWindows).SetSafeForMacOS(SystemReader.GetInstance().IsMacOS);
		for (CanonicalTreeParser i = t; i != null; i = i.Parent) {
			CheckValidPathSegment(chk, i);
		}
	}

	private static void CheckValidPathSegment(ObjectChecker chk, CanonicalTreeParser t) {
		try {
			int ptr = t.NameOffset;
			int end = ptr + t.NameLength;
			chk.CheckPathSegment(t.EntryPathBuffer, ptr, end);
		}
		catch (CorruptObjectException err) {
			string path = t.EntryPathString;
			InvalidPathException i = new InvalidPathException(path);
			i.InitCause(err);
			throw i;
		}
	}
}
