/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>,
 * Copyright (C) 2010-2012, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2012, Research In Motion Limited
 * Copyright (C) 2017, Obeo (mathieu.cartaud@obeo.fr)
 * Copyright (C) 2018, 2023 Thomas Wolf <twolf@apache.org>
 * Copyright (C) 2023, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using Attribute = NGit.Attributes.Attribute;
using Attributes = NGit.Attributes.Attributes;
using AttributesNodeProvider = NGit.Attributes.AttributesNodeProvider;
using BinaryBlobException = NGit.Errors.BinaryBlobException;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using CheckoutLimiter = NGit.Internal.Util.CheckoutLimiter;
using CheckoutLimits = NGit.Dircache.CheckoutLimits;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using DiffAlgorithm = NGit.Diff.DiffAlgorithm;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FileMode = NGit.FileMode;
using IndexWriteException = NGit.Errors.IndexWriteException;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using MergeCommand = NGit.Api.MergeCommand;
using NameConflictTreeWalk = NGit.Treewalk.NameConflictTreeWalk;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using RawText = NGit.Diff.RawText;
using RawTextComparator = NGit.Diff.RawTextComparator;
using Repository = NGit.Repository;
using RevTree = NGit.Revwalk.RevTree;
using Sequence = NGit.Diff.Sequence;
using SubmoduleConflict = NGit.Submodule.SubmoduleConflict;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/*
 * A three-way merger performing a content-merge if necessary
 */
public class ResolveMerger : ThreeWayMerger {
	/*
	 * Handles work tree updates on both the checkout and the index.
	 * <p>
	 * You should use a single instance for all of your file changes. In case of
	 * an error, make sure your instance is released, and initiate a new one if
	 * necessary.
	 *
	 * @since 6.3.1
	 */
	protected internal class WorkTreeUpdater : Closeable {
		/*
		 * The result of writing the index changes.
		 */
		public class Result {
			internal readonly List<string> modifiedFiles = new ArrayList<string>();

			internal readonly List<string> failedToDelete = new ArrayList<string>();

			internal ObjectId treeId = null;

			/*
			 * Get modified tree id if any
			 *
			 * @return Modified tree ID if any, or null otherwise.
			 */
			public virtual ObjectId GetTreeId() {
				return treeId;
			}

			/*
			 * Get path of files that couldn't be deleted
			 *
			 * @return Files that couldn't be deleted.
			 */
			public virtual List<string> GetFailedToDelete() {
				return failedToDelete;
			}

			/*
			 * Get path of modified files
			 *
			 * @return Files modified during this operation.
			 */
			public virtual List<string> GetModifiedFiles() {
				return modifiedFiles;
			}
		}

		internal ResolveMerger.WorkTreeUpdater.Result result = new ResolveMerger.WorkTreeUpdater.Result();

		/*
		 * The repository this handler operates on.
		 */
		internal readonly Repository repo;

		/*
		 * Set to true if this operation should work in-memory. The repo's
		 * dircache and workingtree are not touched by this method. Eventually
		 * needed files are created as temporary files and a new empty,
		 * in-memory dircache will be used instead the repo's one. Often used
		 * for bare repos where the repo doesn't even have a workingtree and
		 * dircache.
		 */
		internal readonly bool inCore;

		internal readonly ObjectInserter inserter;

		internal readonly ObjectReader reader;

		internal DirCache dirCache;

		internal bool implicitDirCache = false;

		/*
		 * Builder to update the dir cache during this operation.
		 */
		internal DirCacheBuilder builder;

		/*
		 * The {@link WorkingTreeOptions} are needed to determine line endings
		 * for affected files.
		 */
		internal WorkingTreeOptions workingTreeOptions;

		/*
		 * The size limit (bytes) which controls a file to be stored in
		 * {@code Heap} or {@code LocalFile} during the operation.
		 */
		internal int inCoreFileSizeLimit;

		/*
		 * If the operation has nothing to do for a file but check it out at the
		 * end of the operation, it can be added here.
		 */
		internal readonly Map<string, DirCacheEntry> toBeCheckedOut = new HashMap<string, DirCacheEntry>();

		/*
		 * Files in this list will be deleted from the local copy at the end of
		 * the operation.
		 */
		internal readonly TreeMap<string, File> toBeDeleted = new TreeMap<string, File>();

		/*
		 * Keeps {@link CheckoutMetadata} for {@link #checkout()}.
		 */
		internal Map<string, DirCacheCheckout.CheckoutMetadata> checkoutMetadataByPath;

		/*
		 * Keeps {@link CheckoutMetadata} for {@link #revertModifiedFiles()}.
		 */
		internal Map<string, DirCacheCheckout.CheckoutMetadata> cleanupMetadataByPath;

		/*
		 * Whether the changes were successfully written.
		 */
		internal bool indexChangesWritten;

		/*
		 * {@link Checkout} to use for actually checking out files if
		 * {@link #inCore} is {@code false}.
		 */
		internal global::NGit.Dircache.Checkout checkout;

		/*
		 * @param repo
		 *            the {@link Repository}.
		 * @param dirCache
		 *            if set, use the provided dir cache. Otherwise, use the
		 *            default repository one
		 */
		internal WorkTreeUpdater(Repository repo, DirCache dirCache) {
			this.repo = repo;
			this.dirCache = dirCache;
			this.inCore = false;
			this.inserter = repo.NewObjectInserter();
			this.reader = inserter.NewReader();
			Config config = repo.GetConfig();
			this.workingTreeOptions = config.Get<WorkingTreeOptions>(WorkingTreeOptions.KEY);
			this.inCoreFileSizeLimit = GetInCoreFileSizeLimit(config);
			this.checkoutMetadataByPath = new HashMap<string, DirCacheCheckout.CheckoutMetadata>();
			this.cleanupMetadataByPath = new HashMap<string, DirCacheCheckout.CheckoutMetadata>();
			this.checkout = new global::NGit.Dircache.Checkout(NonNullRepo(), workingTreeOptions);
		}

		/*
		 * @param repo
		 *            the {@link Repository}.
		 * @param dirCache
		 *            if set, use the provided dir cache. Otherwise, creates a
		 *            new one
		 * @param oi
		 *            to use for writing the modified objects with.
		 */
		internal WorkTreeUpdater(Repository repo, DirCache dirCache, ObjectInserter oi) {
			this.repo = repo;
			this.dirCache = dirCache;
			this.inserter = oi;
			this.inCore = true;
			this.reader = oi.NewReader();
			if (repo != null) {
				this.inCoreFileSizeLimit = GetInCoreFileSizeLimit(repo.GetConfig());
			}
		}

		/*
		 * Creates a new {@link WorkTreeUpdater} for the given repository.
		 *
		 * @param repo
		 *            the {@link Repository}.
		 * @param dirCache
		 *            if set, use the provided dir cache. Otherwise, use the
		 *            default repository one
		 * @return the {@link WorkTreeUpdater}.
		 */
		public static ResolveMerger.WorkTreeUpdater CreateWorkTreeUpdater(Repository repo, DirCache dirCache) {
			return new ResolveMerger.WorkTreeUpdater(repo, dirCache);
		}

		/*
		 * Creates a new {@link WorkTreeUpdater} that works in memory only.
		 *
		 * @param repo
		 *            the {@link Repository}.
		 * @param dirCache
		 *            if set, use the provided dir cache. Otherwise, creates a
		 *            new one
		 * @param oi
		 *            to use for writing the modified objects with.
		 * @return the {@link WorkTreeUpdater}
		 */
		public static ResolveMerger.WorkTreeUpdater CreateInCoreWorkTreeUpdater(Repository repo, DirCache dirCache, ObjectInserter oi) {
			return new ResolveMerger.WorkTreeUpdater(repo, dirCache, oi);
		}

		internal static int GetInCoreFileSizeLimit(Config config) {
			return config.GetInt(ConfigConstants.CONFIG_MERGE_SECTION, ConfigConstants.CONFIG_KEY_IN_CORE_LIMIT, 10 << 20);
		}

		/*
		 * Gets the size limit for in-core files in this config.
		 *
		 * @return the size
		 */
		public virtual int GetInCoreFileSizeLimit() {
			return inCoreFileSizeLimit;
		}

		/*
		 * Gets dir cache for the repo. Locked if not inCore.
		 *
		 * @return the result dir cache
		 * @throws IOException
		 *             is case the dir cache cannot be read
		 */
		public virtual DirCache GetLockedDirCache() {
			if (dirCache == null) {
				implicitDirCache = true;
				if (inCore) {
					dirCache = DirCache.NewInCore();
				}
				else {
					dirCache = NonNullRepo().LockDirCache();
				}
			}
			if (builder == null) {
				builder = dirCache.Builder();
			}
			return dirCache;
		}

