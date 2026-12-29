/*
 * Copyright (C) 2023, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Patch;

using Sharpen;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using Attribute = NGit.Attributes.Attribute;
using Attributes = NGit.Attributes.Attributes;
using BinaryDeltaInputStream = NGit.Util.Io.BinaryDeltaInputStream;
using BinaryHunkInputStream = NGit.Util.Io.BinaryHunkInputStream;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using DiffEntry = NGit.Diff.DiffEntry;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using FileModeCache = NGit.FileModeCache;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using FileUtils = NGit.Util.FileUtils;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using FilterFailedException = NGit.Api.Errors.FilterFailedException;
using IO = NGit.Util.IO;
using IndexWriteException = NGit.Errors.IndexWriteException;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using NotIgnoredFilter = NGit.Treewalk.Filter.NotIgnoredFilter;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RawParseUtils = NGit.Util.RawParseUtils;
using RawText = NGit.Diff.RawText;
using Repository = NGit.Repository;
using RevTree = NGit.Revwalk.RevTree;
using SHA1 = NGit.Util.Sha1.SHA1;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeOptions = NGit.Treewalk.WorkingTreeOptions;

/*
 * Applies a patch to files and the index.
 * <p>
 * After instantiating, applyPatch() should be called once.
 * </p>
 *
 * @since 6.4
 */
public class PatchApplier {
	private static readonly byte[] NO_EOL = "\\ No newline at end of file".GetBytes(StandardCharsets.US_ASCII);

	/*
	 * The tree before applying the patch. Only non-null for inCore operation.
	 */
	private readonly RevTree beforeTree;

	private readonly Repository repo;

	private readonly ObjectInserter inserter;

	private readonly ObjectReader reader;

	private readonly Charset charset;

	private WorkingTreeOptions workingTreeOptions;

	private int inCoreSizeLimit;

	private bool allowConflicts;

	/*
	 * @param repo
	 *            repository to apply the patch in
	 */
	public PatchApplier(Repository repo) {
		this.repo = repo;
		inserter = repo.NewObjectInserter();
		reader = inserter.NewReader();
		beforeTree = null;
		allowConflicts = false;
		charset = StandardCharsets.UTF_8;
		Config config = repo.GetConfig();
		workingTreeOptions = config.Get<WorkingTreeOptions>(WorkingTreeOptions.KEY);
		inCoreSizeLimit = config.GetInt(ConfigConstants.CONFIG_MERGE_SECTION, ConfigConstants.CONFIG_KEY_IN_CORE_LIMIT, 10 << 20);
	}

	/*
	 * @param repo
	 *            repository to apply the patch in
	 * @param beforeTree
	 *            ID of the tree to apply the patch in
	 * @param oi
	 *            to be used for modifying objects
	 */
	public PatchApplier(Repository repo, RevTree beforeTree, ObjectInserter oi) {
		this.repo = repo;
		this.beforeTree = beforeTree;
		inserter = oi;
		reader = oi.NewReader();
		allowConflicts = false;
		charset = StandardCharsets.UTF_8;
	}

	/*
	 * A wrapper for returning both the applied tree ID and the applied files
	 * list, as well as file specific errors.
	 *
	 * @since 6.3
	 */
	public class Result {
		/*
		 * A wrapper for a patch applying error that affects a given file.
		 *
		 * @since 6.6
		 */
		// TODO(ms): rename this class in next major release
		public class Error {
			internal readonly string msg;

			internal readonly string oldFileName;

			internal readonly HunkHeader hh;

			internal readonly bool isGitConflict;

			internal Error(string msg, string oldFileName, HunkHeader hh, bool isGitConflict) {
				this.msg = msg;
				this.oldFileName = oldFileName;
				this.hh = hh;
				this.isGitConflict = isGitConflict;
			}

			/*
			 * Signals if as part of encountering this error, conflict markers
			 * were added to the file.
			 *
			 * @return {@code true} if conflict markers were added for this
			 *         error.
			 *
			 * @since 6.10
			 */
			public virtual bool IsGitConflict() {
				return isGitConflict;
			}

			public override string ToString() {
				if (hh != null) {
					return MessageFormat.Format(JGitText.Get().patchApplyErrorWithHunk, oldFileName, hh, msg);
				}
				return MessageFormat.Format(JGitText.Get().patchApplyErrorWithoutHunk, oldFileName, msg);
			}

			public override bool Equals(object o) {
				if ((object)this == (object)o) {
					return true;
				}
				if (o == null || !(o is PatchApplier.Result.Error)) {
					return false;
				}
				PatchApplier.Result.Error error = (PatchApplier.Result.Error)o;
				return Objects.Equals(msg, error.msg) && Objects.Equals(oldFileName, error.oldFileName) && Objects.Equals(hh, error.hh) && isGitConflict == error.isGitConflict;
			}

			public override int GetHashCode() {
				return Objects.Hash(msg, oldFileName, hh, Boolean.ValueOf(isGitConflict));
			}
		}

		internal ObjectId treeId;

		internal List<string> paths;

		internal List<PatchApplier.Result.Error> errors = new ArrayList<PatchApplier.Result.Error>();

		/*
		 * Get modified paths
		 *
		 * @return List of modified paths.
		 */
		public virtual List<string> GetPaths() {
			return paths;
		}

