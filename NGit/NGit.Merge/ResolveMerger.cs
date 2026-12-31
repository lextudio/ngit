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
using IAttributesNodeProvider = NGit.Attributes.IAttributesNodeProvider;
using IndexWriteException = NGit.Errors.IndexWriteException;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using MergeCommand = NGit.Api.MergeCommand;
using NameConflictTreeWalk = NGit.Treewalk.NameConflictTreeWalk;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using RawText = NGit.Diff.RawText;
using RawTextComparator = NGit.Diff.RawTextComparator;
using RevTree = NGit.Revwalk.RevTree;
using Sequence = NGit.Diff.Sequence;
using SubmoduleConflict = NGit.Submodule.SubmoduleConflict;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/// <summary>A three-way merger performing a content-merge if necessary</summary>
public class ResolveMerger : ThreeWayMerger {
	/// <summary>Handles work tree updates on both the checkout and the index.</summary>
	/// <remarks>
	/// You should use a single instance for all of your file changes. In case of
	/// an error, make sure your instance is released, and initiate a new one if
	/// necessary.
	/// </remarks>
	protected internal class WorkTreeUpdater : Closeable {
		/// <summary>The result of writing the index changes.</summary>
		public class Result {
			internal readonly List<string> modifiedFiles = new ArrayList<string>();

			internal readonly List<string> failedToDelete = new ArrayList<string>();

			internal ObjectId treeId = null;

			/// <summary>Get modified tree id if any</summary>
			/// <value>Modified tree ID if any, or null otherwise.</value>
			public virtual ObjectId TreeId => treeId;

			/// <summary>Get path of files that couldn't be deleted</summary>
			/// <value>Files that couldn't be deleted.</value>
			public virtual List<string> FailedToDelete => failedToDelete;

			/// <summary>Get path of modified files</summary>
			/// <value>Files modified during this operation.</value>
			public virtual List<string> ModifiedFiles => modifiedFiles;
		}

		internal ResolveMerger.WorkTreeUpdater.Result result = new ResolveMerger.WorkTreeUpdater.Result();

		/// <summary>The repository this handler operates on.</summary>
		internal readonly global::NGit.Repository repo;

		/// <summary>
		/// Set to true if this operation should work in-memory. The repo's
		/// dircache and workingtree are not touched by this method. Eventually
		/// needed files are created as temporary files and a new empty,
		/// in-memory dircache will be used instead the repo's one. Often used
		/// for bare repos where the repo doesn't even have a workingtree and
		/// dircache.
		/// </summary>
		internal readonly bool inCore;

		internal readonly global::NGit.ObjectInserter inserter;

		internal readonly ObjectReader reader;

		internal DirCache dirCache;

		internal bool implicitDirCache = false;

		/// <summary>Builder to update the dir cache during this operation.</summary>
		internal DirCacheBuilder builder;

		/// <summary>
		/// The <see cref="WorkingTreeOptions"/> are needed to determine line endings
		/// for affected files.
		/// </summary>
		internal WorkingTreeOptions workingTreeOptions;

		/// <summary>
		/// The size limit (bytes) which controls a file to be stored in
		/// <c>Heap</c> or <c>LocalFile</c> during the operation.
		/// </summary>
		internal int inCoreFileSizeLimit;

		/// <summary>
		/// If the operation has nothing to do for a file but check it out at the
		/// end of the operation, it can be added here.
		/// </summary>
		internal readonly Map<string, DirCacheEntry> toBeCheckedOut = new HashMap<string, DirCacheEntry>();

		/// <summary>
		/// Files in this list will be deleted from the local copy at the end of
		/// the operation.
		/// </summary>
		internal readonly TreeMap<string, File> toBeDeleted = new TreeMap<string, File>();

		/// <summary>Keeps <see cref="DirCacheCheckout.CheckoutMetadata"/> for <c>checkout()</c>.</summary>
		internal Map<string, DirCacheCheckout.CheckoutMetadata> checkoutMetadataByPath;

		/// <summary>
		/// Keeps <see cref="DirCacheCheckout.CheckoutMetadata"/> for <see cref="ResolveMerger.WorkTreeUpdater.RevertModifiedFiles"/>.
		/// </summary>
		internal Map<string, DirCacheCheckout.CheckoutMetadata> cleanupMetadataByPath;

		/// <summary>Whether the changes were successfully written.</summary>
		internal bool indexChangesWritten;

		/// <summary>
		/// <see cref="global::NGit.Dircache.Checkout"/> to use for actually checking out files if
		/// <c>inCore</c> is <c>false</c>.
		/// </summary>
		internal global::NGit.Dircache.Checkout checkout;

		/// <param name="repo">the <see cref="global::NGit.Repository"/>.</param>
		/// <param name="dirCache">
		/// if set, use the provided dir cache. Otherwise, use the
		///            default repository one
		/// </param>
		internal WorkTreeUpdater(global::NGit.Repository repo, DirCache dirCache) {
			this.repo = repo;
			this.dirCache = dirCache;
			this.inCore = false;
			this.inserter = repo.NewObjectInserter();
			this.reader = inserter.NewReader();
			Config config = repo.GetConfig();
			this.workingTreeOptions = config.Get<WorkingTreeOptions>(WorkingTreeOptions.Key);
			this.inCoreFileSizeLimit = GetInCoreFileSizeLimit(config);
			this.checkoutMetadataByPath = new HashMap<string, DirCacheCheckout.CheckoutMetadata>();
			this.cleanupMetadataByPath = new HashMap<string, DirCacheCheckout.CheckoutMetadata>();
			this.checkout = new global::NGit.Dircache.Checkout(NonNullRepo(), workingTreeOptions);
		}

		/// <param name="repo">the <see cref="global::NGit.Repository"/>.</param>
		/// <param name="dirCache">
		/// if set, use the provided dir cache. Otherwise, creates a
		///            new one
		/// </param>
		/// <param name="oi">to use for writing the modified objects with.</param>
		internal WorkTreeUpdater(global::NGit.Repository repo, DirCache dirCache, global::NGit.ObjectInserter oi) {
			this.repo = repo;
			this.dirCache = dirCache;
			this.inserter = oi;
			this.inCore = true;
			this.reader = oi.NewReader();
			if (repo != null) {
				this.inCoreFileSizeLimit = GetInCoreFileSizeLimit(repo.GetConfig());
			}
		}

		/// <summary>Creates a new <see cref="ResolveMerger.WorkTreeUpdater"/> for the given repository.</summary>
		/// <param name="repo">the <see cref="global::NGit.Repository"/>.</param>
		/// <param name="dirCache">
		/// if set, use the provided dir cache. Otherwise, use the
		///            default repository one
		/// </param>
		/// <returns>the <see cref="ResolveMerger.WorkTreeUpdater"/>.</returns>
		public static ResolveMerger.WorkTreeUpdater CreateWorkTreeUpdater(global::NGit.Repository repo, DirCache dirCache) {
			return new ResolveMerger.WorkTreeUpdater(repo, dirCache);
		}