		/*
		 * Creates a {@link DirCacheBuildIterator} for the builder of this
		 * {@link WorkTreeUpdater}.
		 *
		 * @return the {@link DirCacheBuildIterator}
		 */
		public virtual DirCacheBuildIterator CreateDirCacheBuildIterator() {
			return new DirCacheBuildIterator(builder);
		}

		/*
		 * Writes the changes to the working tree (but not to the index).
		 *
		 * @param shouldCheckoutTheirs
		 *            before committing the changes
		 * @throws IOException
		 *             if any of the writes fail
		 */
		public virtual void WriteWorkTreeChanges(bool shouldCheckoutTheirs) {
			HandleDeletedFiles();
			if (inCore) {
				builder.Finish();
				return;
			}
			if (shouldCheckoutTheirs) {
				// No problem found. The only thing left to be done is to
				// check out all files from "theirs" which have been selected to
				// go into the new index.
				Checkout();
			}
			// All content operations are successfully done. If we can now write
			// the new index we are on quite safe ground. Even if the checkout
			// of files coming from "theirs" fails the user can work around such
			// failures by checking out the index again.
			if (!builder.Commit()) {
				RevertModifiedFiles();
				throw new IndexWriteException();
			}
		}

		/*
		 * Writes the changes to the index.
		 *
		 * @return the {@link Result} of the operation.
		 * @throws IOException
		 *             if any of the writes fail
		 */
		public virtual ResolveMerger.WorkTreeUpdater.Result WriteIndexChanges() {
			result.treeId = GetLockedDirCache().WriteTree(inserter);
			indexChangesWritten = true;
			return result;
		}

		/*
		 * Adds a {@link DirCacheEntry} for direct checkout and remembers its
		 * {@link CheckoutMetadata}.
		 *
		 * @param path
		 *            of the entry
		 * @param entry
		 *            to add
		 * @param cleanupStreamType
		 *            to use for the cleanup metadata
		 * @param cleanupSmudgeCommand
		 *            to use for the cleanup metadata
		 * @param checkoutStreamType
		 *            to use for the checkout metadata
		 * @param checkoutSmudgeCommand
		 *            to use for the checkout metadata
		 */
		public virtual void AddToCheckout(string path, DirCacheEntry entry, CoreConfig.EolStreamType cleanupStreamType, string cleanupSmudgeCommand, CoreConfig.EolStreamType checkoutStreamType, string checkoutSmudgeCommand) {
			if (entry != null) {
				// In some cases, we just want to add the metadata.
				toBeCheckedOut.Put(path, entry);
			}
			AddCheckoutMetadata(cleanupMetadataByPath, path, cleanupStreamType, cleanupSmudgeCommand);
			AddCheckoutMetadata(checkoutMetadataByPath, path, checkoutStreamType, checkoutSmudgeCommand);
		}

		/*
		 * Gets a map which maps the paths of files which have to be checked out
		 * because the operation created new fully-merged content for this file
		 * into the index.
		 * <p>
		 * This means: the operation wrote a new stage 0 entry for this path.
		 * </p>
		 *
		 * @return the map
		 */
		public virtual Map<string, DirCacheEntry> GetToBeCheckedOut() {
			return toBeCheckedOut;
		}

		/*
		 * Remembers the given file to be deleted.
		 * <p>
		 * Note the actual deletion is only done in
		 * {@link #writeWorkTreeChanges}.
		 *
		 * @param path
		 *            of the file to be deleted
		 * @param file
		 *            to be deleted
		 * @param streamType
		 *            to use for cleanup metadata
		 * @param smudgeCommand
		 *            to use for cleanup metadata
		 */
		public virtual void DeleteFile(string path, File file, CoreConfig.EolStreamType streamType, string smudgeCommand) {
			toBeDeleted.Put(path, file);
			if (file != null && file.IsFile()) {
				AddCheckoutMetadata(cleanupMetadataByPath, path, streamType, smudgeCommand);
			}
		}

		/*
		 * Remembers the {@link CheckoutMetadata} for the given path; it may be
		 * needed in {@link #checkout()} or in {@link #revertModifiedFiles()}.
		 *
		 * @param map
		 *            to add the metadata to
		 * @param path
		 *            of the current node
		 * @param streamType
		 *            to use for the metadata
		 * @param smudgeCommand
		 *            to use for the metadata
		 */
		internal void AddCheckoutMetadata(Map<string, DirCacheCheckout.CheckoutMetadata> map, string path, CoreConfig.EolStreamType streamType, string smudgeCommand) {
			if (inCore || map == null) {
				return;
			}
			map.Put(path, new DirCacheCheckout.CheckoutMetadata(streamType, smudgeCommand));
		}

		/*
		 * Detects if CRLF conversion has been configured.
		 * <p>
		 * See {@link EolStreamTypeUtil#detectStreamType} for more info.
		 *
		 * @param attributes
		 *            of the file for which the type is to be detected
		 * @return the detected type
		 */
		public virtual CoreConfig.EolStreamType DetectCheckoutStreamType(Attributes attributes) {
			if (inCore) {
				return null;
			}
			return EolStreamTypeUtil.DetectStreamType(TreeWalk.OperationType.CHECKOUT_OP, workingTreeOptions, attributes);
		}

		internal void HandleDeletedFiles() {
			// Iterate in reverse so that "folder/file" is deleted before
			// "folder". Otherwise, this could result in a failing path because
			// of a non-empty directory, for which delete() would fail.
			foreach (string path in toBeDeleted.DescendingKeySet()) {
				File file = inCore ? null : toBeDeleted.Get(path);
				if (file != null && !file.Delete()) {
					if (!file.IsDirectory()) {
						result.failedToDelete.Add(path);
					}
				}
			}
		}

		/*
		 * Marks the given path as modified in the operation.
		 *
		 * @param path
		 *            to mark as modified
		 */
		public virtual void MarkAsModified(string path) {
			result.modifiedFiles.Add(path);
		}

		/*
		 * Gets the list of files which were modified in this operation.
		 *
		 * @return the list
		 */
		public virtual List<string> GetModifiedFiles() {
			return result.modifiedFiles;
		}

		internal void Checkout() {
			foreach (Map.Entry<string, DirCacheEntry> entry in toBeCheckedOut.EntrySet()) {
				DirCacheEntry dirCacheEntry = entry.GetValue();
				string gitPath = entry.GetKey();
				if (dirCacheEntry.GetFileMode() == FileMode.GITLINK) {
					checkout.CheckoutGitlink(dirCacheEntry, gitPath);
				}
				else {
					checkout.DoCheckout(dirCacheEntry, checkoutMetadataByPath.Get(gitPath), reader, gitPath);
					result.modifiedFiles.Add(gitPath);
				}
			}
		}

		/*
		 * Reverts any uncommitted changes in the worktree. We know that for all
		 * modified or deleted files the old content was in the old index and
		 * the index contained only stage 0. In case of inCore operation just
		 * clear the history of modified files.
		 *
		 * @throws IOException
		 *             in case the cleaning up failed
		 */
		public virtual void RevertModifiedFiles() {
			if (inCore) {
				result.modifiedFiles.Clear();
				return;
			}
			if (indexChangesWritten || (result.modifiedFiles.IsEmpty() && toBeDeleted.IsEmpty())) {
				return;
			}
			global::NGit.Dircache.Checkout revertCheckout = new global::NGit.Dircache.Checkout(NonNullRepo(), workingTreeOptions, CheckoutLimits.UNLIMITED);
			foreach (string path in result.modifiedFiles) {
				RevertPath(revertCheckout, path);
			}
			foreach (Map.Entry<string, File> deleted in toBeDeleted.EntrySet()) {
				File file = deleted.GetValue();
				if (file != null && !file.Exists()) {
					RevertPath(revertCheckout, deleted.GetKey());
				}
			}
		}

		internal void RevertPath(global::NGit.Dircache.Checkout revertCheckout, string path) {
			DirCacheEntry entry = dirCache.GetEntry(path);
			if (entry != null) {
				revertCheckout.DoCheckout(entry, cleanupMetadataByPath.Get(path), reader, path);
			}
		}

		public virtual void Close() {
			if (implicitDirCache) {
				dirCache.Unlock();
			}
		}

		/*
		 * Updates the file in the checkout with the given content.
		 *
		 * @param inputStream
		 *            the content to be updated
		 * @param streamType
		 *            for parsing the content
		 * @param smudgeCommand
		 *            for formatting the content
		 * @param path
		 *            of the file to be updated, relative to the working tree
		 * @throws IOException
		 *             if the file cannot be updated
		 * @since 8.1
		 */
		public virtual void UpdateFileWithContent(DirCacheCheckout.StreamSupplier inputStream, CoreConfig.EolStreamType streamType, string smudgeCommand, string path) {
			if (inCore) {
				return;
			}
			checkout.DoCheckout(inputStream, new DirCacheCheckout.CheckoutMetadata(streamType, smudgeCommand), path);
		}