		/*
		 * Get tree ID
		 *
		 * @return The applied tree ID.
		 */
		public virtual ObjectId GetTreeId() {
			return treeId;
		}

		/*
		 * Get errors
		 *
		 * @return Errors occurred while applying the patch.
		 *
		 * @since 6.6
		 */
		public virtual List<PatchApplier.Result.Error> GetErrors() {
			return errors;
		}

		internal void AddError(string msg, string oldFileName, HunkHeader hh) {
			errors.Add(new PatchApplier.Result.Error(msg, oldFileName, hh, false));
		}

		internal void AddErrorWithGitConflict(string msg, string oldFileName, HunkHeader hh) {
			errors.Add(new PatchApplier.Result.Error(msg, oldFileName, hh, true));
		}
	}

	/*
	 * Applies the given patch
	 *
	 * @param p
	 *            the patch to apply.
	 * @return the result of the patch
	 * @throws IOException
	 *             if an IO error occurred
	 * @since 6.6
	 */
	public virtual PatchApplier.Result ApplyPatch(Patch p) {
		PatchApplier.Result result = new PatchApplier.Result();
		DirCache dirCache = InCore() ? DirCache.Read(reader, beforeTree) : repo.LockDirCache();
		try {
			FileModeCache directoryCache = new FileModeCache(repo);
			DirCacheBuilder dirCacheBuilder = dirCache.Builder();
			Set<string> modifiedPaths = new HashSet<string>();
			foreach (FileHeader fh in p.GetFiles()) {
				DiffEntry.ChangeType type = fh.GetChangeType();
				File src = GetFile(fh.GetOldPath());
				File dest = GetFile(fh.GetNewPath());
				if (!VerifyExistence(fh, src, dest, result)) {
					continue;
				}
				switch (type.Ordinal()) {
				case 0 /* ADD */:
					{
						if (dest != null) {
							directoryCache.SafeCreateParentDirectory(fh.GetNewPath(), dest.GetParentFile(), false);
							FileUtils.CreateNewFile(dest);
						}
						Apply(fh.GetNewPath(), dirCache, dirCacheBuilder, dest, fh, result);
					}
					break;
				case 1 /* MODIFY */:
					{
						Apply(fh.GetOldPath(), dirCache, dirCacheBuilder, src, fh, result);
						break;
					}
				case 2 /* DELETE */:
					{
						if (!InCore()) {
							if (!src.Delete()) {
								throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotDeleteFile, src));
							}
						}
						break;
					}
				case 3 /* RENAME */:
					{
						if (!InCore()) {
							/*
							 * this is odd: we rename the file on the FS, but
							 * apply() will write a fresh stream anyway, which will
							 * overwrite if there were hunks in the patch.
							 */
							directoryCache.SafeCreateParentDirectory(fh.GetNewPath(), dest.GetParentFile(), false);
							FileUtils.Rename(src, dest, StandardCopyOption.ATOMIC_MOVE);
						}
						string pathWithOriginalContent = InCore() ? fh.GetOldPath() : fh.GetNewPath();
						Apply(pathWithOriginalContent, dirCache, dirCacheBuilder, dest, fh, result);
						break;
					}
				case 4 /* COPY */:
					{
						if (!InCore()) {
							directoryCache.SafeCreateParentDirectory(fh.GetNewPath(), dest.GetParentFile(), false);
							Files.Copy(src.ToPath(), dest.ToPath());
						}
						Apply(fh.GetOldPath(), dirCache, dirCacheBuilder, dest, fh, result);
						break;
					}
				}
				if (fh.GetChangeType() != DiffEntry.ChangeType.DELETE) {
					modifiedPaths.Add(fh.GetNewPath());
				}
				if (fh.GetChangeType() != DiffEntry.ChangeType.COPY && fh.GetChangeType() != DiffEntry.ChangeType.ADD) {
					modifiedPaths.Add(fh.GetOldPath());
				}
			}
			// We processed the patch. Now add things that weren't changed.
			for (int i = 0; i < dirCache.GetEntryCount(); i++) {
				DirCacheEntry dce = dirCache.GetEntry(i);
				if (!modifiedPaths.Contains(dce.GetPathString()) || dce.GetStage() != DirCacheEntry.STAGE_0) {
					dirCacheBuilder.Add(dce);
				}
			}
			if (InCore()) {
				dirCacheBuilder.Finish();
			}
			else if (!dirCacheBuilder.Commit()) {
				throw new IndexWriteException();
			}
			result.treeId = dirCache.WriteTree(inserter);
			result.paths = modifiedPaths.Stream().Sorted().Collect<List<string>, object>(Collectors.ToList<string>());
			return result;
		}
		finally {
			dirCache.Unlock();
		}
	}

	/*
	 * Sets up the {@link PatchApplier} to apply patches even if they conflict.
	 *
	 * @return the {@link PatchApplier} to apply any patches
	 * @since 6.10
	 */
	public virtual PatchApplier AllowConflicts() {
		allowConflicts = true;
		return this;
	}

	private File GetFile(string path) {
		return InCore() ? null : new File(repo.GetWorkTree(), path);
	}

	/* returns null if the path is not found. */
	private TreeWalk GetTreeWalkForFile(string path, DirCache cache) {
		if (InCore()) {
			// Only this branch may return null.
			// TODO: it would be nice if we could return a TreeWalk at EOF
			// iso. null.
			return TreeWalk.ForPath(repo, path, beforeTree);
		}
		TreeWalk walk = new TreeWalk(repo);
		// Use a TreeWalk with a DirCacheIterator to pick up the correct
		// clean/smudge filters.
		int cacheTreeIdx = walk.AddTree(new DirCacheIterator(cache));
		FileTreeIterator files = new FileTreeIterator(repo);
		if (FILE_TREE_INDEX != walk.AddTree(files)) {
			throw new System.InvalidOperationException();
		}
		walk.SetFilter(AndTreeFilter.Create(PathFilterGroup.CreateFromStrings(path), new NotIgnoredFilter(FILE_TREE_INDEX)));
		walk.SetOperationType(TreeWalk.OperationType.CHECKIN_OP);
		walk.SetRecursive(true);
		files.SetDirCacheIterator(walk, cacheTreeIdx);
		return walk;
	}

	private bool FileExists(string path, File f) {
		if (f != null) {
			return f.Exists();
		}
		return InCore() && TreeWalk.ForPath(repo, path, beforeTree) != null;
	}

	private bool VerifyExistence(FileHeader fh, File src, File dest, PatchApplier.Result result) {
		bool isValid = true;
		bool srcShouldExist = List.Of<DiffEntry.ChangeType>(DiffEntry.ChangeType.MODIFY, DiffEntry.ChangeType.DELETE, DiffEntry.ChangeType.RENAME, DiffEntry.ChangeType.COPY).Contains(fh.GetChangeType());
		bool destShouldNotExist = List.Of<DiffEntry.ChangeType>(DiffEntry.ChangeType.ADD, DiffEntry.ChangeType.RENAME, DiffEntry.ChangeType.COPY).Contains(fh.GetChangeType());
		if (srcShouldExist != FileExists(fh.GetOldPath(), src)) {
			result.AddError(MessageFormat.Format(srcShouldExist ? JGitText.Get().applyPatchWithSourceOnNonExistentSource : JGitText.Get().applyPatchWithoutSourceOnAlreadyExistingSource, fh.GetPatchType()), fh.GetOldPath(), null);
			isValid = false;
		}
		if (destShouldNotExist && FileExists(fh.GetNewPath(), dest)) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyPatchWithCreationOverAlreadyExistingDestination, fh.GetPatchType()), fh.GetNewPath(), null);
			isValid = false;
		}
		if (srcShouldExist && !ValidGitPath(fh.GetOldPath())) {
			result.AddError(JGitText.Get().applyPatchSourceInvalid, fh.GetOldPath(), null);
			isValid = false;
		}
		if (destShouldNotExist && !ValidGitPath(fh.GetNewPath())) {
			result.AddError(JGitText.Get().applyPatchDestInvalid, fh.GetNewPath(), null);
			isValid = false;
		}
		return isValid;
	}

	private bool ValidGitPath(string path) {
		try {
			SystemReader.GetInstance().CheckPath(path);
			return true;
		}
		catch (CorruptObjectException e) {
			return false;
		}
	}

	private const int FILE_TREE_INDEX = 1;

	/*
	 * Applies patch to a single file.
	 *
	 * @param pathWithOriginalContent
	 *            The path to use for the pre-image. Also determines CRLF and
	 *            smudge settings.
	 * @param dirCache
	 *            Dircache to read existing data from.
	 * @param dirCacheBuilder
	 *            Builder for Dircache to write new data to.
	 * @param f
	 *            The file to update with new contents. Null for inCore usage.
	 * @param fh
	 *            The patch header.
	 * @param result
	 *            The patch application result.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void Apply(string pathWithOriginalContent, DirCache dirCache, DirCacheBuilder dirCacheBuilder, File f, FileHeader fh, PatchApplier.Result result) {
		if (FileHeader.PatchType.BINARY.Equals(fh.GetPatchType())) {
			// This patch type just says "something changed". We can't do
			// anything with that.
			// Maybe this should return an error code, though?
			return;
		}
		TreeWalk walk = GetTreeWalkForFile(pathWithOriginalContent, dirCache);
		bool loadedFromTreeWalk = false;
		// CR-LF handling is determined by whether the file or the patch
		// have CR-LF line endings.
		bool convertCrLf = InCore() || NeedsCrLfConversion(f, fh);
		CoreConfig.EolStreamType streamType = convertCrLf ? CoreConfig.EolStreamType.TEXT_CRLF : CoreConfig.EolStreamType.DIRECT;
		string smudgeFilterCommand = null;
		DirCacheCheckout.StreamSupplier fileStreamSupplier = null;
		ObjectId fileId = ObjectId.ZeroId();
		if (walk == null) {
			// For new files with inCore()==true, TreeWalk.forPath can be
			// null. Stay with defaults.
		}
		else if (InCore()) {
			fileId = walk.GetObjectId(0);
			ObjectLoader loader = LfsFactory.GetInstance().ApplySmudgeFilter(repo, reader.Open(fileId, Constants.OBJ_BLOB), null);
			byte[] data = loader.GetBytes();
			convertCrLf = RawText.IsCrLfText(data);
			fileStreamSupplier = new DirCacheCheckout.StreamSupplierLambda(() => new ByteArrayInputStream(data));
			streamType = convertCrLf ? CoreConfig.EolStreamType.TEXT_CRLF : CoreConfig.EolStreamType.DIRECT;
			smudgeFilterCommand = walk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_SMUDGE);
			loadedFromTreeWalk = true;
		}
		else if (walk.Next()) {
			// If the file on disk has no newline characters,
			// convertCrLf will be false. In that case we want to honor the
			// normal git settings.
			streamType = convertCrLf ? CoreConfig.EolStreamType.TEXT_CRLF : walk.GetEolStreamType(TreeWalk.OperationType.CHECKOUT_OP);
			smudgeFilterCommand = walk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_SMUDGE);
			FileTreeIterator file = walk.GetTree<FileTreeIterator>(FILE_TREE_INDEX, typeof(FileTreeIterator));
			if (file != null) {
				fileId = file.GetEntryObjectId();
				fileStreamSupplier = new DirCacheCheckout.StreamSupplierLambda(() => file.OpenEntryStream());
				loadedFromTreeWalk = true;
			}
			else {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().cannotReadFile, pathWithOriginalContent));
			}
		}
		if (fileStreamSupplier == null) {
			fileStreamSupplier = InCore() ? new DirCacheCheckout.StreamSupplierLambda(() => InputStream.NullInputStream()) : new DirCacheCheckout.StreamSupplierLambda(() => new FileInputStream(f));
		}
		FileMode fileMode = fh.GetNewMode() != null ? fh.GetNewMode() : FileMode.REGULAR_FILE;
		PatchApplier.ContentStreamLoader resultStreamLoader;
		if (FileHeader.PatchType.GIT_BINARY.Equals(fh.GetPatchType())) {
			// binary patches are processed in a streaming fashion. Some
			// binary patches do random access on the input data, so we can't
			// overwrite the file while we're streaming.
			resultStreamLoader = ApplyBinary(pathWithOriginalContent, f, fh, fileStreamSupplier, fileId, result);
		}
		else {
			string filterCommand = walk != null ? walk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_CLEAN) : null;
			RawText raw = GetRawText(f, fileStreamSupplier, fileId, pathWithOriginalContent, loadedFromTreeWalk, filterCommand, convertCrLf);
			resultStreamLoader = ApplyText(raw, fh, result);
		}
		if (resultStreamLoader == null || (!result.GetErrors().IsEmpty() && result.GetErrors().Stream().AnyMatch(new PredicateLambda<PatchApplier.Result.Error>((e) => !e.msg.Equals("cannot apply hunk"))))) {
			//$NON-NLS-1$
			return;
		}
		if (f != null) {
			// Write to a buffer and copy to the file only if everything was
			// fine.
			TemporaryBuffer buffer = new TemporaryBuffer.LocalFile(null);
			try {
				DirCacheCheckout.CheckoutMetadata metadata = new DirCacheCheckout.CheckoutMetadata(streamType, smudgeFilterCommand);
				using (TemporaryBuffer buf = buffer)
				{
					DirCacheCheckout.GetContent(repo, pathWithOriginalContent, metadata, resultStreamLoader.supplier, workingTreeOptions, buf);
				}
				using (InputStream bufIn = buffer.OpenInputStream())
				{
					Files.Copy(bufIn, f.ToPath(), StandardCopyOption.REPLACE_EXISTING);
				}
			}
			finally {
				buffer.Destroy();
			}
			repo.GetFS().SetExecute(f, fileMode == FileMode.EXECUTABLE_FILE);
		}
		Instant lastModified = f == null ? null : repo.GetFS().LastModifiedInstant(f);
		Attributes attributes = walk != null ? walk.GetAttributes() : new Attributes();
		DirCacheEntry dce = InsertToIndex(resultStreamLoader.supplier.Load(), fh.GetNewPath().GetBytes(StandardCharsets.UTF_8), fileMode, lastModified, resultStreamLoader.length, attributes.Get(Constants.ATTR_FILTER));
		dirCacheBuilder.Add(dce);
		if (FileHeader.PatchType.GIT_BINARY.Equals(fh.GetPatchType()) && fh.GetNewId() != null && fh.GetNewId().IsComplete() && !fh.GetNewId().ToObjectId().Equals(dce.GetObjectId())) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyBinaryResultOidWrong, pathWithOriginalContent), fh.GetOldPath(), null);
		}
	}

	private DirCacheEntry InsertToIndex(InputStream input, byte[] path, FileMode fileMode, Instant lastModified, long length, Attribute lfsAttribute) {
		DirCacheEntry dce = new DirCacheEntry(path, DirCacheEntry.STAGE_0);
		dce.SetFileMode(fileMode);
		if (lastModified != null) {
			dce.SetLastModified(lastModified);
		}
		dce.SetLength(length);
		using (LfsFactory.LfsInputStream @is = LfsFactory.GetInstance().ApplyCleanFilter(repo, input, length, lfsAttribute))
		{
			dce.SetObjectId(inserter.Insert(Constants.OBJ_BLOB, @is.GetLength(), @is));
		}
		return dce;
	}

	/*
	 * Gets the raw text of the given file.
	 *
	 * @param file
	 *            to read from
	 * @param fileStreamSupplier
	 *            if fromTreewalk, the stream of the file content
	 * @param fileId
	 *            of the file
	 * @param path
	 *            of the file
	 * @param fromTreeWalk
	 *            whether the file was loaded by a {@link TreeWalk}
	 * @param filterCommand
	 *            for reading the file content
	 * @param convertCrLf
	 *            whether a CR-LF conversion is needed
	 * @return the result raw text
	 * @throws IOException
	 *             in case of filtering issues
	 */
	private RawText GetRawText(File file, DirCacheCheckout.StreamSupplier fileStreamSupplier, ObjectId fileId, string path, bool fromTreeWalk, string filterCommand, bool convertCrLf) {
		if (fromTreeWalk) {
			// Can't use file.openEntryStream() as we cannot control its CR-LF
			// conversion.
			using (InputStream input = FilterClean(repo, path, fileStreamSupplier.Load(), convertCrLf, filterCommand))
			{
				return new RawText(IO.ReadWholeStream(input, 0).Array());
			}
		}
		if (convertCrLf) {
			using (InputStream input = EolStreamTypeUtil.WrapInputStream(fileStreamSupplier.Load(), CoreConfig.EolStreamType.TEXT_LF))
			{
				return new RawText(IO.ReadWholeStream(input, 0).Array());
			}
		}
		if (InCore() && fileId.Equals(ObjectId.ZeroId())) {
			return new RawText(new byte[] {  });
		}
		return new RawText(file);
	}

	private InputStream FilterClean(Repository repository, string path, InputStream fromFile, bool convertCrLf, string filterCommand) {
		InputStream input = fromFile;
		if (convertCrLf) {
			input = EolStreamTypeUtil.WrapInputStream(input, CoreConfig.EolStreamType.TEXT_LF);
		}
		if (StringUtils.IsEmptyOrNull(filterCommand)) {
			return input;
		}
		if (FilterCommandRegistry.IsRegistered(filterCommand)) {
			TemporaryBuffer.LocalFile buffer = new TemporaryBuffer.LocalFile(null, inCoreSizeLimit);
			FilterCommand command = FilterCommandRegistry.CreateFilterCommand(filterCommand, repository, input, buffer);
			while (command.Run() != -1) {
				// loop as long as command.run() tells there is work to do
			}
			return buffer.OpenInputStreamWithAutoDestroy();
		}
		FS fs = repository.GetFS();
		ProcessBuilder filterProcessBuilder = fs.RunInShell(filterCommand, new string[0]);
		filterProcessBuilder.Directory(repository.GetWorkTree());
		filterProcessBuilder.Environment().Put(Constants.GIT_DIR_KEY, repository.GetDirectory().GetAbsolutePath());
		FS.ExecutionResult result;
		try {
			result = fs.Execute(filterProcessBuilder, input);
		}
		catch (System.IO.IOException e) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, path)), new FilterFailedException(e, filterCommand, path));
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, path)), new FilterFailedException(e, filterCommand, path));
		}
		int rc = result.GetRc();
		if (rc != 0) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(rc, filterCommand, path, result.GetStdout().ToByteArray(4096), RawParseUtils.Decode(result.GetStderr().ToByteArray(4096)))), new FilterFailedException(rc, filterCommand, path, result.GetStdout().ToByteArray(4096), RawParseUtils.Decode(result.GetStderr().ToByteArray(4096))));
		}
		return result.GetStdout().OpenInputStreamWithAutoDestroy();
	}

	private bool NeedsCrLfConversion(File f, FileHeader fileHeader) {
		if (FileHeader.PatchType.GIT_BINARY.Equals(fileHeader.GetPatchType())) {
			return false;
		}
		if (!HasCrLf(fileHeader)) {
			using (InputStream input = new FileInputStream(f))
			{
				return RawText.IsCrLfText(input);
			}
		}
		return false;
	}

	private static bool HasCrLf(FileHeader fileHeader) {
		if (FileHeader.PatchType.GIT_BINARY.Equals(fileHeader.GetPatchType())) {
			return false;
		}
		foreach (HunkHeader header in fileHeader.GetHunks()) {
			byte[] buf = header.GetBuffer();
			int hunkEnd = header.GetEndOffset();
			int lineStart = header.GetStartOffset();
			while (lineStart < hunkEnd) {
				int nextLineStart = RawParseUtils.NextLF(buf, lineStart);
				if (nextLineStart > hunkEnd) {
					nextLineStart = hunkEnd;
				}
				if (nextLineStart <= lineStart) {
					break;
				}
				if (nextLineStart - lineStart > 1) {
					char first = (char)(buf[lineStart] & 0xFF);
					if (first == ' ' || first == '-') {
						// It's an old line. Does it end in CR-LF?
						if (buf[nextLineStart - 2] == '\r') {
							return true;
						}
					}
				}
				lineStart = nextLineStart;
			}
		}
		return false;
	}

	private ObjectId Hash(File f) {
		using (FileInputStream fis = new FileInputStream(f))
		using (PatchApplier.SHA1InputStream shaStream = new PatchApplier.SHA1InputStream(fis, f.Length()))
		{
			shaStream.TransferTo(OutputStream.NullOutputStream());
			return shaStream.GetHash().ToObjectId();
		}
	}

	private bool CheckOid(ObjectId baseId, ObjectId id, DiffEntry.ChangeType type, File f, string path, PatchApplier.Result result) {
		bool hashOk = false;
		if (id != null) {
			hashOk = baseId.Equals(id);
			if (!hashOk && DiffEntry.ChangeType.ADD.Equals(type) && ObjectId.ZeroId().Equals(baseId)) {
				// We create a new file. The OID of an empty file is not the
				// zero id!
				hashOk = Constants.EMPTY_BLOB_ID.Equals(id);
			}
		}
		else if (!InCore()) {
			if (ObjectId.ZeroId().Equals(baseId)) {
				// File empty is OK.
				hashOk = !f.Exists() || f.Length() == 0;
			}
			else {
				hashOk = baseId.Equals(Hash(f));
			}
		}
		if (!hashOk) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyBinaryBaseOidWrong, path), path, null);
		}
		return hashOk;
	}

	private bool InCore() {
		return beforeTree != null;
	}

	/*
	 * Provide stream, along with the length of the object. We use this once to
	 * patch to the working tree, once to write the index. For on-disk
	 * operation, presumably we could stream to the destination file, and then
	 * read back the stream from disk. We don't because it is more complex.
	 */
	internal class ContentStreamLoader {
		internal DirCacheCheckout.StreamSupplier supplier;

		internal long length;

		internal ContentStreamLoader(DirCacheCheckout.StreamSupplier supplier, long length) {
			this.supplier = supplier;
			this.length = length;
		}
	}

	/*
	 * Applies a binary patch.
	 *
	 * @param path
	 *            pathname of the file to write.
	 * @param f
	 *            destination file
	 * @param fh
	 *            the patch to apply
	 * @param inputSupplier
	 *            a supplier for the contents of the old file
	 * @param id
	 *            SHA1 for the old content
	 * @param result
	 *            The patch application result
	 * @return a loader for the new content, or null if invalid.
	 * @throws IOException
	 *             if an IO error occurred
	 * @throws UnsupportedOperationException
	 *             if an operation isn't supported
	 */
	private PatchApplier.ContentStreamLoader ApplyBinary(string path, File f, FileHeader fh, DirCacheCheckout.StreamSupplier inputSupplier, ObjectId id, PatchApplier.Result result) {
		if (!fh.GetOldId().IsComplete() || !fh.GetNewId().IsComplete()) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyBinaryOidTooShort, path), path, null);
			return null;
		}
		BinaryHunk hunk = fh.GetForwardBinaryHunk();
		// A BinaryHunk has the start at the "literal" or "delta" token. Data
		// starts on the next line.
		int start = RawParseUtils.NextLF(hunk.GetBuffer(), hunk.GetStartOffset());
		int length = hunk.GetEndOffset() - start;
		switch (hunk.GetType().Ordinal()) {
		case 0 /* LITERAL_DEFLATED */:
			{
				// This just overwrites the file. We need to check the hash of
				// the base.
				if (!CheckOid(fh.GetOldId().ToObjectId(), id, fh.GetChangeType(), f, path, result)) {
					return null;
				}
				DirCacheCheckout.StreamSupplier supp = new DirCacheCheckout.StreamSupplierLambda(() => new InflaterInputStream(new BinaryHunkInputStream(new ByteArrayInputStream(hunk.GetBuffer(), start, length))));
				return new PatchApplier.ContentStreamLoader(supp, hunk.GetSize());
			}
		case 1 /* DELTA_DEFLATED */:
			{
				// Unfortunately delta application needs random access to the
				// base to construct the result.
				byte[] @base;
				using (InputStream @in = inputSupplier.Load())
				{
					@base = IO.ReadWholeStream(@in, 0).Array();
				}
				// At least stream the result! We don't have to close these streams,
				// as they don't hold resources.
				DirCacheCheckout.StreamSupplier supp = new DirCacheCheckout.StreamSupplierLambda(() => new BinaryDeltaInputStream(@base, new InflaterInputStream(new BinaryHunkInputStream(new ByteArrayInputStream(hunk.GetBuffer(), start, length)))));
				// This just reads the first bits of the stream.
				long finalSize = ((BinaryDeltaInputStream)supp.Load()).GetExpectedResultSize();
				return new PatchApplier.ContentStreamLoader(supp, finalSize);
			}
		default:
			throw new System.NotSupportedException(MessageFormat.Format(JGitText.Get().applyBinaryPatchTypeNotSupported, hunk.GetType().Name()));
		}
	}

	private PatchApplier.ContentStreamLoader ApplyText(RawText rt, FileHeader fh, PatchApplier.Result result) {
		List<ByteBuffer> oldLines = new ArrayList<ByteBuffer>(rt.Size());
		for (int i = 0; i < rt.Size(); i++) {
			oldLines.Add(rt.GetRawString(i));
		}
		List<ByteBuffer> newLines = new ArrayList<ByteBuffer>(oldLines);
		int afterLastHunk = 0;
		int lineNumberShift = 0;
		int lastHunkNewLine = -1;
		bool lastWasRemoval = false;
		bool noNewLineAtEndOfNew = false;
		foreach (HunkHeader hh in fh.GetHunks()) {
			// We assume hunks to be ordered
			if (hh.GetNewStartLine() <= lastHunkNewLine) {
				result.AddError(JGitText.Get().applyTextPatchUnorderedHunks, fh.GetOldPath(), hh);
				return null;
			}
			lastHunkNewLine = hh.GetNewStartLine();
			byte[] b = new byte[hh.GetEndOffset() - hh.GetStartOffset()];
			JavaSystem.Arraycopy(hh.GetBuffer(), hh.GetStartOffset(), b, 0, b.Length);
			RawText hrt = new RawText(b);
			List<ByteBuffer> hunkLines = new ArrayList<ByteBuffer>(hrt.Size());
			for (int i = 0; i < hrt.Size(); i++) {
				hunkLines.Add(hrt.GetRawString(i));
			}
			if (hh.GetNewStartLine() == 0) {
				// Must be the single hunk for clearing all content
				if (fh.GetHunks().Size() == 1 && CanApplyAt(hunkLines, newLines, 0)) {
					newLines.Clear();
					break;
				}
				result.AddError(JGitText.Get().applyTextPatchSingleClearingHunk, fh.GetOldPath(), hh);
				return null;
			}
			// Hunk lines as reported by the hunk may be off, so don't rely on
			// them.
			int applyAt = hh.GetNewStartLine() - 1 + lineNumberShift;
			// But they definitely should not go backwards.
			if (applyAt < afterLastHunk && lineNumberShift < 0) {
				applyAt = hh.GetNewStartLine() - 1;
				lineNumberShift = 0;
			}
			if (applyAt < afterLastHunk) {
				result.AddError(JGitText.Get().applyTextPatchUnorderedHunkApplications, fh.GetOldPath(), hh);
				return null;
			}
			bool applies = false;
			int oldLinesInHunk = hh.GetLinesContext() + hh.GetOldImage().GetLinesDeleted();
			if (oldLinesInHunk <= 1) {
				// Don't shift hunks without context lines. Just try the
				// position corrected by the current lineNumberShift, and if
				// that fails, the position recorded in the hunk header.
				applies = CanApplyAt(hunkLines, newLines, applyAt);
				if (!applies && lineNumberShift != 0) {
					applyAt = hh.GetNewStartLine() - 1;
					applies = applyAt >= afterLastHunk && CanApplyAt(hunkLines, newLines, applyAt);
				}
			}
			else {
				int maxShift = applyAt - afterLastHunk;
				for (int shift = 0; shift <= maxShift; shift++) {
					if (CanApplyAt(hunkLines, newLines, applyAt - shift)) {
						applies = true;
						applyAt -= shift;
						break;
					}
				}
				if (!applies) {
					// Try shifting the hunk downwards
					applyAt = hh.GetNewStartLine() - 1 + lineNumberShift;
					maxShift = newLines.Size() - applyAt - oldLinesInHunk;
					for (int shift = 1; shift <= maxShift; shift++) {
						if (CanApplyAt(hunkLines, newLines, applyAt + shift)) {
							applies = true;
							applyAt += shift;
							break;
						}
					}
				}
			}
			if (!applies) {
				if (!allowConflicts) {
					result.AddError(JGitText.Get().applyTextPatchCannotApplyHunk, fh.GetOldPath(), hh);
					return null;
				}
				// Insert conflict markers. This is best-guess because the
				// file might have changed completely. But at least we give
				// the user a graceful state that they can resolve manually.
				// An alternative to this is using the 3-way merger. This
				// only works if the pre-image SHA is contained in the repo.
				// If that was the case, cherry-picking the original commit
				// should be preferred to apply a patch.
				result.AddErrorWithGitConflict("cannot apply hunk", fh.GetOldPath(), hh);
				//$NON-NLS-1$
				newLines.Add(JavaMath.Min(applyAt++, newLines.Size()), AsBytes("<<<<<<< HEAD"));
				//$NON-NLS-1$
				applyAt += hh.GetOldImage().lineCount;
				newLines.Add(JavaMath.Min(applyAt++, newLines.Size()), AsBytes("======="));
				//$NON-NLS-1$
				int sz = hunkLines.Size();
				for (int j = 1; j < sz; j++) {
					ByteBuffer hunkLine = hunkLines.Get(j);
					if (!hunkLine.HasRemaining()) {
						// Completely empty line; accept as empty context
						// line
						applyAt++;
						lastWasRemoval = false;
						continue;
					}
					switch (hunkLine.Array()[hunkLine.Position()]) {
					case unchecked((byte)(' ')):
					case unchecked((byte)('+')):
						newLines.Add(JavaMath.Min(applyAt++, newLines.Size()), Slice(hunkLine, 1));
						break;
					case unchecked((byte)('-')):
					case unchecked((byte)('\\')):
					default:
						break;
					}
				}
				newLines.Add(JavaMath.Min(applyAt++, newLines.Size()), AsBytes(">>>>>>> PATCH"));
				//$NON-NLS-1$
				continue;
			}
			// Hunk applies at applyAt. Apply it, and update afterLastHunk and
			// lineNumberShift
			lineNumberShift = applyAt - hh.GetNewStartLine() + 1;
			int sz_1 = hunkLines.Size();
			for (int j = 1; j < sz_1; j++) {
				ByteBuffer hunkLine = hunkLines.Get(j);
				if (!hunkLine.HasRemaining()) {
					// Completely empty line; accept as empty context line
					applyAt++;
					lastWasRemoval = false;
					continue;
				}
				switch (hunkLine.Array()[hunkLine.Position()]) {
				case unchecked((byte)(' ')):
					applyAt++;
					lastWasRemoval = false;
					break;
				case unchecked((byte)('-')):
					newLines.Remove(applyAt);
					lastWasRemoval = true;
					break;
				case unchecked((byte)('+')):
					newLines.Add(applyAt++, Slice(hunkLine, 1));
					lastWasRemoval = false;
					break;
				case unchecked((byte)('\\')):
					if (!lastWasRemoval && IsNoNewlineAtEnd(hunkLine)) {
						noNewLineAtEndOfNew = true;
					}
					break;
				default:
					break;
				}
			}
			afterLastHunk = applyAt;
		}
		// If the last line should have a newline, add a null sentinel
		if (lastHunkNewLine >= 0 && afterLastHunk == newLines.Size()) {
			// Last line came from the patch
			if (!noNewLineAtEndOfNew) {
				newLines.Add(null);
			}
		}
		else if (!rt.IsMissingNewlineAtEnd()) {
			newLines.Add(null);
		}
		return ToContentStreamLoader(newLines);
	}

	private static PatchApplier.ContentStreamLoader ToContentStreamLoader(List<ByteBuffer> newLines) {
		// We could check if old == new, but the short-circuiting complicates
		// logic for inCore patching, so just write the new thing regardless.
		TemporaryBuffer buffer = new TemporaryBuffer.LocalFile(null);
		// TemporaryBuffer::length reports incorrect length until the buffer
		// is closed. To use it as input for ContentStreamLoader below, we
		// need a wrapper with a reliable in-progress length.
		using (CountingOutputStream @out = new CountingOutputStream(buffer))
		{
			for (Iterator<ByteBuffer> l = newLines.Iterator(); l.HasNext(); ) {
				ByteBuffer line = l.Next();
				if (line == null) {
					// Must be the marker for the final newline
					break;
				}
				@out.Write(line.Array(), line.Position(), line.Remaining());
				if (l.HasNext()) {
					@out.Write('\n');
				}
			}
			return new PatchApplier.ContentStreamLoader(new DirCacheCheckout.StreamSupplierLambda(() => buffer.OpenInputStream()), @out.GetCount());
		}
	}

	private ByteBuffer AsBytes(string str) {
		return ByteBuffer.Wrap(str.GetBytes(charset));
	}

	private bool CanApplyAt(List<ByteBuffer> hunkLines, List<ByteBuffer> newLines, int line) {
		int sz = hunkLines.Size();
		int limit = newLines.Size();
		int pos = line;
		for (int j = 1; j < sz; j++) {
			ByteBuffer hunkLine = hunkLines.Get(j);
			if (!hunkLine.HasRemaining()) {
				// Empty line. Accept as empty context line.
				if (pos >= limit || newLines.Get(pos).HasRemaining()) {
					return false;
				}
				pos++;
				continue;
			}
			switch (hunkLine.Array()[hunkLine.Position()]) {
			case unchecked((byte)(' ')):
			case unchecked((byte)('-')):
				if (pos >= limit || !newLines.Get(pos).Equals(Slice(hunkLine, 1))) {
					return false;
				}
				pos++;
				break;
			default:
				break;
			}
		}
		return true;
	}

	private ByteBuffer Slice(ByteBuffer b, int off) {
		int newOffset = b.Position() + off;
		return ByteBuffer.Wrap(b.Array(), newOffset, b.Limit() - newOffset);
	}

	private bool IsNoNewlineAtEnd(ByteBuffer hunkLine) {
		return Arrays.Equals(NO_EOL, 0, NO_EOL.Length, hunkLine.Array(), hunkLine.Position(), hunkLine.Limit());
	}

	/*
	 * An {@link InputStream} that updates a {@link SHA1} on every byte read.
	 */
	internal class SHA1InputStream : InputStream {
		internal readonly SHA1 hash;

		internal readonly InputStream @in;

		internal SHA1InputStream(InputStream @in, long size) {
			hash = SHA1.NewInstance();
			hash.Update(Constants.EncodedTypeString(Constants.OBJ_BLOB));
			hash.Update(unchecked((byte)(' ')));
			hash.Update(Constants.EncodeASCII(size));
			hash.Update(unchecked((byte)(0)));
			this.@in = @in;
		}

		public virtual SHA1 GetHash() {
			return hash;
		}

		public override int Read() {
			int b = @in.Read();
			if (b >= 0) {
				hash.Update((byte)b);
			}
			return b;
		}

		public override int Read(byte[] b, int off, int len) {
			int n = @in.Read(b, off, len);
			if (n > 0) {
				hash.Update(b, off, n);
			}
			return n;
		}

		public override void Close() {
			@in.Close();
		}
	}
}