		/// <summary>Creates a new <see cref="ResolveMerger.WorkTreeUpdater"/> that works in memory only.</summary>
		/// <param name="repo">the <see cref="global::NGit.Repository"/>.</param>
		/// <param name="dirCache">
		/// if set, use the provided dir cache. Otherwise, creates a
		///            new one
		/// </param>
		/// <param name="oi">to use for writing the modified objects with.</param>
		/// <returns>the <see cref="ResolveMerger.WorkTreeUpdater"/></returns>
		public static ResolveMerger.WorkTreeUpdater CreateInCoreWorkTreeUpdater(global::NGit.Repository repo, DirCache dirCache, global::NGit.ObjectInserter oi) {
			return new ResolveMerger.WorkTreeUpdater(repo, dirCache, oi);
		}

		internal static int GetInCoreFileSizeLimit(Config config) {
			return config.GetInt(ConfigConstants.ConfigMergeSection, ConfigConstants.ConfigKeyInCoreLimit, 10 << 20);
		}

		/// <summary>Gets the size limit for in-core files in this config.</summary>
		/// <value>the size</value>
		public virtual int InCoreFileSizeLimit => inCoreFileSizeLimit;

		/// <summary>Gets dir cache for the repo. Locked if not inCore.</summary>
		/// <value>the result dir cache</value>
		/// <exception cref="System.IO.IOException">is case the dir cache cannot be read</exception>
		public virtual DirCache LockedDirCache {
			get {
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
		}

		/// <summary>
		/// Creates a <see cref="DirCacheBuildIterator"/> for the builder of this
		/// <see cref="ResolveMerger.WorkTreeUpdater"/>.
		/// </summary>
		/// <returns>the <see cref="DirCacheBuildIterator"/></returns>
		public virtual DirCacheBuildIterator CreateDirCacheBuildIterator() {
			return new DirCacheBuildIterator(builder);
		}

		/// <summary>Writes the changes to the working tree (but not to the index).</summary>
		/// <param name="shouldCheckoutTheirs">before committing the changes</param>
		/// <exception cref="System.IO.IOException">if any of the writes fail</exception>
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

		/// <summary>Writes the changes to the index.</summary>
		/// <returns>the <see cref="ResolveMerger.WorkTreeUpdater.Result"/> of the operation.</returns>
		/// <exception cref="System.IO.IOException">if any of the writes fail</exception>
		public virtual ResolveMerger.WorkTreeUpdater.Result WriteIndexChanges() {
			result.treeId = LockedDirCache.WriteTree(inserter);
			indexChangesWritten = true;
			return result;
		}

		/// <summary>
		/// Adds a <see cref="DirCacheEntry"/> for direct checkout and remembers its
		/// <see cref="DirCacheCheckout.CheckoutMetadata"/>.
		/// </summary>
		/// <param name="path">of the entry</param>
		/// <param name="entry">to add</param>
		/// <param name="cleanupStreamType">to use for the cleanup metadata</param>
		/// <param name="cleanupSmudgeCommand">to use for the cleanup metadata</param>
		/// <param name="checkoutStreamType">to use for the checkout metadata</param>
		/// <param name="checkoutSmudgeCommand">to use for the checkout metadata</param>
		public virtual void AddToCheckout(string path, DirCacheEntry entry, CoreConfig.EolStreamType cleanupStreamType, string cleanupSmudgeCommand, CoreConfig.EolStreamType checkoutStreamType, string checkoutSmudgeCommand) {
			if (entry != null) {
				// In some cases, we just want to add the metadata.
				toBeCheckedOut.Put(path, entry);
			}
			AddCheckoutMetadata(cleanupMetadataByPath, path, cleanupStreamType, cleanupSmudgeCommand);
			AddCheckoutMetadata(checkoutMetadataByPath, path, checkoutStreamType, checkoutSmudgeCommand);
		}

		/// <summary>
		/// Gets a map which maps the paths of files which have to be checked out
		/// because the operation created new fully-merged content for this file
		/// into the index.
		/// </summary>
		/// <value>the map</value>
		/// <remarks>This means: the operation wrote a new stage 0 entry for this path.</remarks>
		public virtual Map<string, DirCacheEntry> ToBeCheckedOut => toBeCheckedOut;

		/// <summary>Remembers the given file to be deleted.</summary>
		/// <param name="path">of the file to be deleted</param>
		/// <param name="file">to be deleted</param>
		/// <param name="streamType">to use for cleanup metadata</param>
		/// <param name="smudgeCommand">to use for cleanup metadata</param>
		/// <remarks>
		/// Note the actual deletion is only done in
		/// <see cref="ResolveMerger.WorkTreeUpdater.WriteWorkTreeChanges"/>.
		/// </remarks>
		public virtual void DeleteFile(string path, File file, CoreConfig.EolStreamType streamType, string smudgeCommand) {
			toBeDeleted.Put(path, file);
			if (file != null && file.IsFile()) {
				AddCheckoutMetadata(cleanupMetadataByPath, path, streamType, smudgeCommand);
			}
		}

		/// <summary>
		/// Remembers the <see cref="DirCacheCheckout.CheckoutMetadata"/> for the given path; it may be
		/// needed in <c>checkout()</c> or in <see cref="ResolveMerger.WorkTreeUpdater.RevertModifiedFiles"/>.
		/// </summary>
		/// <param name="map">to add the metadata to</param>
		/// <param name="path">of the current node</param>
		/// <param name="streamType">to use for the metadata</param>
		/// <param name="smudgeCommand">to use for the metadata</param>
		internal void AddCheckoutMetadata(Map<string, DirCacheCheckout.CheckoutMetadata> map, string path, CoreConfig.EolStreamType streamType, string smudgeCommand) {
			if (inCore || map == null) {
				return;
			}
			map.Put(path, new DirCacheCheckout.CheckoutMetadata(streamType, smudgeCommand));
		}

		/// <summary>Detects if CRLF conversion has been configured.</summary>
		/// <param name="attributes">of the file for which the type is to be detected</param>
		/// <returns>the detected type</returns>
		/// <remarks>See <see cref="EolStreamTypeUtil.DetectStreamType"/> for more info.</remarks>
		public virtual CoreConfig.EolStreamType DetectCheckoutStreamType(Attributes attributes) {
			if (inCore) {
				return null;
			}
			return EolStreamTypeUtil.DetectStreamType(TreeWalk.OperationType.CheckoutOp, workingTreeOptions, attributes);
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

		/// <summary>Marks the given path as modified in the operation.</summary>
		/// <param name="path">to mark as modified</param>
		public virtual void MarkAsModified(string path) {
			result.modifiedFiles.Add(path);
		}

		/// <summary>Gets the list of files which were modified in this operation.</summary>
		/// <value>the list</value>
		public virtual List<string> ModifiedFiles => result.modifiedFiles;

		internal void Checkout() {
			foreach (Map.Entry<string, DirCacheEntry> entry in toBeCheckedOut.EntrySet()) {
				DirCacheEntry dirCacheEntry = entry.GetValue();
				string gitPath = entry.GetKey();
				if (dirCacheEntry.FileMode == FileMode.Gitlink) {
					checkout.CheckoutGitlink(dirCacheEntry, gitPath);
				}
				else {
					checkout.DoCheckout(dirCacheEntry, checkoutMetadataByPath.Get(gitPath), reader, gitPath);
					result.modifiedFiles.Add(gitPath);
				}
			}
		}

		/// <summary>
		/// Reverts any uncommitted changes in the worktree. We know that for all
		/// modified or deleted files the old content was in the old index and
		/// the index contained only stage 0. In case of inCore operation just
		/// clear the history of modified files.
		/// </summary>
		/// <exception cref="System.IO.IOException">in case the cleaning up failed</exception>
		public virtual void RevertModifiedFiles() {
			if (inCore) {
				result.modifiedFiles.Clear();
				return;
			}
			if (indexChangesWritten || (result.modifiedFiles.IsEmpty() && toBeDeleted.IsEmpty())) {
				return;
			}
			global::NGit.Dircache.Checkout revertCheckout = new global::NGit.Dircache.Checkout(NonNullRepo(), workingTreeOptions, CheckoutLimits.Unlimited);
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

		/// <summary>Updates the file in the checkout with the given content.</summary>
		/// <param name="inputStream">the content to be updated</param>
		/// <param name="streamType">for parsing the content</param>
		/// <param name="smudgeCommand">for formatting the content</param>
		/// <param name="path">of the file to be updated, relative to the working tree</param>
		/// <exception cref="System.IO.IOException">if the file cannot be updated</exception>
		public virtual void UpdateFileWithContent(DirCacheCheckout.IStreamSupplier inputStream, CoreConfig.EolStreamType streamType, string smudgeCommand, string path) {
			if (inCore) {
				return;
			}
			checkout.DoCheckout(inputStream, new DirCacheCheckout.CheckoutMetadata(streamType, smudgeCommand), path);
		}

		/// <summary>Updates the file in the checkout with the given content.</summary>
		/// <param name="inputStream">the content to be updated</param>
		/// <param name="streamType">for parsing the content</param>
		/// <param name="smudgeCommand">for formatting the content</param>
		/// <param name="path">of the file to be updated</param>
		/// <param name="file">
		/// ignored; the target file is resolved from <c>path</c>
		///            under the repository working tree
		/// </param>
		/// <exception cref="System.IO.IOException">if the file cannot be updated</exception>
		/// <remarks>
		/// Deprecated. use
		///             <see cref="ResolveMerger.WorkTreeUpdater.UpdateFileWithContent"/>
		///             instead
		/// </remarks>
		public virtual void UpdateFileWithContent(DirCacheCheckout.IStreamSupplier inputStream, CoreConfig.EolStreamType streamType, string smudgeCommand, string path, File file) {
			UpdateFileWithContent(inputStream, streamType, smudgeCommand, path);
		}

		/// <summary>
		/// Creates a path with the given content, and adds it to the specified
		/// stage to the index builder.
		/// </summary>
		/// <param name="input">the content to be updated</param>
		/// <param name="path">of the file to be updated</param>
		/// <param name="fileMode">of the modified file</param>
		/// <param name="entryStage">of the new entry</param>
		/// <param name="lastModified">instant of the modified file</param>
		/// <param name="len">of the content</param>
		/// <param name="lfsAttribute">for checking for LFS enablement</param>
		/// <returns>the entry which was added to the index</returns>
		/// <exception cref="System.IO.IOException">if inserting the content fails</exception>
		public virtual DirCacheEntry InsertToIndex(InputStream input, byte[] path, FileMode fileMode, int entryStage, Instant lastModified, int len, Attribute lfsAttribute) {
			return AddExistingToIndex(InsertResult(input, lfsAttribute, len), path, fileMode, entryStage, lastModified, len);
		}

		/// <summary>Adds a path with the specified stage to the index builder.</summary>
		/// <param name="objectId">of the existing object to add</param>
		/// <param name="path">of the modified file</param>
		/// <param name="fileMode">of the modified file</param>
		/// <param name="entryStage">of the new entry</param>
		/// <param name="lastModified">instant of the modified file</param>
		/// <param name="len">of the modified file content</param>
		/// <returns>the entry which was added to the index</returns>
		public virtual DirCacheEntry AddExistingToIndex(ObjectId objectId, byte[] path, FileMode fileMode, int entryStage, Instant lastModified, int len) {
			DirCacheEntry dce = new DirCacheEntry(path, entryStage);
			dce.FileMode = fileMode;
			if (lastModified != null) {
				dce.SetLastModified(lastModified);
			}
			dce.Length = inCore ? 0 : len;
			dce.SetObjectId(objectId);
			builder.Add(dce);
			return dce;
		}

		internal ObjectId InsertResult(InputStream input, Attribute lfsAttribute, long length) {
			using (LfsFactory.LfsInputStream @is = LfsFactory.GetInstance().ApplyCleanFilter(repo, input, length, lfsAttribute))
			{
				return inserter.Insert(Constants.ObjBlob, @is.Length, @is);
			}
		}

		/// <summary>
		/// Gets the non-null repository instance of this
		/// <see cref="ResolveMerger.WorkTreeUpdater"/>.
		/// </summary>
		/// <returns>non-null repository instance</returns>
		/// <exception cref="System.NullReferenceException">if the handler was constructed without a repository.</exception>
		internal global::NGit.Repository NonNullRepo() {
			return Objects.RequireNonNull<global::NGit.Repository>(repo, new SupplierLambda<string>(() => JGitText.Get().repositoryIsRequired));
		}
	}

	/// <summary>
	/// If the merge fails (means: not stopped because of unresolved conflicts)
	/// this enum is used to explain why it failed
	/// </summary>
	public class MergeFailureReason : Sharpen.Enum {
		/// <summary>the merge failed because of a dirty index</summary>
		[Sharpen.JavaName("DIRTY_INDEX")] public static readonly MergeFailureReason DirtyIndex = (MergeFailureReason)new MergeFailureReason().Init("DIRTY_INDEX", 0);

		/// <summary>the merge failed because of a dirty workingtree</summary>
		[Sharpen.JavaName("DIRTY_WORKTREE")] public static readonly MergeFailureReason DirtyWorktree = (MergeFailureReason)new MergeFailureReason().Init("DIRTY_WORKTREE", 1);

		/// <summary>the merge failed because of a file could not be deleted</summary>
		[Sharpen.JavaName("COULD_NOT_DELETE")] public static readonly MergeFailureReason CouldNotDelete = (MergeFailureReason)new MergeFailureReason().Init("COULD_NOT_DELETE", 2);

		private static readonly MergeFailureReason[] values_ = { DirtyIndex, DirtyWorktree, CouldNotDelete };

		public static MergeFailureReason[] Values() {
			return (MergeFailureReason[])values_.Clone();
		}

		public static MergeFailureReason ValueOf(string name) {
			return (MergeFailureReason)Sharpen.Enum.ValueOf(typeof(MergeFailureReason), name);
		}
	}

	/// <summary>The tree walk which we'll iterate over to merge entries.</summary>
	protected internal NameConflictTreeWalk tw;

	/// <summary>string versions of a list of commit SHA1s</summary>
	protected internal string[] commitNames;

	/// <summary>Index of the base tree within the <see cref="ResolveMerger.tw">tree walk</see>.</summary>
	[Sharpen.JavaName("T_BASE")] protected internal const int TBase = 0;

	/// <summary>Index of our tree in withthe <see cref="ResolveMerger.tw">tree walk</see>.</summary>
	[Sharpen.JavaName("T_OURS")] protected internal const int TOurs = 1;

	/// <summary>Index of their tree within the <see cref="ResolveMerger.tw">tree walk</see>.</summary>
	[Sharpen.JavaName("T_THEIRS")] protected internal const int TTheirs = 2;

	/// <summary>Index of the index tree within the <see cref="ResolveMerger.tw">tree walk</see>.</summary>
	[Sharpen.JavaName("T_INDEX")] protected internal const int TIndex = 3;

	/// <summary>Index of the working directory tree within the <see cref="ResolveMerger.tw">tree walk</see>.</summary>
	[Sharpen.JavaName("T_FILE")] protected internal const int TFile = 4;

	/// <summary>Handler for repository I/O actions.</summary>
	protected internal ResolveMerger.WorkTreeUpdater workTreeUpdater;

	/// <summary>merge result as tree</summary>
	protected internal ObjectId resultTree;

	/// <summary>
	/// Files modified during this operation. Note this list is only updated after a successful write.
	/// </summary>
	protected internal List<string> modifiedFiles = new ArrayList<string>();

	/// <summary>
	/// Paths that could not be merged by this merger because of an unsolvable
	/// conflict.
	/// </summary>
	protected internal List<string> unmergedPaths = new ArrayList<string>();

	/// <summary>
	/// Low-level textual merge results. Will be passed on to the callers in case
	/// of conflicts.
	/// </summary>
	protected internal Map<string, MergeResult> mergeResults = new HashMap<string, MergeResult>();

	/// <summary>Paths for which the merge failed altogether.</summary>
	protected internal Map<string, ResolveMerger.MergeFailureReason> failingPaths = new HashMap<string, ResolveMerger.MergeFailureReason>();

	/// <summary>
	/// Updated as we merge entries of the tree walk. Tells us whether we should
	/// recurse into the entry if it is a subtree.
	/// </summary>
	protected internal bool enterSubtree;

	/// <summary>
	/// Set to true if this merge should work in-memory. The repos dircache and
	/// workingtree are not touched by this method. Eventually needed files are
	/// created as temporary files and a new empty, in-memory dircache will be
	/// used instead the repo's one. Often used for bare repos where the repo
	/// doesn't even have a workingtree and dircache.
	/// </summary>
	protected internal bool inCore;

	/// <summary>Directory cache</summary>
	protected internal DirCache dircache;

	/// <summary>
	/// The iterator to access the working tree. If set to <c>null</c> this
	/// merger will not touch the working tree.
	/// </summary>
	protected internal WorkingTreeIterator workingTreeIterator;

	/// <summary>our merge algorithm</summary>
	protected internal MergeAlgorithm mergeAlgorithm;

	private MergeCommand.ConflictStyle conflictStyle;

	private readonly CheckoutLimiter mergeBufferLimiter;

	/// <summary>
	/// The <see cref="global::NGit.Merge.ContentMergeStrategy"/> to use for "resolve" and "recursive"
	/// merges.
	/// </summary>
	private global::NGit.Merge.ContentMergeStrategy contentStrategy = global::NGit.Merge.ContentMergeStrategy.Conflict;

	/// <summary>The <see cref="IAttributesNodeProvider"/> to use while merging trees.</summary>
	protected internal IAttributesNodeProvider attributesNodeProvider;

	private static MergeAlgorithm GetMergeAlgorithm(Config config) {
		DiffAlgorithm.SupportedAlgorithm diffAlg = config.GetEnum<DiffAlgorithm.SupportedAlgorithm>(ConfigConstants.ConfigDiffSection, null, ConfigConstants.ConfigKeyAlgorithm, DiffAlgorithm.SupportedAlgorithm.Histogram);
		return new MergeAlgorithm(DiffAlgorithm.GetAlgorithm(diffAlg));
	}

	private static string[] DefaultCommitNames() {
		return new string[] { "BASE", "OURS", "THEIRS" };
		//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
	}

	/// <summary>Constructor for ResolveMerger.</summary>
	/// <param name="local">the <see cref="global::NGit.Repository"/>.</param>
	/// <param name="inCore">a boolean.</param>
	protected internal ResolveMerger(global::NGit.Repository local, bool inCore) : base(local) {
		Config config = local.GetConfig();
		mergeAlgorithm = GetMergeAlgorithm(config);
		conflictStyle = GetConflictStyle(config);
		commitNames = DefaultCommitNames();
		this.inCore = inCore;
		mergeBufferLimiter = CheckoutLimiter.Create(local.CheckoutLimits);
	}

	/// <summary>Constructor for ResolveMerger.</summary>
	/// <param name="local">the <see cref="global::NGit.Repository"/>.</param>
	protected internal ResolveMerger(global::NGit.Repository local) : this(local, false) {
	}

	/// <summary>Constructor for ResolveMerger.</summary>
	/// <param name="inserter">an <see cref="global::NGit.ObjectInserter"/> object.</param>
	/// <param name="config">the repository configuration</param>
	protected internal ResolveMerger(global::NGit.ObjectInserter inserter, Config config) : base(inserter) {
		mergeAlgorithm = GetMergeAlgorithm(config);
		conflictStyle = GetConflictStyle(config);
		commitNames = DefaultCommitNames();
		inCore = true;
		mergeBufferLimiter = CheckoutLimiter.Create(CheckoutLimits.Unlimited);
	}

	/// <summary>Retrieves the content merge strategy for content conflicts.</summary>
	/// <value>the <see cref="global::NGit.Merge.ContentMergeStrategy"/> in effect</value>
	public virtual global::NGit.Merge.ContentMergeStrategy ContentMergeStrategy {
		get {
			return contentStrategy;
		}
		set {
			contentStrategy = value == null ? global::NGit.Merge.ContentMergeStrategy.Conflict : value;
		}
	}

	/// <summary>Sets the conflict style to be used when formatting merge conflicts.</summary>
	/// <param name="conflictStyle">a <see cref="MergeCommand.ConflictStyle"/></param>
	public virtual void SetConflictStyle(MergeCommand.ConflictStyle conflictStyle) {
		this.conflictStyle = conflictStyle;
	}

	private MergeCommand.ConflictStyle GetConflictStyle(Config config) {
		return config.GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyConflictstyle, MergeCommand.ConflictStyle.Merge);
	}

	protected internal override bool MergeImpl() {
		return MergeTrees(MergeBase(), sourceTrees[0], sourceTrees[1], false);
	}

	/// <summary>adds a new path with the specified stage to the index builder</summary>
	/// <param name="path">the new path</param>
	/// <param name="p">canonical tree parser</param>
	/// <param name="stage">the stage</param>
	/// <param name="lastModified">lastModified attribute of the file</param>
	/// <param name="len">file length</param>
	/// <returns>the entry which was added to the index</returns>
	private DirCacheEntry Add(byte[] path, CanonicalTreeParser p, int stage, Instant lastModified, long len) {
		if (p != null && !p.EntryFileMode.Equals(FileMode.Tree)) {
			return workTreeUpdater.AddExistingToIndex(p.GetEntryObjectId(), path, p.EntryFileMode, stage, lastModified, (int)len);
		}
		return null;
	}

	/// <summary>
	/// Adds the conflict stages for the current path of <see cref="ResolveMerger.tw"/> to the index
	/// builder and returns the "theirs" stage; if present.
	/// </summary>
	/// <param name="base">of the conflict</param>
	/// <param name="ours">of the conflict</param>
	/// <param name="theirs">of the conflict</param>
	/// <returns>the <see cref="DirCacheEntry"/> for the "theirs" stage, or <c>null</c></returns>
	private DirCacheEntry AddConflict(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs) {
		Add(tw.RawPath, @base, DirCacheEntry.Stage1, Instant.EPOCH, 0);
		Add(tw.RawPath, ours, DirCacheEntry.Stage2, Instant.EPOCH, 0);
		return Add(tw.RawPath, theirs, DirCacheEntry.Stage3, Instant.EPOCH, 0);
	}

	/// <summary>
	/// adds a entry to the index builder which is a copy of the specified
	/// DirCacheEntry
	/// </summary>
	/// <param name="e">the entry which should be copied</param>
	/// <returns>the entry which was added to the index</returns>
	private DirCacheEntry Keep(DirCacheEntry e) {
		return workTreeUpdater.AddExistingToIndex(e.ObjectId, e.RawPath, e.FileMode, e.Stage, e.LastModifiedInstant, e.Length);
	}

	/// <summary>
	/// Adds a <see cref="DirCacheEntry"/> for direct checkout and remembers its
	/// <see cref="DirCacheCheckout.CheckoutMetadata"/>.
	/// </summary>
	/// <param name="path">of the entry</param>
	/// <param name="entry">to add</param>
	/// <param name="attributes">
	/// the <see cref="Attributes"/> of the trees. Must not be retained
	///            outside of the scope of the method invocation
	/// </param>
	/// <exception cref="System.IO.IOException">if the <see cref="DirCacheCheckout.CheckoutMetadata"/> cannot be determined</exception>
	protected internal virtual void AddToCheckout(string path, DirCacheEntry entry, IMergeAttributes attributes) {
		CoreConfig.EolStreamType cleanupStreamType = workTreeUpdater.DetectCheckoutStreamType(attributes.Ours());
		string cleanupSmudgeCommand = tw.GetSmudgeCommand(attributes.Ours());
		CoreConfig.EolStreamType checkoutStreamType = workTreeUpdater.DetectCheckoutStreamType(attributes.Theirs());
		string checkoutSmudgeCommand = tw.GetSmudgeCommand(attributes.Theirs());
		workTreeUpdater.AddToCheckout(path, entry, cleanupStreamType, cleanupSmudgeCommand, checkoutStreamType, checkoutSmudgeCommand);
	}

	/// <summary>
	/// Remember a path for deletion, and remember its <see cref="DirCacheCheckout.CheckoutMetadata"/>
	/// in case it has to be restored in the cleanUp.
	/// </summary>
	/// <param name="path">of the entry</param>
	/// <param name="isFile">whether it is a file</param>
	/// <param name="attributes">to use for determining the <see cref="DirCacheCheckout.CheckoutMetadata"/></param>
	/// <exception cref="System.IO.IOException">if the <see cref="DirCacheCheckout.CheckoutMetadata"/> cannot be determined</exception>
	protected internal virtual void AddDeletion(string path, bool isFile, Attributes attributes) {
		if (db == null || NonNullRepo().IsBare || !isFile) {
			return;
		}
		File file = new File(NonNullRepo().WorkTree, path);
		CoreConfig.EolStreamType streamType = workTreeUpdater.DetectCheckoutStreamType(attributes);
		string smudgeCommand = tw.GetSmudgeCommand(attributes);
		workTreeUpdater.DeleteFile(path, file, streamType, smudgeCommand);
	}

	/// <summary>
	/// Processes one path and tries to merge taking git attributes in account.
	/// This method will do all trivial (not content) merges and will also detect
	/// if a merge will fail. The merge will fail when one of the following is
	/// true
	/// </summary>
	/// <param name="base">the common base for ours and theirs</param>
	/// <param name="ours">
	/// the ours side of the merge. When merging a branch into the
	///            HEAD ours will point to HEAD
	/// </param>
	/// <param name="theirs">
	/// the theirs side of the merge. When merging a branch into the
	///            current HEAD theirs will point to the branch which is merged
	///            into HEAD.
	/// </param>
	/// <param name="index">the index entry</param>
	/// <param name="work">the file in the working tree</param>
	/// <param name="ignoreConflicts">
	/// see
	///            <see cref="ResolveMerger.MergeTrees"/>
	/// </param>
	/// <param name="attributes">
	/// the <see cref="Attributes"/> for the three trees. Must not be
	///            retained outside of the scope of the method invocation
	/// </param>
	/// <returns>
	/// <c>false</c> if the merge will fail because the index entry
	///         didn't match ours or the working-dir file was dirty and a
	///         conflict occurred
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>the index entry does not match the entry in ours. When merging one
	/// branch into the current HEAD, ours will point to HEAD and theirs will
	/// point to the other branch. It is assumed that the index matches the HEAD
	/// because it will only not match HEAD if it was populated before the merge
	/// operation. But the merge commit should not accidentally contain
	/// modifications done before the merge. Check the <see href="http://www.kernel.org/pub/software/scm/git/docs/git-read-tree.html#_3_way_merge">git read-tree</see> documentation for further explanations.</description></item>
	/// <item><description>A conflict was detected and the working-tree file is dirty. When a
	/// conflict is detected the content-merge algorithm will try to write a
	/// merged version into the working-tree. If the file is dirty we would
	/// override unsaved data.</description></item>
	/// </list>
	/// </remarks>
	protected internal virtual bool ProcessEntry(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs, DirCacheBuildIterator index, WorkingTreeIterator work, bool ignoreConflicts, IMergeAttributes attributes) {
		enterSubtree = true;
		int modeO = tw.GetRawMode(TOurs);
		int modeT = tw.GetRawMode(TTheirs);
		int modeB = tw.GetRawMode(TBase);
		bool gitLinkMerging = IsGitLink(modeO) || IsGitLink(modeT) || IsGitLink(modeB);
		if (modeO == 0 && modeT == 0 && modeB == 0) {
			// File is either untracked or new, staged but uncommitted
			return true;
		}
		if (IsIndexDirty) {
			return false;
		}
		DirCacheEntry ourDce = null;
		if (index == null || index.DirCacheEntry == null) {
			// create a fake DCE, but only if ours is valid. ours is kept only
			// in case it is valid, so a null ourDce is ok in all other cases.
			if (NonTree(modeO)) {
				ourDce = new DirCacheEntry(tw.RawPath);
				ourDce.SetObjectId(tw.GetObjectId(TOurs));
				ourDce.FileMode = tw.GetFileMode(TOurs);
			}
		}
		else {
			ourDce = index.DirCacheEntry;
		}
		if (NonTree(modeO) && NonTree(modeT) && tw.IdEqual(TOurs, TTheirs)) {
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
			if (newMode != FileMode.Missing.Bits) {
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
					DirCacheEntry e = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
					AddToCheckout(tw.PathString, e, attributes);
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
				unmergedPaths.Add(tw.PathString);
				mergeResults.Put(tw.PathString, new MergeResult(Collections.EmptyList<Sequence>()));
			}
			return true;
		}
		if (modeB == modeT && tw.IdEqual(TBase, TTheirs)) {
			// THEIRS was not changed compared to BASE. All changes must be in
			// OURS. OURS is chosen. We can keep the existing entry.
			if (ourDce != null) {
				Keep(ourDce);
			}
			// no checkout needed!
			return true;
		}
		if (modeB == modeO && tw.IdEqual(TBase, TOurs)) {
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
				DirCacheEntry e = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
				if (e != null) {
					AddToCheckout(tw.PathString, e, attributes);
				}
				return true;
			}
			// we want THEIRS ... but THEIRS contains a folder or the
			// deletion of the path. Delete what's in the working tree,
			// which we know to be clean.
			if (tw.TreeCount > TFile && tw.GetRawMode(TFile) == 0) {
				// Not present in working tree, so nothing to delete
				return true;
			}
			if (modeT != 0 && modeT == modeB) {
				// Base, ours, and theirs all contain a folder: don't delete
				return true;
			}
			AddDeletion(tw.PathString, NonTree(modeO), attributes.Ours());
			return true;
		}
		if (tw.IsSubtree) {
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
					Add(tw.RawPath, @base, DirCacheEntry.Stage1, Instant.EPOCH, 0);
				}
				if (NonTree(modeO)) {
					Add(tw.RawPath, ours, DirCacheEntry.Stage2, Instant.EPOCH, 0);
				}
				if (NonTree(modeT)) {
					Add(tw.RawPath, theirs, DirCacheEntry.Stage3, Instant.EPOCH, 0);
				}
				unmergedPaths.Add(tw.PathString);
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
				Add(tw.RawPath, ours, DirCacheEntry.Stage0, Instant.EPOCH, 0);
				return true;
			}
			else if (gitLinkMerging) {
				AddConflict(@base, ours, theirs);
				MergeResult result = CreateGitLinksMergeResult(@base, ours, theirs);
				result.SetContainsConflicts(true);
				mergeResults.Put(tw.PathString, result);
				unmergedPaths.Add(tw.PathString);
				return true;
			}
			else if (!attributes.Ours().CanBeContentMerged()) {
				// File marked as binary
				switch (ContentMergeStrategy.Ordinal()) {
				case 1 /* OURS */:
					Keep(ourDce);
					return true;
				case 2 /* THEIRS */:
					DirCacheEntry theirEntry = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
					AddToCheckout(tw.PathString, theirEntry, attributes);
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
				string currentPath = tw.PathString;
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
			bool hasSymlink = FileMode.Symlink.Equals(modeO) || FileMode.Symlink.Equals(modeT);
			string currentPath_1 = tw.PathString;
			// if the path is not a symlink in ours and theirs
			if (!hasSymlink) {
				try {
					result_1 = ContentMerge(@base, ours, theirs, attributes, ContentMergeStrategy);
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
			switch (ContentMergeStrategy.Ordinal()) {
			case 1 /* OURS */:
				Keep(ourDce);
				return true;
			case 2 /* THEIRS */:
				DirCacheEntry e = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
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
					if (((modeT & FileMode.TypeMask) == FileMode.TypeFile)) {
						DirCacheEntry e = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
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
					if (((modeT & FileMode.TypeMask) == FileMode.TypeFile) && e != null) {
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
			if (((modeO != 0 && !tw.IdEqual(TBase, TOurs)) || (modeT != 0 && !tw.IdEqual(TBase, TTheirs)))) {
				if (gitLinkMerging && ignoreConflicts) {
					Add(tw.RawPath, ours, DirCacheEntry.Stage0, Instant.EPOCH, 0);
				}
				else if (gitLinkMerging) {
					AddConflict(@base, ours, theirs);
					MergeResult result = CreateGitLinksMergeResult(@base, ours, theirs);
					result.SetContainsConflicts(true);
					mergeResults.Put(tw.PathString, result);
					unmergedPaths.Add(tw.PathString);
				}
				else {
					bool isSymLink = ((modeO | modeT) & FileMode.TypeMask) == FileMode.TypeSymlink;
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
							result = ContentMerge(@base, ours, theirs, attributes, global::NGit.Merge.ContentMergeStrategy.Conflict);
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
								DirCacheEntry e = Add(tw.RawPath, theirs, DirCacheEntry.Stage0, Instant.EPOCH, 0);
								if (e != null) {
									AddToCheckout(tw.PathString, e, attributes);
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
								AddToCheckout(tw.PathString, e, attributes);
							}
						}
						unmergedPaths.Add(tw.PathString);
						// generate a MergeResult for the deleted file
						mergeResults.Put(tw.PathString, result);
					}
				}
			}
		}
		return true;
	}

	private static MergeResult CreateGitLinksMergeResult(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs) {
		return new MergeResult(Collections.ListOf<Sequence>(Arrays.AsList<SubmoduleConflict>(new SubmoduleConflict(@base == null ? null : @base.GetEntryObjectId()), new SubmoduleConflict(ours == null ? null : ours.GetEntryObjectId()), new SubmoduleConflict(theirs == null ? null : theirs.GetEntryObjectId()))));
	}

	/// <summary>
	/// Does the content merge. The three texts base, ours and theirs are
	/// specified with <see cref="CanonicalTreeParser"/>. If any of the parsers is
	/// specified as <c>null</c> then an empty text will be used instead.
	/// </summary>
	/// <param name="base">used to parse base tree</param>
	/// <param name="ours">used to parse ours tree</param>
	/// <param name="theirs">used to parse theirs tree</param>
	/// <param name="attributes">
	/// attributes for the different stages. Must not be retained
	///            outside of the scope of the method invocation
	/// </param>
	/// <param name="strategy">merge strategy</param>
	/// <returns>the result of the content merge</returns>
	/// <exception cref="BinaryBlobException">if any of the blobs looks like a binary blob</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private MergeResult ContentMerge(CanonicalTreeParser @base, CanonicalTreeParser ours, CanonicalTreeParser theirs, IMergeAttributes attributes, global::NGit.Merge.ContentMergeStrategy strategy) {
		// TW: The attributes here are used to determine the LFS smudge filter.
		// Is doing a content merge on LFS items really a good idea??
		RawText baseText = @base == null ? RawText.EmptyText : GetRawText(@base.GetEntryObjectId(), attributes.Base());
		RawText ourText = ours == null ? RawText.EmptyText : GetRawText(ours.GetEntryObjectId(), attributes.Ours());
		RawText theirsText = theirs == null ? RawText.EmptyText : GetRawText(theirs.GetEntryObjectId(), attributes.Theirs());
		mergeAlgorithm.ContentMergeStrategy = GetAttributesContentMergeStrategy(attributes.Ours(), strategy);
		return mergeAlgorithm.Merge<RawText>(RawTextComparator.Default, baseText, ourText, theirsText);
	}

	private global::NGit.Merge.ContentMergeStrategy GetAttributesContentMergeStrategy(Attributes attributes, global::NGit.Merge.ContentMergeStrategy strategy) {
		Attribute attr = attributes.Get(Constants.AttrMerge);
		if (attr != null) {
			string attrValue = attr.Value;
			if (attrValue != null && attrValue.Equals(Constants.AttrBuiltinUnionMergeDriver)) {
				return global::NGit.Merge.ContentMergeStrategy.Union;
			}
		}
		return strategy;
	}

	private bool IsIndexDirty {
		get {
			if (inCore) {
				return false;
			}
			int modeI = tw.GetRawMode(TIndex);
			int modeO = tw.GetRawMode(TOurs);
			// Index entry has to match ours to be considered clean
			bool isDirty = NonTree(modeI) && !(modeO == modeI && tw.IdEqual(TIndex, TOurs));
			if (isDirty) {
				failingPaths.Put(tw.PathString, ResolveMerger.MergeFailureReason.DirtyIndex);
			}
			return isDirty;
		}
	}

	private bool IsWorktreeDirty(WorkingTreeIterator work, DirCacheEntry ourDce) {
		if (work == null) {
			return false;
		}
		int modeF = tw.GetRawMode(TFile);
		int modeO = tw.GetRawMode(TOurs);
		// Worktree entry has to match ours to be considered clean
		bool isDirty;
		if (ourDce != null) {
			isDirty = work.IsModified(ourDce, true, reader);
		}
		else {
			isDirty = work.IsModeDifferent(modeO);
			if (!isDirty && NonTree(modeF)) {
				isDirty = !tw.IdEqual(TFile, TOurs);
			}
		}
		// Ignore existing empty directories
		if (isDirty && modeF == FileMode.TypeTree && modeO == FileMode.TypeMissing) {
			isDirty = false;
		}
		if (isDirty) {
			failingPaths.Put(tw.PathString, ResolveMerger.MergeFailureReason.DirtyWorktree);
		}
		return isDirty;
	}

	/// <summary>
	/// Updates the index after a content merge has happened. If no conflict has
	/// occurred this includes persisting the merged content to the object
	/// database. In case of conflicts this method takes care to write the
	/// correct stages to the index.
	/// </summary>
	/// <param name="base">used to parse base tree</param>
	/// <param name="ours">used to parse ours tree</param>
	/// <param name="theirs">used to parse theirs tree</param>
	/// <param name="result">merge result</param>
	/// <param name="attributes">the file's attributes</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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
				mergeResults.Put(tw.PathString, result);
				return;
			}
			// No conflict occurred, the file will contain fully merged content.
			// The index will be populated with the new merged version.
			Instant lastModified = mergedFile == null ? null : NonNullRepo().FS.LastModifiedInstant(mergedFile);
			// Set the mode for the new content. Fall back to REGULAR_FILE if
			// we can't merge modes of OURS and THEIRS.
			int newMode = MergeFileModes(tw.GetRawMode(0), tw.GetRawMode(1), tw.GetRawMode(2));
			FileMode mode = newMode == FileMode.Missing.Bits ? FileMode.RegularFile : FileMode.FromBits(newMode);
			workTreeUpdater.InsertToIndex(rawMerged.OpenInputStream(), tw.PathString.GetBytes(StandardCharsets.UTF_8), mode, DirCacheEntry.Stage0, lastModified, (int)rawMerged.Length(), attributes.Get(Constants.AttrMerge));
		}
		finally {
			if (rawMerged != null) {
				rawMerged.Destroy();
			}
		}
	}