		/*
		 * Updates the file in the checkout with the given content.
		 *
		 * @param inputStream
		 *            the content to be updated
		 * @param streamType
		 *            for parsing the content
		 * @param smudgeCommand
		 *            for formatting the content
		 * @param path
		 *            of the file to be updated
		 * @param file
		 *            ignored; the target file is resolved from {@code path}
		 *            under the repository working tree
		 * @throws IOException
		 *             if the file cannot be updated
		 * @deprecated use
		 *             {@link #updateFileWithContent(StreamSupplier, EolStreamType, String, String)}
		 *             instead
		 */
		public virtual void UpdateFileWithContent(DirCacheCheckout.StreamSupplier inputStream, CoreConfig.EolStreamType streamType, string smudgeCommand, string path, File file) {
			UpdateFileWithContent(inputStream, streamType, smudgeCommand, path);
		}

		/*
		 * Creates a path with the given content, and adds it to the specified
		 * stage to the index builder.
		 *
		 * @param input
		 *            the content to be updated
		 * @param path
		 *            of the file to be updated
		 * @param fileMode
		 *            of the modified file
		 * @param entryStage
		 *            of the new entry
		 * @param lastModified
		 *            instant of the modified file
		 * @param len
		 *            of the content
		 * @param lfsAttribute
		 *            for checking for LFS enablement
		 * @return the entry which was added to the index
		 * @throws IOException
		 *             if inserting the content fails
		 */
		public virtual DirCacheEntry InsertToIndex(InputStream input, byte[] path, FileMode fileMode, int entryStage, Instant lastModified, int len, Attribute lfsAttribute) {
			return AddExistingToIndex(InsertResult(input, lfsAttribute, len), path, fileMode, entryStage, lastModified, len);
		}

		/*
		 * Adds a path with the specified stage to the index builder.
		 *
		 * @param objectId
		 *            of the existing object to add
		 * @param path
		 *            of the modified file
		 * @param fileMode
		 *            of the modified file
		 * @param entryStage
		 *            of the new entry
		 * @param lastModified
		 *            instant of the modified file
		 * @param len
		 *            of the modified file content
		 * @return the entry which was added to the index
		 */
		public virtual DirCacheEntry AddExistingToIndex(ObjectId objectId, byte[] path, FileMode fileMode, int entryStage, Instant lastModified, int len) {
			DirCacheEntry dce = new DirCacheEntry(path, entryStage);
			dce.SetFileMode(fileMode);
			if (lastModified != null) {
				dce.SetLastModified(lastModified);
			}
			dce.SetLength(inCore ? 0 : len);
			dce.SetObjectId(objectId);
			builder.Add(dce);
			return dce;
		}

		internal ObjectId InsertResult(InputStream input, Attribute lfsAttribute, long length) {
			using (LfsFactory.LfsInputStream @is = LfsFactory.GetInstance().ApplyCleanFilter(repo, input, length, lfsAttribute))
			{
				return inserter.Insert(Constants.OBJ_BLOB, @is.GetLength(), @is);
			}
		}

		/*
		 * Gets the non-null repository instance of this
		 * {@link WorkTreeUpdater}.
		 *
		 * @return non-null repository instance
		 * @throws NullPointerException
		 *             if the handler was constructed without a repository.
		 */
		internal Repository NonNullRepo() {
			return Objects.RequireNonNull<Repository>(repo, new SupplierLambda<string>(() => JGitText.Get().repositoryIsRequired));
		}
	}

	/*
	 * If the merge fails (means: not stopped because of unresolved conflicts)
	 * this enum is used to explain why it failed
	 */
	public class MergeFailureReason : Sharpen.Enum {
		/* the merge failed because of a dirty index */
		public static readonly MergeFailureReason DIRTY_INDEX = (MergeFailureReason)new MergeFailureReason().Init("DIRTY_INDEX", 0);

		/* the merge failed because of a dirty workingtree */
		public static readonly MergeFailureReason DIRTY_WORKTREE = (MergeFailureReason)new MergeFailureReason().Init("DIRTY_WORKTREE", 1);

		/* the merge failed because of a file could not be deleted */
		public static readonly MergeFailureReason COULD_NOT_DELETE = (MergeFailureReason)new MergeFailureReason().Init("COULD_NOT_DELETE", 2);

		private static readonly MergeFailureReason[] values_ = { DIRTY_INDEX, DIRTY_WORKTREE, COULD_NOT_DELETE };

		public static MergeFailureReason[] Values() {
			return (MergeFailureReason[])values_.Clone();
		}

		public static MergeFailureReason ValueOf(string name) {
			return (MergeFailureReason)Sharpen.Enum.ValueOf(typeof(MergeFailureReason), name);
		}
	}

	/*
	 * The tree walk which we'll iterate over to merge entries.
	 *
	 * @since 3.4
	 */
	protected internal NameConflictTreeWalk tw;

	/*
	 * string versions of a list of commit SHA1s
	 *
	 * @since 3.0
	 */
	protected internal string[] commitNames;

	/*
	 * Index of the base tree within the {@link #tw tree walk}.
	 *
	 * @since 3.4
	 */
	protected internal const int T_BASE = 0;

	/*
	 * Index of our tree in withthe {@link #tw tree walk}.
	 *
	 * @since 3.4
	 */
	protected internal const int T_OURS = 1;

	/*
	 * Index of their tree within the {@link #tw tree walk}.
	 *
	 * @since 3.4
	 */
	protected internal const int T_THEIRS = 2;

	/*
	 * Index of the index tree within the {@link #tw tree walk}.
	 *
	 * @since 3.4
	 */
	protected internal const int T_INDEX = 3;

	/*
	 * Index of the working directory tree within the {@link #tw tree walk}.
	 *
	 * @since 3.4
	 */
	protected internal const int T_FILE = 4;

	/*
	 * Handler for repository I/O actions.
	 *
	 * @since 6.3
	 */
	protected internal ResolveMerger.WorkTreeUpdater workTreeUpdater;

	/*
	 * merge result as tree
	 *
	 * @since 3.0
	 */
	protected internal ObjectId resultTree;

	/*
	 * Files modified during this operation. Note this list is only updated after a successful write.
	 */
	protected internal List<string> modifiedFiles = new ArrayList<string>();

	/*
	 * Paths that could not be merged by this merger because of an unsolvable
	 * conflict.
	 *
	 * @since 3.4
	 */
	protected internal List<string> unmergedPaths = new ArrayList<string>();

	/*
	 * Low-level textual merge results. Will be passed on to the callers in case
	 * of conflicts.
	 *
	 * @since 3.4
	 */
	protected internal Map<string, MergeResult> mergeResults = new HashMap<string, MergeResult>();

	/*
	 * Paths for which the merge failed altogether.
	 *
	 * @since 3.4
	 */
	protected internal Map<string, ResolveMerger.MergeFailureReason> failingPaths = new HashMap<string, ResolveMerger.MergeFailureReason>();

	/*
	 * Updated as we merge entries of the tree walk. Tells us whether we should
	 * recurse into the entry if it is a subtree.
	 *
	 * @since 3.4
	 */
	protected internal bool enterSubtree;

	/*
	 * Set to true if this merge should work in-memory. The repos dircache and
	 * workingtree are not touched by this method. Eventually needed files are
	 * created as temporary files and a new empty, in-memory dircache will be
	 * used instead the repo's one. Often used for bare repos where the repo
	 * doesn't even have a workingtree and dircache.
	 * @since 3.0
	 */
	protected internal bool inCore;

	/*
	 * Directory cache
	 * @since 3.0
	 */
	protected internal DirCache dircache;

	/*
	 * The iterator to access the working tree. If set to <code>null</code> this
	 * merger will not touch the working tree.
	 * @since 3.0
	 */
	protected internal WorkingTreeIterator workingTreeIterator;

	/*
	 * our merge algorithm
	 * @since 3.0
	 */
	protected internal MergeAlgorithm mergeAlgorithm;

	private MergeCommand.ConflictStyle conflictStyle;

	private readonly CheckoutLimiter mergeBufferLimiter;

	/*
	 * The {@link ContentMergeStrategy} to use for "resolve" and "recursive"
	 * merges.
	 */
	private ContentMergeStrategy contentStrategy = ContentMergeStrategy.CONFLICT;

	/*
	 * The {@link AttributesNodeProvider} to use while merging trees.
	 *
	 * @since 6.10.1
	 */
	protected internal AttributesNodeProvider attributesNodeProvider;

	private static MergeAlgorithm GetMergeAlgorithm(Config config) {
		DiffAlgorithm.SupportedAlgorithm diffAlg = config.GetEnum<DiffAlgorithm.SupportedAlgorithm>(ConfigConstants.CONFIG_DIFF_SECTION, null, ConfigConstants.CONFIG_KEY_ALGORITHM, DiffAlgorithm.SupportedAlgorithm.HISTOGRAM);
		return new MergeAlgorithm(DiffAlgorithm.GetAlgorithm(diffAlg));
	}

	private static string[] DefaultCommitNames() {
		return new string[] { "BASE", "OURS", "THEIRS" };
		//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
	}

	/*
	 * Constructor for ResolveMerger.
	 *
	 * @param local
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 * @param inCore
	 *            a boolean.
	 */
	protected internal ResolveMerger(Repository local, bool inCore) : base(local) {
		Config config = local.GetConfig();
		mergeAlgorithm = GetMergeAlgorithm(config);
		conflictStyle = GetConflictStyle(config);
		commitNames = DefaultCommitNames();
		this.inCore = inCore;
		mergeBufferLimiter = CheckoutLimiter.Create(local.GetCheckoutLimits());
	}

	/*
	 * Constructor for ResolveMerger.
	 *
	 * @param local
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 */
	protected internal ResolveMerger(Repository local) : this(local, false) {
	}

	/*
	 * Constructor for ResolveMerger.
	 *
	 * @param inserter
	 *            an {@link org.eclipse.jgit.lib.ObjectInserter} object.
	 * @param config
	 *            the repository configuration
	 * @since 4.8
	 */
	protected internal ResolveMerger(ObjectInserter inserter, Config config) : base(inserter) {
		mergeAlgorithm = GetMergeAlgorithm(config);
		conflictStyle = GetConflictStyle(config);
		commitNames = DefaultCommitNames();
		inCore = true;
		mergeBufferLimiter = CheckoutLimiter.Create(CheckoutLimits.UNLIMITED);
	}

	/*
	 * Retrieves the content merge strategy for content conflicts.
	 *
	 * @return the {@link ContentMergeStrategy} in effect
	 * @since 5.12
	 */
	public virtual ContentMergeStrategy GetContentMergeStrategy() {
		return contentStrategy;
	}

	/*
	 * Sets the content merge strategy for content conflicts.
	 *
	 * @param strategy
	 *            {@link ContentMergeStrategy} to use
	 * @since 5.12
	 */
	public virtual void SetContentMergeStrategy(ContentMergeStrategy strategy) {
		contentStrategy = strategy == null ? ContentMergeStrategy.CONFLICT : strategy;
	}