	/// <summary>Writes merged file content to the working tree.</summary>
	/// <param name="rawMerged">the raw merged content</param>
	/// <param name="attributes">the files .gitattributes entries</param>
	/// <returns>the working tree file to which the merged content was written.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private File WriteMergedFile(TemporaryBuffer rawMerged, Attributes attributes) {
		File workTree = NonNullRepo().WorkTree;
		string gitPath = tw.PathString;
		File of = new File(workTree, gitPath);
		CoreConfig.EolStreamType eol = workTreeUpdater.DetectCheckoutStreamType(attributes);
		workTreeUpdater.UpdateFileWithContent(new DirCacheCheckout.StreamSupplierLambda(() => rawMerged.OpenInputStream()), eol, tw.GetSmudgeCommand(attributes), gitPath);
		return of;
	}

	private TemporaryBuffer DoMerge(MergeResult result) {
		TemporaryBuffer.LocalFile buf = new TemporaryBuffer.LocalFile(db != null ? NonNullRepo().Directory : null, workTreeUpdater.InCoreFileSizeLimit);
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

	/// <summary>
	/// Try to merge filemodes. If only ours or theirs have changed the mode
	/// (compared to base) we choose that one. If ours and theirs have equal
	/// modes return that one. If also that is not the case the modes are not
	/// mergeable. Return <see cref="FileMode.Missing"/> int that case.
	/// </summary>
	/// <param name="modeB">filemode found in BASE</param>
	/// <param name="modeO">filemode found in OURS</param>
	/// <param name="modeT">filemode found in THEIRS</param>
	/// <returns>
	/// the merged filemode or <see cref="FileMode.Missing"/> in case of a
	///         conflict
	/// </returns>
	private int MergeFileModes(int modeB, int modeO, int modeT) {
		if (modeO == modeT) {
			return modeO;
		}
		if (modeB == modeO) {
			// Base equal to Ours -> chooses Theirs if that is not missing
			return (modeT == FileMode.Missing.Bits) ? modeO : modeT;
		}
		if (modeB == modeT) {
			// Base equal to Theirs -> chooses Ours if that is not missing
			return (modeO == FileMode.Missing.Bits) ? modeT : modeO;
		}
		return FileMode.Missing.Bits;
	}

	private RawText GetRawText(ObjectId id, Attributes attributes) {
		if (id.Equals(ObjectId.ZeroId())) {
			return new RawText(new byte[] {  });
		}
		ObjectLoader loader = LfsFactory.GetInstance().ApplySmudgeFilter(Repository, reader.Open(id, Constants.ObjBlob), attributes.Get(Constants.AttrMerge));
		int threshold = PackConfig.DefaultBigFileThreshold;
		return RawText.Load(loader, threshold);
	}

	private static bool NonTree(int mode) {
		return mode != 0 && !FileMode.Tree.Equals(mode);
	}

	private static bool IsGitLink(int mode) {
		return FileMode.Gitlink.Equals(mode);
	}

	public override ObjectId ResultTreeId => (resultTree == null) ? null : resultTree.ToObjectId();

	/// <summary>Get the names of the commits as they would appear in conflict markers.</summary>
	/// <value>
	/// the names of the commits as they would appear in conflict
	///         markers.
	/// </value>
	public virtual string[] CommitNames {
		get {
			return commitNames;
		}
		set {
			this.commitNames = value;
		}
	}

	/// <summary>
	/// Get the paths with conflicts. This is a subset of the files listed by
	/// <see cref="ResolveMerger.ModifiedFiles"/>
	/// </summary>
	/// <value>
	/// the paths with conflicts. This is a subset of the files listed by
	///         <see cref="ResolveMerger.ModifiedFiles"/>
	/// </value>
	public virtual List<string> UnmergedPaths => unmergedPaths;

	/// <summary>Get the paths of files which have been modified by this merge.</summary>
	/// <value>
	/// the paths of files which have been modified by this merge. A file
	///         will be modified if a content-merge works on this path or if the
	///         merge algorithm decides to take the theirs-version. This is a
	///         superset of the files listed by <see cref="ResolveMerger.UnmergedPaths"/>.
	/// </value>
	public virtual List<string> ModifiedFiles => workTreeUpdater != null ? workTreeUpdater.ModifiedFiles : modifiedFiles;

	/// <summary>
	/// Get a map which maps the paths of files which have to be checked out
	/// because the merge created new fully-merged content for this file into the
	/// index.
	/// </summary>
	/// <value>
	/// a map which maps the paths of files which have to be checked out
	///         because the merge created new fully-merged content for this file
	///         into the index. This means: the merge wrote a new stage 0 entry
	///         for this path.
	/// </value>
	public virtual Map<string, DirCacheEntry> ToBeCheckedOut => workTreeUpdater.ToBeCheckedOut;

	/// <summary>Get the mergeResults</summary>
	/// <value>the mergeResults</value>
	public virtual Map<string, MergeResult> MergeResults => mergeResults;

	/// <summary>
	/// Get list of paths causing this merge to fail (not stopped because of a
	/// conflict).
	/// </summary>
	/// <returns>
	/// lists paths causing this merge to fail (not stopped because of a
	///         conflict). <c>null</c> is returned if this merge didn't
	///         fail.
	/// </returns>
	public virtual Map<string, ResolveMerger.MergeFailureReason> GetFailingPaths() {
		return failingPaths.IsEmpty() ? null : failingPaths;
	}

	/// <summary>
	/// Returns whether this merge failed (i.e. not stopped because of a
	/// conflict)
	/// </summary>
	/// <returns>
	/// <c>true</c> if a failure occurred, <c>false</c>
	///         otherwise
	/// </returns>
	public virtual bool Failed() {
		return !failingPaths.IsEmpty();
	}

	/// <summary>
	/// Sets the DirCache which shall be used by this merger. If the DirCache is
	/// not set explicitly and if this merger doesn't work in-core, this merger
	/// will implicitly get and lock a default DirCache. If the DirCache is
	/// explicitly set the caller is responsible to lock it in advance. Finally
	/// the merger will call <see cref="DirCache.Commit"/>
	/// which requires that the DirCache is locked. If the <see cref="ResolveMerger.MergeImpl"/>
	/// returns without throwing an exception the lock will be released. In case
	/// of exceptions the caller is responsible to release the lock.
	/// </summary>
	/// <param name="dc">the DirCache to set</param>
	public virtual void SetDirCache(DirCache dc) {
		this.dircache = dc;
	}

	/// <summary>
	/// Sets the WorkingTreeIterator to be used by this merger. If no
	/// WorkingTreeIterator is set this merger will ignore the working tree and
	/// fail if a content merge is necessary.
	/// </summary>
	/// <param name="workingTreeIterator">the workingTreeIt to set</param>
	/// <remarks>
	/// TODO: enhance WorkingTreeIterator to support write operations. Then this
	/// merger will be able to merge with a different working tree abstraction.
	/// </remarks>
	public virtual void SetWorkingTreeIterator(WorkingTreeIterator workingTreeIterator) {
		this.workingTreeIterator = workingTreeIterator;
	}

	/// <summary>Sets the <see cref="IAttributesNodeProvider"/> to be used by this merger.</summary>
	/// <param name="attributesNodeProvider">the attributeNodeProvider to set</param>
	public virtual void SetAttributesNodeProvider(IAttributesNodeProvider attributesNodeProvider) {
		this.attributesNodeProvider = attributesNodeProvider;
	}

	/// <summary>The resolve conflict way of three way merging</summary>
	/// <param name="baseTree">
	/// a <see cref="AbstractTreeIterator"/>
	///            object.
	/// </param>
	/// <param name="headTree">a <see cref="RevTree"/> object.</param>
	/// <param name="mergeTree">a <see cref="RevTree"/> object.</param>
	/// <param name="ignoreConflicts">
	/// Controls what to do in case a content-merge is done and a
	///            conflict is detected. The default setting for this should be
	///            <c>false</c>. In this case the working tree file is
	///            filled with new content (containing conflict markers) and the
	///            index is filled with multiple stages containing BASE, OURS and
	///            THEIRS content. Having such non-0 stages is the sign to git
	///            tools that there are still conflicts for that path.
	///            <para>
	///            If <c>true</c> is specified the behavior is different.
	///            In case a conflict is detected the working tree file is again
	///            filled with new content (containing conflict markers). But
	///            also stage 0 of the index is filled with that content. No
	///            other stages are filled. Means: there is no conflict on that
	///            path but the new content (including conflict markers) is
	///            stored as successful merge result. This is needed in the
	///            context of <see cref="RecursiveMerger"/>
	///            where when determining merge bases we don't want to deal with
	///            content-merge conflicts.</para>
	/// </param>
	/// <returns>whether the trees merged cleanly</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual bool MergeTrees(AbstractTreeIterator baseTree, RevTree headTree, RevTree mergeTree, bool ignoreConflicts) {
		try {
			workTreeUpdater = inCore ? ResolveMerger.WorkTreeUpdater.CreateInCoreWorkTreeUpdater(db, dircache, ObjectInserter) : ResolveMerger.WorkTreeUpdater.CreateWorkTreeUpdater(db, dircache);
			dircache = workTreeUpdater.LockedDirCache;
			tw = new NameConflictTreeWalk(db, reader);
			if (attributesNodeProvider != null) {
				tw.AttributesNodeProvider = attributesNodeProvider;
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
				tw.Filter = TreeFilter.AnyDiff;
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
			if (UnmergedPaths.IsEmpty() && !Failed()) {
				ResolveMerger.WorkTreeUpdater.Result result = workTreeUpdater.WriteIndexChanges();
				resultTree = result.TreeId;
				modifiedFiles = result.ModifiedFiles;
				foreach (string f in result.FailedToDelete) {
					failingPaths.Put(f, ResolveMerger.MergeFailureReason.CouldNotDelete);
				}
				return result.FailedToDelete.IsEmpty();
			}
			resultTree = null;
			return false;
		}
		finally {
			if (modifiedFiles.IsEmpty()) {
				modifiedFiles = workTreeUpdater.ModifiedFiles;
			}
			workTreeUpdater.Close();
			workTreeUpdater = null;
		}
	}

	/// <summary>Process the given TreeWalk's entries.</summary>
	/// <param name="treeWalk">The walk to iterate over.</param>
	/// <param name="ignoreConflicts">
	/// see
	///            <see cref="ResolveMerger.MergeTrees"/>
	/// </param>
	/// <returns>Whether the trees merged cleanly.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual bool MergeTreeWalk(TreeWalk treeWalk, bool ignoreConflicts) {
		bool hasWorkingTreeIterator = tw.TreeCount > TFile;
		bool hasAttributeNodeProvider = treeWalk.AttributesNodeProvider != null;
		IMergeAttributes attributes = hasAttributeNodeProvider ? new ResolveMerger.CurrentTreeWalkEntryMergeAttributes(treeWalk) : IMergeAttributes.NoAttributes;
		while (treeWalk.Next()) {
			if (!ProcessEntry(treeWalk.GetTree<CanonicalTreeParser>(TBase, typeof(CanonicalTreeParser)), treeWalk.GetTree<CanonicalTreeParser>(TOurs, typeof(CanonicalTreeParser)), treeWalk.GetTree<CanonicalTreeParser>(TTheirs, typeof(CanonicalTreeParser)), treeWalk.GetTree<DirCacheBuildIterator>(TIndex, typeof(DirCacheBuildIterator)), hasWorkingTreeIterator ? treeWalk.GetTree<WorkingTreeIterator>(TFile, typeof(WorkingTreeIterator)) : null, ignoreConflicts, attributes)) {
				workTreeUpdater.RevertModifiedFiles();
				return false;
			}
			if (treeWalk.IsSubtree && enterSubtree) {
				treeWalk.EnterSubtree();
			}
		}
		return true;
	}

	// Uses the caching mechanism in TreeWalk.getAttributes() to retrieve the
	// Attributes of the current path only when requested. When the TreeWalk
	// advances to the next entry, the mapping of tree index -> cached
	// attributes is also cleared
	internal sealed class CurrentTreeWalkEntryMergeAttributes : IMergeAttributes {
		internal readonly TreeWalk walk;

		public CurrentTreeWalkEntryMergeAttributes(TreeWalk treeWalk) {
			walk = treeWalk;
		}

		public Attributes Base() {
			return walk.GetAttributes(TBase);
		}

		public Attributes Ours() {
			return walk.GetAttributes(TOurs);
		}

		public Attributes Theirs() {
			return walk.GetAttributes(TTheirs);
		}
	}
}