	/*
	 * Sets the conflict style to be used when formatting merge conflicts.
	 *
	 * @param conflictStyle
	 *            a {@link org.eclipse.jgit.api.MergeCommand.ConflictStyle}
	 * @since 7.6
	 */
	public virtual void SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
	}

	private MergeCommand.ConflictStyle GetConflictStyle(Config config) {
		return config.GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	protected internal override bool MergeImpl() {
		return MergeTrees(MergeBase(), sourceTrees[0], sourceTrees[1], false);
	}

	/*
	 * adds a new path with the specified stage to the index builder
	 *
	 * @param path
	 *            the new path
	 * @param p
	 *            canonical tree parser
	 * @param stage
	 *            the stage
	 * @param lastModified
	 *            lastModified attribute of the file
	 * @param len
	 *            file length
	 * @return the entry which was added to the index
	 */
	private DirCacheEntry Add(byte[] path, CanonicalTreeParser p, int stage, Instant lastModified, long len) {
		if (p != null && !p.GetEntryFileMode().Equals(FileMode.TREE)) {
			return workTreeUpdater.AddExistingToIndex(p.GetEntryObjectId(), path, p.GetEntryFileMode(), stage, lastModified, (int)len);
		}
		return null;
	}

	/*
	 * Adds the conflict stages for the current path of {@link #tw} to the index
	 * builder and returns the "theirs" stage; if present.
	 *
	 * @param base
	 *            of the conflict
	 * @param ours
	 *            of the conflict
	 * @param theirs
	 *            of the conflict
	 * @return the {@link DirCacheEntry} for the "theirs" stage, or {@code null}
	 */
	private DirCacheEntry AddConflict(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs) {
		Add(tw.GetRawPath(), @base, DirCacheEntry.STAGE_1, Instant.EPOCH, 0);
		Add(tw.GetRawPath(), ours, DirCacheEntry.STAGE_2, Instant.EPOCH, 0);
		return Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_3, Instant.EPOCH, 0);
	}

	/*
	 * adds a entry to the index builder which is a copy of the specified
	 * DirCacheEntry
	 *
	 * @param e
	 *            the entry which should be copied
	 *
	 * @return the entry which was added to the index
	 */
	private DirCacheEntry Keep(DirCacheEntry e) {
		return workTreeUpdater.AddExistingToIndex(e.GetObjectId(), e.GetRawPath(), e.GetFileMode(), e.GetStage(), e.GetLastModifiedInstant(), e.GetLength());
	}

	/*
	 * Adds a {@link DirCacheEntry} for direct checkout and remembers its
	 * {@link CheckoutMetadata}.
	 *
	 * @param path
	 *            of the entry
	 * @param entry
	 *            to add
	 * @param attributes
	 *            the {@link Attributes} of the trees. Must not be retained
	 *            outside of the scope of the method invocation
	 * @throws IOException
	 *             if the {@link CheckoutMetadata} cannot be determined
	 * @since 7.8
	 */
	protected internal virtual void AddToCheckout(string path, DirCacheEntry entry, MergeAttributes attributes) {
		CoreConfig.EolStreamType cleanupStreamType = workTreeUpdater.DetectCheckoutStreamType(attributes.Ours());
		string cleanupSmudgeCommand = tw.GetSmudgeCommand(attributes.Ours());
		CoreConfig.EolStreamType checkoutStreamType = workTreeUpdater.DetectCheckoutStreamType(attributes.Theirs());
		string checkoutSmudgeCommand = tw.GetSmudgeCommand(attributes.Theirs());
		workTreeUpdater.AddToCheckout(path, entry, cleanupStreamType, cleanupSmudgeCommand, checkoutStreamType, checkoutSmudgeCommand);
	}

	/*
	 * Remember a path for deletion, and remember its {@link CheckoutMetadata}
	 * in case it has to be restored in the cleanUp.
	 *
	 * @param path
	 *            of the entry
	 * @param isFile
	 *            whether it is a file
	 * @param attributes
	 *            to use for determining the {@link CheckoutMetadata}
	 * @throws IOException
	 *             if the {@link CheckoutMetadata} cannot be determined
	 * @since 5.1
	 */
	protected internal virtual void AddDeletion(string path, bool isFile, Attributes attributes) {
		if (db == null || NonNullRepo().IsBare() || !isFile) {
			return;
		}
		File file = new File(NonNullRepo().GetWorkTree(), path);
		CoreConfig.EolStreamType streamType = workTreeUpdater.DetectCheckoutStreamType(attributes);
		string smudgeCommand = tw.GetSmudgeCommand(attributes);
		workTreeUpdater.DeleteFile(path, file, streamType, smudgeCommand);
	}

	/*
	 * Processes one path and tries to merge taking git attributes in account.
	 * This method will do all trivial (not content) merges and will also detect
	 * if a merge will fail. The merge will fail when one of the following is
	 * true
	 * <ul>
	 * <li>the index entry does not match the entry in ours. When merging one
	 * branch into the current HEAD, ours will point to HEAD and theirs will
	 * point to the other branch. It is assumed that the index matches the HEAD
	 * because it will only not match HEAD if it was populated before the merge
	 * operation. But the merge commit should not accidentally contain
	 * modifications done before the merge. Check the <a href=
	 * "http://www.kernel.org/pub/software/scm/git/docs/git-read-tree.html#_3_way_merge"
	 * >git read-tree</a> documentation for further explanations.</li>
	 * <li>A conflict was detected and the working-tree file is dirty. When a
	 * conflict is detected the content-merge algorithm will try to write a
	 * merged version into the working-tree. If the file is dirty we would
	 * override unsaved data.</li>
	 * </ul>
	 *
	 * @param base
	 *            the common base for ours and theirs
	 * @param ours
	 *            the ours side of the merge. When merging a branch into the
	 *            HEAD ours will point to HEAD
	 * @param theirs
	 *            the theirs side of the merge. When merging a branch into the
	 *            current HEAD theirs will point to the branch which is merged
	 *            into HEAD.
	 * @param index
	 *            the index entry
	 * @param work
	 *            the file in the working tree
	 * @param ignoreConflicts
	 *            see
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#mergeTrees(AbstractTreeIterator, RevTree, RevTree, boolean)}
	 * @param attributes
	 *            the {@link Attributes} for the three trees. Must not be
	 *            retained outside of the scope of the method invocation
	 * @return <code>false</code> if the merge will fail because the index entry
	 *         didn't match ours or the working-dir file was dirty and a
	 *         conflict occurred
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 7.8
	 */
	protected internal virtual bool ProcessEntry(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs, DirCacheBuildIterator index, WorkingTreeIterator work, bool ignoreConflicts, MergeAttributes attributes) {
		enterSubtree = true;
		int modeO = tw.GetRawMode(T_OURS);
		int modeT = tw.GetRawMode(T_THEIRS);
		int modeB = tw.GetRawMode(T_BASE);
		bool gitLinkMerging = IsGitLink(modeO) || IsGitLink(modeT) || IsGitLink(modeB);
		if (modeO == 0 && modeT == 0 && modeB == 0) {
			// File is either untracked or new, staged but uncommitted
			return true;
		}
		if (IsIndexDirty()) {
			return false;
		}
		DirCacheEntry ourDce = null;
		if (index == null || index.GetDirCacheEntry() == null) {
			// create a fake DCE, but only if ours is valid. ours is kept only
			// in case it is valid, so a null ourDce is ok in all other cases.
			if (NonTree(modeO)) {
				ourDce = new DirCacheEntry(tw.GetRawPath());
				ourDce.SetObjectId(tw.GetObjectId(T_OURS));
				ourDce.SetFileMode(tw.GetFileMode(T_OURS));
			}
		}
		else {
			ourDce = index.GetDirCacheEntry();
		}
		if (NonTree(modeO) && NonTree(modeT) && tw.IdEqual(T_OURS, T_THEIRS)) {
			// OURS and THEIRS have equal content. Check the file mode
			if (modeO == modeT) {
				// content and mode of OURS and THEIRS are equal: it doesn't
				// matter which one we choose. OURS is chosen. Since the index
				// is clean (the index matches already OURS) we can keep the existing one
				Keep(ourDce);
				// no checkout needed!
				return true;
			}
			// same content but different mode on OURS and THEIRS.
			// Try to merge the mode and report an error if this is
			// not possible.
			int newMode = MergeFileModes(modeB, modeO, modeT);
			if (newMode != FileMode.MISSING.GetBits()) {
				if (newMode == modeO) {
					// ours version is preferred
					Keep(ourDce);
				}
				else {
					// the preferred version THEIRS has a different mode
					// than ours. Check it out!
					if (IsWorktreeDirty(work, ourDce)) {
						return false;
					}
					// we know about length and lastMod only after we have
					// written the new content.
					// This will happen later. Set these values to 0 for know.
					DirCacheEntry e = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
					AddToCheckout(tw.GetPathString(), e, attributes);
				}
				return true;
			}
			if (!ignoreConflicts) {
				// FileModes are not mergeable. We found a conflict on modes.
				// For conflicting entries we don't know lastModified and
				// length.
				// This path can be skipped on ignoreConflicts, so the caller
				// could use virtual commit.
				AddConflict(@base, ours, theirs);
				unmergedPaths.Add(tw.GetPathString());
				mergeResults.Put(tw.GetPathString(), new MergeResult(Collections.EmptyList<Sequence>()));
			}
			return true;
		}
		if (modeB == modeT && tw.IdEqual(T_BASE, T_THEIRS)) {
			// THEIRS was not changed compared to BASE. All changes must be in
			// OURS. OURS is chosen. We can keep the existing entry.
			if (ourDce != null) {
				Keep(ourDce);
			}
			// no checkout needed!
			return true;
		}
		if (modeB == modeO && tw.IdEqual(T_BASE, T_OURS)) {
			// OURS was not changed compared to BASE. All changes must be in
			// THEIRS. THEIRS is chosen.
			// Check worktree before checking out THEIRS
			if (IsWorktreeDirty(work, ourDce)) {
				return false;
			}
			if (NonTree(modeT)) {
				// we know about length and lastMod only after we have written
				// the new content.
				// This will happen later. Set these values to 0 for know.
				DirCacheEntry e = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
				if (e != null) {
					AddToCheckout(tw.GetPathString(), e, attributes);
				}
				return true;
			}
			// we want THEIRS ... but THEIRS contains a folder or the
			// deletion of the path. Delete what's in the working tree,
			// which we know to be clean.
			if (tw.GetTreeCount() > T_FILE && tw.GetRawMode(T_FILE) == 0) {
				// Not present in working tree, so nothing to delete
				return true;
			}
			if (modeT != 0 && modeT == modeB) {
				// Base, ours, and theirs all contain a folder: don't delete
				return true;
			}
			AddDeletion(tw.GetPathString(), NonTree(modeO), attributes.Ours());
			return true;
		}
		if (tw.IsSubtree()) {
			// file/folder conflicts: here I want to detect only file/folder
			// conflict between ours and theirs. file/folder conflicts between
			// base/index/workingTree and something else are not relevant or
			// detected later
			if (NonTree(modeO) != NonTree(modeT)) {
				if (ignoreConflicts) {
					// In case of merge failures, ignore this path instead of reporting unmerged, so
					// a caller can use virtual commit. This will not result in files with conflict
					// markers in the index/working tree. The actual diff on the path will be
					// computed directly on children.
					enterSubtree = false;
					return true;
				}
				if (NonTree(modeB)) {
					Add(tw.GetRawPath(), @base, DirCacheEntry.STAGE_1, Instant.EPOCH, 0);
				}
				if (NonTree(modeO)) {
					Add(tw.GetRawPath(), ours, DirCacheEntry.STAGE_2, Instant.EPOCH, 0);
				}
				if (NonTree(modeT)) {
					Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_3, Instant.EPOCH, 0);
				}
				unmergedPaths.Add(tw.GetPathString());
				enterSubtree = false;
				return true;
			}
			// ours and theirs are both folders or both files (and treewalk
			// tells us we are in a subtree because of index or working-dir).
			// If they are both folders no content-merge is required - we can
			// return here.
			if (!NonTree(modeO)) {
				return true;
			}
			// ours and theirs are both files, just fall out of the if block
			// and do the content merge
		}
		if (NonTree(modeO) && NonTree(modeT)) {
			// Check worktree before modifying files
			bool worktreeDirty = IsWorktreeDirty(work, ourDce);
			if (!attributes.Ours().CanBeContentMerged() && worktreeDirty) {
				return false;
			}
			if (gitLinkMerging && ignoreConflicts) {
				// Always select 'ours' in case of GITLINK merge failures so
				// a caller can use virtual commit.
				Add(tw.GetRawPath(), ours, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
				return true;
			}
			else if (gitLinkMerging) {
				AddConflict(@base, ours, theirs);
				MergeResult result = CreateGitLinksMergeResult(@base, ours, theirs);
				result.SetContainsConflicts(true);
				mergeResults.Put(tw.GetPathString(), result);
				unmergedPaths.Add(tw.GetPathString());
				return true;
			}
			else if (!attributes.Ours().CanBeContentMerged()) {
				// File marked as binary
				switch (GetContentMergeStrategy().Ordinal()) {
				case 1 /* OURS */:
					Keep(ourDce);
					return true;
				case 2 /* THEIRS */:
					DirCacheEntry theirEntry = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
					AddToCheckout(tw.GetPathString(), theirEntry, attributes);
					return true;
				default:
					break;
				}
				if (ignoreConflicts) {
					// If the path is selected to be treated as binary via attributes, we do not perform
					// content merge. When ignoreConflicts = true, we simply keep OURS to allow virtual commit
					// to be built.
					Keep(ourDce);
					return true;
				}
				// add the conflicting path to merge result
				string currentPath = tw.GetPathString();
				MergeResult result = new MergeResult(Collections.EmptyList<Sequence>());
				result.SetContainsConflicts(true);
				mergeResults.Put(currentPath, result);
				AddConflict(@base, ours, theirs);
				// attribute merge issues are conflicts but not failures
				unmergedPaths.Add(currentPath);
				return true;
			}
			// Check worktree before modifying files
			if (worktreeDirty) {
				return false;
			}
			MergeResult result_1 = null;
			bool hasSymlink = FileMode.SYMLINK.Equals(modeO) || FileMode.SYMLINK.Equals(modeT);
			string currentPath_1 = tw.GetPathString();
			// if the path is not a symlink in ours and theirs
			if (!hasSymlink) {
				try {
					result_1 = ContentMerge(@base, ours, theirs, attributes, GetContentMergeStrategy());
					if (result_1.ContainsConflicts() && !ignoreConflicts) {
						result_1.SetContainsConflicts(true);
						unmergedPaths.Add(currentPath_1);
					}
					else if (ignoreConflicts) {
						result_1.SetContainsConflicts(false);
					}
					UpdateIndex(@base, ours, theirs, result_1, attributes.Ours());
					workTreeUpdater.MarkAsModified(currentPath_1);
					// Entry is null - only add the metadata
					AddToCheckout(currentPath_1, null, attributes);
					return true;
				}
				catch (BinaryBlobException e) {
					// The file is binary in either OURS, THEIRS or BASE
					if (ignoreConflicts) {
						// When ignoreConflicts = true, we simply keep OURS to allow virtual commit to be built.
						Keep(ourDce);
						return true;
					}
				}
			}
			switch (GetContentMergeStrategy().Ordinal()) {
			case 1 /* OURS */:
				Keep(ourDce);
				return true;
			case 2 /* THEIRS */:
				DirCacheEntry e = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
				if (e != null) {
					AddToCheckout(currentPath_1, e, attributes);
				}
				return true;
			default:
				result_1 = new MergeResult(Collections.EmptyList<Sequence>());
				result_1.SetContainsConflicts(true);
				break;
			}
			if (hasSymlink) {
				if (ignoreConflicts) {
					result_1.SetContainsConflicts(false);
					if (((modeT & FileMode.TYPE_MASK) == FileMode.TYPE_FILE)) {
						DirCacheEntry e = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
						AddToCheckout(currentPath_1, e, attributes);
					}
					else {
						Keep(ourDce);
					}
				}
				else {
					DirCacheEntry e = AddConflict(@base, ours, theirs);
					mergeResults.Put(currentPath_1, result_1);
					unmergedPaths.Add(currentPath_1);
					// If theirs is a file, check it out. In link/file
					// conflicts, C git prefers the file.
					if (((modeT & FileMode.TYPE_MASK) == FileMode.TYPE_FILE) && e != null) {
						AddToCheckout(currentPath_1, e, attributes);
					}
				}
			}
			else {
				// This is reachable if contentMerge() call above threw BinaryBlobException, so we don't
				// need to check ignoreConflicts here, since it's already handled above.
				result_1.SetContainsConflicts(true);
				AddConflict(@base, ours, theirs);
				unmergedPaths.Add(currentPath_1);
				mergeResults.Put(currentPath_1, result_1);
			}
			return true;
		}
		else if (modeO != modeT) {
			// OURS or THEIRS has been deleted
			if (((modeO != 0 && !tw.IdEqual(T_BASE, T_OURS)) || (modeT != 0 && !tw.IdEqual(T_BASE, T_THEIRS)))) {
				if (gitLinkMerging && ignoreConflicts) {
					Add(tw.GetRawPath(), ours, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
				}
				else if (gitLinkMerging) {
					AddConflict(@base, ours, theirs);
					MergeResult result = CreateGitLinksMergeResult(@base, ours, theirs);
					result.SetContainsConflicts(true);
					mergeResults.Put(tw.GetPathString(), result);
					unmergedPaths.Add(tw.GetPathString());
				}
				else {
					bool isSymLink = ((modeO | modeT) & FileMode.TYPE_MASK) == FileMode.TYPE_SYMLINK;
					// Content merge strategy does not apply to delete-modify
					// conflicts!
					MergeResult result;
					if (isSymLink) {
						// No need to do a content merge
						result = new MergeResult(Collections.EmptyList<Sequence>());
						result.SetContainsConflicts(true);
					}
					else {
						try {
							result = ContentMerge(@base, ours, theirs, attributes, ContentMergeStrategy.CONFLICT);
						}
						catch (BinaryBlobException e) {
							result = new MergeResult(Collections.EmptyList<Sequence>());
							result.SetContainsConflicts(true);
						}
					}
					if (ignoreConflicts) {
						result.SetContainsConflicts(false);
						if (isSymLink) {
							if (modeO != 0) {
								Keep(ourDce);
							}
							else {
								// Check out theirs
								if (IsWorktreeDirty(work, ourDce)) {
									return false;
								}
								DirCacheEntry e = Add(tw.GetRawPath(), theirs, DirCacheEntry.STAGE_0, Instant.EPOCH, 0);
								if (e != null) {
									AddToCheckout(tw.GetPathString(), e, attributes);
								}
							}
						}
						else {
							// In case a conflict is detected the working tree
							// file is again filled with new content (containing
							// conflict markers). But also stage 0 of the index
							// is filled with that content.
							UpdateIndex(@base, ours, theirs, result, attributes.Ours());
						}
					}
					else {
						DirCacheEntry e = AddConflict(@base, ours, theirs);
						// OURS was deleted checkout THEIRS
						if (modeO == 0) {
							// Check worktree before checking out THEIRS
							if (IsWorktreeDirty(work, ourDce)) {
								return false;
							}
							if (NonTree(modeT) && e != null) {
								AddToCheckout(tw.GetPathString(), e, attributes);
							}
						}
						unmergedPaths.Add(tw.GetPathString());
						// generate a MergeResult for the deleted file
						mergeResults.Put(tw.GetPathString(), result);
					}
				}
			}
		}
		return true;
	}

	private static MergeResult CreateGitLinksMergeResult(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs) {
		return new MergeResult(Collections.ListOf<Sequence>(Arrays.AsList<SubmoduleConflict>(new SubmoduleConflict(@base == null ? null : @base.GetEntryObjectId()), new SubmoduleConflict(ours == null ? null : ours.GetEntryObjectId()), new SubmoduleConflict(theirs == null ? null : theirs.GetEntryObjectId()))));
	}

	/*
	 * Does the content merge. The three texts base, ours and theirs are
	 * specified with {@link CanonicalTreeParser}. If any of the parsers is
	 * specified as <code>null</code> then an empty text will be used instead.
	 *
	 * @param base
	 *            used to parse base tree
	 * @param ours
	 *            used to parse ours tree
	 * @param theirs
	 *            used to parse theirs tree
	 * @param attributes
	 *            attributes for the different stages. Must not be retained
	 *            outside of the scope of the method invocation
	 * @param strategy
	 *            merge strategy
	 *
	 * @return the result of the content merge
	 * @throws BinaryBlobException
	 *             if any of the blobs looks like a binary blob
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private MergeResult ContentMerge(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs, MergeAttributes attributes, ContentMergeStrategy strategy) {
		// TW: The attributes here are used to determine the LFS smudge filter.
		// Is doing a content merge on LFS items really a good idea??
		RawText baseText = @base == null ? RawText.EMPTY_TEXT : GetRawText(@base.GetEntryObjectId(), attributes.Base());
		RawText ourText = ours == null ? RawText.EMPTY_TEXT : GetRawText(ours.GetEntryObjectId(), attributes.Ours());
		RawText theirsText = theirs == null ? RawText.EMPTY_TEXT : GetRawText(theirs.GetEntryObjectId(), attributes.Theirs());
		mergeAlgorithm.SetContentMergeStrategy(GetAttributesContentMergeStrategy(attributes.Ours(), strategy));
		return mergeAlgorithm.Merge<RawText>(RawTextComparator.DEFAULT, baseText, ourText, theirsText);
	}

	private ContentMergeStrategy GetAttributesContentMergeStrategy(Attributes attributes, ContentMergeStrategy strategy) {
		Attribute attr = attributes.Get(Constants.ATTR_MERGE);
		if (attr != null) {
			string attrValue = attr.GetValue();
			if (attrValue != null && attrValue.Equals(Constants.ATTR_BUILTIN_UNION_MERGE_DRIVER)) {
				return ContentMergeStrategy.UNION;
			}
		}
		return strategy;
	}

	private bool IsIndexDirty() {
		if (inCore) {
			return false;
		}
		int modeI = tw.GetRawMode(T_INDEX);
		int modeO = tw.GetRawMode(T_OURS);
		// Index entry has to match ours to be considered clean
		bool isDirty = NonTree(modeI) && !(modeO == modeI && tw.IdEqual(T_INDEX, T_OURS));
		if (isDirty) {
			failingPaths.Put(tw.GetPathString(), ResolveMerger.MergeFailureReason.DIRTY_INDEX);
		}
		return isDirty;
	}

	private bool IsWorktreeDirty(WorkingTreeIterator work, DirCacheEntry ourDce) {
		if (work == null) {
			return false;
		}
		int modeF = tw.GetRawMode(T_FILE);
		int modeO = tw.GetRawMode(T_OURS);
		// Worktree entry has to match ours to be considered clean
		bool isDirty;
		if (ourDce != null) {
			isDirty = work.IsModified(ourDce, true, reader);
		}
		else {
			isDirty = work.IsModeDifferent(modeO);
			if (!isDirty && NonTree(modeF)) {
				isDirty = !tw.IdEqual(T_FILE, T_OURS);
			}
		}
		// Ignore existing empty directories
		if (isDirty && modeF == FileMode.TYPE_TREE && modeO == FileMode.TYPE_MISSING) {
			isDirty = false;
		}
		if (isDirty) {
			failingPaths.Put(tw.GetPathString(), ResolveMerger.MergeFailureReason.DIRTY_WORKTREE);
		}
		return isDirty;
	}

	/*
	 * Updates the index after a content merge has happened. If no conflict has
	 * occurred this includes persisting the merged content to the object
	 * database. In case of conflicts this method takes care to write the
	 * correct stages to the index.
	 *
	 * @param base
	 *            used to parse base tree
	 * @param ours
	 *            used to parse ours tree
	 * @param theirs
	 *            used to parse theirs tree
	 * @param result
	 *            merge result
	 * @param attributes
	 *            the file's attributes
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void UpdateIndex(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs, MergeResult result, Attributes attributes) {
		TemporaryBuffer rawMerged = null;
		try {
			rawMerged = DoMerge(result);
			File mergedFile = inCore ? null : WriteMergedFile(rawMerged, attributes);
			if (result.ContainsConflicts()) {
				// A conflict occurred, the file will contain conflict markers
				// the index will be populated with the three stages and the
				// workdir (if used) contains the halfway merged content.
				AddConflict(@base, ours, theirs);
				mergeResults.Put(tw.GetPathString(), result);
				return;
			}
			// No conflict occurred, the file will contain fully merged content.
			// The index will be populated with the new merged version.
			Instant lastModified = mergedFile == null ? null : NonNullRepo().GetFS().LastModifiedInstant(mergedFile);
			// Set the mode for the new content. Fall back to REGULAR_FILE if
			// we can't merge modes of OURS and THEIRS.
			int newMode = MergeFileModes(tw.GetRawMode(0), tw.GetRawMode(1), tw.GetRawMode(2));
			FileMode mode = newMode == FileMode.MISSING.GetBits() ? FileMode.REGULAR_FILE : FileMode.FromBits(newMode);
			workTreeUpdater.InsertToIndex(rawMerged.OpenInputStream(), tw.GetPathString().GetBytes(StandardCharsets.UTF_8), mode, DirCacheEntry.STAGE_0, lastModified, (int)rawMerged.Length(), attributes.Get(Constants.ATTR_MERGE));
		}
		finally {
			if (rawMerged != null) {
				rawMerged.Destroy();
			}
		}
	}

	/*
	 * Writes merged file content to the working tree.
	 *
	 * @param rawMerged
	 *            the raw merged content
	 * @param attributes
	 *            the files .gitattributes entries
	 * @return the working tree file to which the merged content was written.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private File WriteMergedFile(TemporaryBuffer rawMerged, Attributes attributes) {
		File workTree = NonNullRepo().GetWorkTree();
		string gitPath = tw.GetPathString();
		File of = new File(workTree, gitPath);
		CoreConfig.EolStreamType eol = workTreeUpdater.DetectCheckoutStreamType(attributes);
		workTreeUpdater.UpdateFileWithContent(new DirCacheCheckout.StreamSupplierLambda(() => rawMerged.OpenInputStream()), eol, tw.GetSmudgeCommand(attributes), gitPath);
		return of;
	}

	private TemporaryBuffer DoMerge(MergeResult result) {
		TemporaryBuffer.LocalFile buf = new TemporaryBuffer.LocalFile(db != null ? NonNullRepo().GetDirectory() : null, workTreeUpdater.GetInCoreFileSizeLimit());
		bool success = false;
		try {
			using (OutputStream @out = mergeBufferLimiter.WrapOutputStream(buf))
			{
				switch (conflictStyle.Ordinal()) {
				case 0 /* MERGE */:
					(new MergeFormatter()).FormatMerge(@out, result, Arrays.AsList<string>(commitNames), StandardCharsets.UTF_8);
					break;
				case 1 /* DIFF3 */:
					(new MergeFormatter()).FormatMergeDiff3(@out, result, Arrays.AsList<string>(commitNames), StandardCharsets.UTF_8);
					break;
				}
			}
			success = true;
		}
		finally {
			if (!success) {
				buf.Destroy();
			}
		}
		return buf;
	}

	/*
	 * Try to merge filemodes. If only ours or theirs have changed the mode
	 * (compared to base) we choose that one. If ours and theirs have equal
	 * modes return that one. If also that is not the case the modes are not
	 * mergeable. Return {@link FileMode#MISSING} int that case.
	 *
	 * @param modeB
	 *            filemode found in BASE
	 * @param modeO
	 *            filemode found in OURS
	 * @param modeT
	 *            filemode found in THEIRS
	 *
	 * @return the merged filemode or {@link FileMode#MISSING} in case of a
	 *         conflict
	 */
	private int MergeFileModes(int modeB, int modeO, int modeT) {
		if (modeO == modeT) {
			return modeO;
		}
		if (modeB == modeO) {
			// Base equal to Ours -> chooses Theirs if that is not missing
			return (modeT == FileMode.MISSING.GetBits()) ? modeO : modeT;
		}
		if (modeB == modeT) {
			// Base equal to Theirs -> chooses Ours if that is not missing
			return (modeO == FileMode.MISSING.GetBits()) ? modeT : modeO;
		}
		return FileMode.MISSING.GetBits();
	}

	private RawText GetRawText(ObjectId id, Attributes attributes) {
		if (id.Equals(ObjectId.ZeroId())) {
			return new RawText(new byte[] {  });
		}
		ObjectLoader loader = LfsFactory.GetInstance().ApplySmudgeFilter(GetRepository(), reader.Open(id, Constants.OBJ_BLOB), attributes.Get(Constants.ATTR_MERGE));
		int threshold = PackConfig.DEFAULT_BIG_FILE_THRESHOLD;
		return RawText.Load(loader, threshold);
	}

	private static bool NonTree(int mode) {
		return mode != 0 && !FileMode.TREE.Equals(mode);
	}

	private static bool IsGitLink(int mode) {
		return FileMode.GITLINK.Equals(mode);
	}

	public override ObjectId GetResultTreeId() {
		return (resultTree == null) ? null : resultTree.ToObjectId();
	}

	/*
	 * Set the names of the commits as they would appear in conflict markers
	 *
	 * @param commitNames
	 *            the names of the commits as they would appear in conflict
	 *            markers
	 */
	public virtual void SetCommitNames(string[] commitNames) {
		this.commitNames = commitNames;
	}

	/*
	 * Get the names of the commits as they would appear in conflict markers.
	 *
	 * @return the names of the commits as they would appear in conflict
	 *         markers.
	 */
	public virtual string[] GetCommitNames() {
		return commitNames;
	}

	/*
	 * Get the paths with conflicts. This is a subset of the files listed by
	 * {@link #getModifiedFiles()}
	 *
	 * @return the paths with conflicts. This is a subset of the files listed by
	 *         {@link #getModifiedFiles()}
	 */
	public virtual List<string> GetUnmergedPaths() {
		return unmergedPaths;
	}

	/*
	 * Get the paths of files which have been modified by this merge.
	 *
	 * @return the paths of files which have been modified by this merge. A file
	 *         will be modified if a content-merge works on this path or if the
	 *         merge algorithm decides to take the theirs-version. This is a
	 *         superset of the files listed by {@link #getUnmergedPaths()}.
	 */
	public virtual List<string> GetModifiedFiles() {
		return workTreeUpdater != null ? workTreeUpdater.GetModifiedFiles() : modifiedFiles;
	}

	/*
	 * Get a map which maps the paths of files which have to be checked out
	 * because the merge created new fully-merged content for this file into the
	 * index.
	 *
	 * @return a map which maps the paths of files which have to be checked out
	 *         because the merge created new fully-merged content for this file
	 *         into the index. This means: the merge wrote a new stage 0 entry
	 *         for this path.
	 */
	public virtual Map<string, DirCacheEntry> GetToBeCheckedOut() {
		return workTreeUpdater.GetToBeCheckedOut();
	}

	/*
	 * Get the mergeResults
	 *
	 * @return the mergeResults
	 */
	public virtual Map<string, MergeResult> GetMergeResults() {
		return mergeResults;
	}

	/*
	 * Get list of paths causing this merge to fail (not stopped because of a
	 * conflict).
	 *
	 * @return lists paths causing this merge to fail (not stopped because of a
	 *         conflict). <code>null</code> is returned if this merge didn't
	 *         fail.
	 */
	public virtual Map<string, ResolveMerger.MergeFailureReason> GetFailingPaths() {
		return failingPaths.IsEmpty() ? null : failingPaths;
	}

	/*
	 * Returns whether this merge failed (i.e. not stopped because of a
	 * conflict)
	 *
	 * @return <code>true</code> if a failure occurred, <code>false</code>
	 *         otherwise
	 */
	public virtual bool Failed() {
		return !failingPaths.IsEmpty();
	}

	/*
	 * Sets the DirCache which shall be used by this merger. If the DirCache is
	 * not set explicitly and if this merger doesn't work in-core, this merger
	 * will implicitly get and lock a default DirCache. If the DirCache is
	 * explicitly set the caller is responsible to lock it in advance. Finally
	 * the merger will call {@link org.eclipse.jgit.dircache.DirCache#commit()}
	 * which requires that the DirCache is locked. If the {@link #mergeImpl()}
	 * returns without throwing an exception the lock will be released. In case
	 * of exceptions the caller is responsible to release the lock.
	 *
	 * @param dc
	 *            the DirCache to set
	 */
	public virtual void SetDirCache(DirCache dc) {
		this.dircache = dc;
	}

	/*
	 * Sets the WorkingTreeIterator to be used by this merger. If no
	 * WorkingTreeIterator is set this merger will ignore the working tree and
	 * fail if a content merge is necessary.
	 * <p>
	 * TODO: enhance WorkingTreeIterator to support write operations. Then this
	 * merger will be able to merge with a different working tree abstraction.
	 *
	 * @param workingTreeIterator
	 *            the workingTreeIt to set
	 */
	public virtual void SetWorkingTreeIterator(WorkingTreeIterator workingTreeIterator) {
		this.workingTreeIterator = workingTreeIterator;
	}

	/*
	 * Sets the {@link AttributesNodeProvider} to be used by this merger.
	 *
	 * @param attributesNodeProvider
	 *            the attributeNodeProvider to set
	 * @since 6.10.1
	 */
	public virtual void SetAttributesNodeProvider(AttributesNodeProvider attributesNodeProvider) {
		this.attributesNodeProvider = attributesNodeProvider;
	}

	/*
	 * The resolve conflict way of three way merging
	 *
	 * @param baseTree
	 *            a {@link org.eclipse.jgit.treewalk.AbstractTreeIterator}
	 *            object.
	 * @param headTree
	 *            a {@link org.eclipse.jgit.revwalk.RevTree} object.
	 * @param mergeTree
	 *            a {@link org.eclipse.jgit.revwalk.RevTree} object.
	 * @param ignoreConflicts
	 *            Controls what to do in case a content-merge is done and a
	 *            conflict is detected. The default setting for this should be
	 *            <code>false</code>. In this case the working tree file is
	 *            filled with new content (containing conflict markers) and the
	 *            index is filled with multiple stages containing BASE, OURS and
	 *            THEIRS content. Having such non-0 stages is the sign to git
	 *            tools that there are still conflicts for that path.
	 *            <p>
	 *            If <code>true</code> is specified the behavior is different.
	 *            In case a conflict is detected the working tree file is again
	 *            filled with new content (containing conflict markers). But
	 *            also stage 0 of the index is filled with that content. No
	 *            other stages are filled. Means: there is no conflict on that
	 *            path but the new content (including conflict markers) is
	 *            stored as successful merge result. This is needed in the
	 *            context of {@link org.eclipse.jgit.merge.RecursiveMerger}
	 *            where when determining merge bases we don't want to deal with
	 *            content-merge conflicts.
	 * @return whether the trees merged cleanly
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.5
	 */
	protected internal virtual bool MergeTrees(AbstractTreeIterator baseTree, RevTree headTree, RevTree mergeTree, bool ignoreConflicts) {
		try {
			workTreeUpdater = inCore ? ResolveMerger.WorkTreeUpdater.CreateInCoreWorkTreeUpdater(db, dircache, GetObjectInserter()) : ResolveMerger.WorkTreeUpdater.CreateWorkTreeUpdater(db, dircache);
			dircache = workTreeUpdater.GetLockedDirCache();
			tw = new NameConflictTreeWalk(db, reader);
			if (attributesNodeProvider != null) {
				tw.SetAttributesNodeProvider(attributesNodeProvider);
			}
			tw.AddTree(baseTree);
			tw.SetHead(tw.AddTree(headTree));
			tw.AddTree(mergeTree);
			DirCacheBuildIterator buildIt = workTreeUpdater.CreateDirCacheBuildIterator();
			int dciPos = tw.AddTree(buildIt);
			if (workingTreeIterator != null) {
				tw.AddTree(workingTreeIterator);
				workingTreeIterator.SetDirCacheIterator(tw, dciPos);
			}
			else {
				tw.SetFilter(TreeFilter.ANY_DIFF);
			}
			try {
				if (!MergeTreeWalk(tw, ignoreConflicts)) {
					return false;
				}
				workTreeUpdater.WriteWorkTreeChanges(true);
			}
			catch (System.IO.IOException e) {
				try {
					workTreeUpdater.RevertModifiedFiles();
				}
				catch (System.IO.IOException revertError) {
					e.AddSuppressed(revertError);
				}
				throw e;
			}
			if (GetUnmergedPaths().IsEmpty() && !Failed()) {
				ResolveMerger.WorkTreeUpdater.Result result = workTreeUpdater.WriteIndexChanges();
				resultTree = result.GetTreeId();
				modifiedFiles = result.GetModifiedFiles();
				foreach (string f in result.GetFailedToDelete()) {
					failingPaths.Put(f, ResolveMerger.MergeFailureReason.COULD_NOT_DELETE);
				}
				return result.GetFailedToDelete().IsEmpty();
			}
			resultTree = null;
			return false;
		}
		finally {
			if (modifiedFiles.IsEmpty()) {
				modifiedFiles = workTreeUpdater.GetModifiedFiles();
			}
			workTreeUpdater.Close();
			workTreeUpdater = null;
		}
	}

	/*
	 * Process the given TreeWalk's entries.
	 *
	 * @param treeWalk
	 *            The walk to iterate over.
	 * @param ignoreConflicts
	 *            see
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#mergeTrees(AbstractTreeIterator, RevTree, RevTree, boolean)}
	 * @return Whether the trees merged cleanly.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.5
	 */
	protected internal virtual bool MergeTreeWalk(TreeWalk treeWalk, bool ignoreConflicts) {
		bool hasWorkingTreeIterator = tw.GetTreeCount() > T_FILE;
		bool hasAttributeNodeProvider = treeWalk.GetAttributesNodeProvider() != null;
		MergeAttributes attributes = hasAttributeNodeProvider ? new ResolveMerger.CurrentTreeWalkEntryMergeAttributes(treeWalk) : MergeAttributes.NO_ATTRIBUTES;
		while (treeWalk.Next()) {
			if (!ProcessEntry(treeWalk.GetTree<CanonicalTreeParser>(T_BASE, typeof(CanonicalTreeParser)), treeWalk.GetTree<CanonicalTreeParser>(T_OURS, typeof(CanonicalTreeParser)), treeWalk.GetTree<CanonicalTreeParser>(T_THEIRS, typeof(CanonicalTreeParser)), treeWalk.GetTree<DirCacheBuildIterator>(T_INDEX, typeof(DirCacheBuildIterator)), hasWorkingTreeIterator ? treeWalk.GetTree<WorkingTreeIterator>(T_FILE, typeof(WorkingTreeIterator)) : null, ignoreConflicts, attributes)) {
				workTreeUpdater.RevertModifiedFiles();
				return false;
			}
			if (treeWalk.IsSubtree() && enterSubtree) {
				treeWalk.EnterSubtree();
			}
		}
		return true;
	}

	// Uses the caching mechanism in TreeWalk.getAttributes() to retrieve the
	// Attributes of the current path only when requested. When the TreeWalk
	// advances to the next entry, the mapping of tree index -> cached
	// attributes is also cleared
	internal sealed class CurrentTreeWalkEntryMergeAttributes : MergeAttributes {
		internal readonly TreeWalk walk;

		public CurrentTreeWalkEntryMergeAttributes(TreeWalk treeWalk) {
			walk = treeWalk;
		}

		public Attributes Base() {
			return walk.GetAttributes(T_BASE);
		}

		public Attributes Ours() {
			return walk.GetAttributes(T_OURS);
		}

		public Attributes Theirs() {
			return walk.GetAttributes(T_THEIRS);
		}
	}
}
