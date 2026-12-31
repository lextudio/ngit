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

/// <summary>Applies a patch to files and the index.</summary>
/// <remarks>After instantiating, applyPatch() should be called once.</remarks>
public class PatchApplier {
	[Sharpen.JavaName("NO_EOL")] private static readonly byte[] NoEol = "\\ No newline at end of file".GetBytes(StandardCharsets.US_ASCII);

	/// <summary>The tree before applying the patch. Only non-null for inCore operation.</summary>
	private readonly RevTree beforeTree;

	private readonly Repository repo;

	private readonly ObjectInserter inserter;

	private readonly ObjectReader reader;

	private readonly Charset charset;

	private WorkingTreeOptions workingTreeOptions;

	private int inCoreSizeLimit;

	private bool allowConflicts;

	/// <param name="repo">repository to apply the patch in</param>
	public PatchApplier(Repository repo) {
		this.repo = repo;
		inserter = repo.NewObjectInserter();
		reader = inserter.NewReader();
		beforeTree = null;
		allowConflicts = false;
		charset = StandardCharsets.UTF_8;
		Config config = repo.GetConfig();
		workingTreeOptions = config.Get<WorkingTreeOptions>(WorkingTreeOptions.Key);
		inCoreSizeLimit = config.GetInt(ConfigConstants.ConfigMergeSection, ConfigConstants.ConfigKeyInCoreLimit, 10 << 20);
	}

	/// <param name="repo">repository to apply the patch in</param>
	/// <param name="beforeTree">ID of the tree to apply the patch in</param>
	/// <param name="oi">to be used for modifying objects</param>
	public PatchApplier(Repository repo, RevTree beforeTree, ObjectInserter oi) {
		this.repo = repo;
		this.beforeTree = beforeTree;
		inserter = oi;
		reader = oi.NewReader();
		allowConflicts = false;
		charset = StandardCharsets.UTF_8;
	}

	/// <summary>
	/// A wrapper for returning both the applied tree ID and the applied files
	/// list, as well as file specific errors.
	/// </summary>
	public class Result {
		/// <summary>A wrapper for a patch applying error that affects a given file.</summary>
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

			/// <summary>
			/// Signals if as part of encountering this error, conflict markers
			/// were added to the file.
			/// </summary>
			/// <value>
			/// <c>true</c> if conflict markers were added for this
			///         error.
			/// </value>
			public virtual bool IsGitConflict => isGitConflict;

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

		/// <summary>Get modified paths</summary>
		/// <value>List of modified paths.</value>
		public virtual List<string> Paths => paths;

		/// <summary>Get tree ID</summary>
		/// <value>The applied tree ID.</value>
		public virtual ObjectId TreeId => treeId;

		/// <summary>Get errors</summary>
		/// <value>Errors occurred while applying the patch.</value>
		public virtual List<PatchApplier.Result.Error> Errors => errors;

		internal void AddError(string msg, string oldFileName, HunkHeader hh) {
			errors.Add(new PatchApplier.Result.Error(msg, oldFileName, hh, false));
		}

		internal void AddErrorWithGitConflict(string msg, string oldFileName, HunkHeader hh) {
			errors.Add(new PatchApplier.Result.Error(msg, oldFileName, hh, true));
		}
	}

	/// <summary>Applies the given patch</summary>
	/// <param name="p">the patch to apply.</param>
	/// <returns>the result of the patch</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual PatchApplier.Result ApplyPatch(Patch p) {
		PatchApplier.Result result = new PatchApplier.Result();
		DirCache dirCache = InCore() ? DirCache.Read(reader, beforeTree) : repo.LockDirCache();
		try {
			FileModeCache directoryCache = new FileModeCache(repo);
			DirCacheBuilder dirCacheBuilder = dirCache.Builder();
			Set<string> modifiedPaths = new HashSet<string>();
			foreach (FileHeader fh in p.Files) {
				DiffEntry.ChangeType type = fh.GetChangeType();
				File src = GetFile(fh.OldPath);
				File dest = GetFile(fh.NewPath);
				if (!VerifyExistence(fh, src, dest, result)) {
					continue;
				}
				switch (type.Ordinal()) {
				case 0 /* ADD */:
					{
						if (dest != null) {
							directoryCache.SafeCreateParentDirectory(fh.NewPath, dest.GetParentFile(), false);
							FileUtils.CreateNewFile(dest);
						}
						Apply(fh.NewPath, dirCache, dirCacheBuilder, dest, fh, result);
					}
					break;
				case 1 /* MODIFY */:
					{
						Apply(fh.OldPath, dirCache, dirCacheBuilder, src, fh, result);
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
							directoryCache.SafeCreateParentDirectory(fh.NewPath, dest.GetParentFile(), false);
							FileUtils.Rename(src, dest, StandardCopyOption.ATOMIC_MOVE);
						}
						string pathWithOriginalContent = InCore() ? fh.OldPath : fh.NewPath;
						Apply(pathWithOriginalContent, dirCache, dirCacheBuilder, dest, fh, result);
						break;
					}
				case 4 /* COPY */:
					{
						if (!InCore()) {
							directoryCache.SafeCreateParentDirectory(fh.NewPath, dest.GetParentFile(), false);
							Files.Copy(src.ToPath(), dest.ToPath());
						}
						Apply(fh.OldPath, dirCache, dirCacheBuilder, dest, fh, result);
						break;
					}
				}
				if (fh.GetChangeType() != DiffEntry.ChangeType.Delete) {
					modifiedPaths.Add(fh.NewPath);
				}
				if (fh.GetChangeType() != DiffEntry.ChangeType.Copy && fh.GetChangeType() != DiffEntry.ChangeType.Add) {
					modifiedPaths.Add(fh.OldPath);
				}
			}
			// We processed the patch. Now add things that weren't changed.
			for (int i = 0; i < dirCache.EntryCount; i++) {
				DirCacheEntry dce = dirCache.GetEntry(i);
				if (!modifiedPaths.Contains(dce.PathString) || dce.Stage != DirCacheEntry.Stage0) {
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

	/// <summary>Sets up the <see cref="PatchApplier"/> to apply patches even if they conflict.</summary>
	/// <returns>the <see cref="PatchApplier"/> to apply any patches</returns>
	public virtual PatchApplier AllowConflicts() {
		allowConflicts = true;
		return this;
	}

	private File GetFile(string path) {
		return InCore() ? null : new File(repo.WorkTree, path);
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
		if (FileTreeIndex != walk.AddTree(files)) {
			throw new System.InvalidOperationException();
		}
		walk.Filter = AndTreeFilter.Create(PathFilterGroup.CreateFromStrings(path), new NotIgnoredFilter(FileTreeIndex));
		walk.SetOperationType(TreeWalk.OperationType.CheckinOp);
		walk.IsRecursive = true;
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
		bool srcShouldExist = List.Of<DiffEntry.ChangeType>(DiffEntry.ChangeType.Modify, DiffEntry.ChangeType.Delete, DiffEntry.ChangeType.Rename, DiffEntry.ChangeType.Copy).Contains(fh.GetChangeType());
		bool destShouldNotExist = List.Of<DiffEntry.ChangeType>(DiffEntry.ChangeType.Add, DiffEntry.ChangeType.Rename, DiffEntry.ChangeType.Copy).Contains(fh.GetChangeType());
		if (srcShouldExist != FileExists(fh.OldPath, src)) {
			result.AddError(MessageFormat.Format(srcShouldExist ? JGitText.Get().applyPatchWithSourceOnNonExistentSource : JGitText.Get().applyPatchWithoutSourceOnAlreadyExistingSource, fh.GetPatchType()), fh.OldPath, null);
			isValid = false;
		}
		if (destShouldNotExist && FileExists(fh.NewPath, dest)) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyPatchWithCreationOverAlreadyExistingDestination, fh.GetPatchType()), fh.NewPath, null);
			isValid = false;
		}
		if (srcShouldExist && !ValidGitPath(fh.OldPath)) {
			result.AddError(JGitText.Get().applyPatchSourceInvalid, fh.OldPath, null);
			isValid = false;
		}
		if (destShouldNotExist && !ValidGitPath(fh.NewPath)) {
			result.AddError(JGitText.Get().applyPatchDestInvalid, fh.NewPath, null);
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

	[Sharpen.JavaName("FILE_TREE_INDEX")] private const int FileTreeIndex = 1;

	/// <summary>Applies patch to a single file.</summary>
	/// <param name="pathWithOriginalContent">
	/// The path to use for the pre-image. Also determines CRLF and
	///            smudge settings.
	/// </param>
	/// <param name="dirCache">Dircache to read existing data from.</param>
	/// <param name="dirCacheBuilder">Builder for Dircache to write new data to.</param>
	/// <param name="f">The file to update with new contents. Null for inCore usage.</param>
	/// <param name="fh">The patch header.</param>
	/// <param name="result">The patch application result.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void Apply(string pathWithOriginalContent, DirCache dirCache, DirCacheBuilder dirCacheBuilder, File f, FileHeader fh, PatchApplier.Result result) {
		if (FileHeader.PatchType.Binary.Equals(fh.GetPatchType())) {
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
		CoreConfig.EolStreamType streamType = convertCrLf ? CoreConfig.EolStreamType.TextCrlf : CoreConfig.EolStreamType.Direct;
		string smudgeFilterCommand = null;
		DirCacheCheckout.IStreamSupplier fileStreamSupplier = null;
		ObjectId fileId = ObjectId.ZeroId();
		if (walk == null) {
			// For new files with inCore()==true, TreeWalk.forPath can be
			// null. Stay with defaults.
		}
		else if (InCore()) {
			fileId = walk.GetObjectId(0);
			ObjectLoader loader = LfsFactory.GetInstance().ApplySmudgeFilter(repo, reader.Open(fileId, Constants.ObjBlob), null);
			byte[] data = loader.Bytes;
			convertCrLf = RawText.IsCrLfText(data);
			fileStreamSupplier = new DirCacheCheckout.StreamSupplierLambda(() => new ByteArrayInputStream(data));
			streamType = convertCrLf ? CoreConfig.EolStreamType.TextCrlf : CoreConfig.EolStreamType.Direct;
			smudgeFilterCommand = walk.GetFilterCommand(Constants.AttrFilterTypeSmudge);
			loadedFromTreeWalk = true;
		}
		else if (walk.Next()) {
			// If the file on disk has no newline characters,
			// convertCrLf will be false. In that case we want to honor the
			// normal git settings.
			streamType = convertCrLf ? CoreConfig.EolStreamType.TextCrlf : walk.GetEolStreamType(TreeWalk.OperationType.CheckoutOp);
			smudgeFilterCommand = walk.GetFilterCommand(Constants.AttrFilterTypeSmudge);
			FileTreeIterator file = walk.GetTree<FileTreeIterator>(FileTreeIndex, typeof(FileTreeIterator));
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
		FileMode fileMode = fh.NewMode != null ? fh.NewMode : FileMode.RegularFile;
		PatchApplier.ContentStreamLoader resultStreamLoader;
		if (FileHeader.PatchType.GitBinary.Equals(fh.GetPatchType())) {
			// binary patches are processed in a streaming fashion. Some
			// binary patches do random access on the input data, so we can't
			// overwrite the file while we're streaming.
			resultStreamLoader = ApplyBinary(pathWithOriginalContent, f, fh, fileStreamSupplier, fileId, result);
		}
		else {
			string filterCommand = walk != null ? walk.GetFilterCommand(Constants.AttrFilterTypeClean) : null;
			RawText raw = GetRawText(f, fileStreamSupplier, fileId, pathWithOriginalContent, loadedFromTreeWalk, filterCommand, convertCrLf);
			resultStreamLoader = ApplyText(raw, fh, result);
		}
		if (resultStreamLoader == null || (!result.Errors.IsEmpty() && result.Errors.Stream().AnyMatch(new PredicateLambda<PatchApplier.Result.Error>((e) => !e.msg.Equals("cannot apply hunk"))))) {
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
			repo.FS.SetExecute(f, fileMode == FileMode.ExecutableFile);
		}
		Instant lastModified = f == null ? null : repo.FS.LastModifiedInstant(f);
		Attributes attributes = walk != null ? walk.Attributes : new Attributes();
		DirCacheEntry dce = InsertToIndex(resultStreamLoader.supplier.Load(), fh.NewPath.GetBytes(StandardCharsets.UTF_8), fileMode, lastModified, resultStreamLoader.length, attributes.Get(Constants.AttrFilter));
		dirCacheBuilder.Add(dce);
		if (FileHeader.PatchType.GitBinary.Equals(fh.GetPatchType()) && fh.NewId != null && fh.NewId.IsComplete && !fh.NewId.ToObjectId().Equals(dce.ObjectId)) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyBinaryResultOidWrong, pathWithOriginalContent), fh.OldPath, null);
		}
	}

	private DirCacheEntry InsertToIndex(InputStream input, byte[] path, FileMode fileMode, Instant lastModified, long length, Attribute lfsAttribute) {
		DirCacheEntry dce = new DirCacheEntry(path, DirCacheEntry.Stage0);
		dce.FileMode = fileMode;
		if (lastModified != null) {
			dce.SetLastModified(lastModified);
		}
		dce.SetLength(length);
		using (LfsFactory.LfsInputStream @is = LfsFactory.GetInstance().ApplyCleanFilter(repo, input, length, lfsAttribute))
		{
			dce.SetObjectId(inserter.Insert(Constants.ObjBlob, @is.Length, @is));
		}
		return dce;
	}

	/// <summary>Gets the raw text of the given file.</summary>
	/// <param name="file">to read from</param>
	/// <param name="fileStreamSupplier">if fromTreewalk, the stream of the file content</param>
	/// <param name="fileId">of the file</param>
	/// <param name="path">of the file</param>
	/// <param name="fromTreeWalk">whether the file was loaded by a <see cref="TreeWalk"/></param>
	/// <param name="filterCommand">for reading the file content</param>
	/// <param name="convertCrLf">whether a CR-LF conversion is needed</param>
	/// <returns>the result raw text</returns>
	/// <exception cref="System.IO.IOException">in case of filtering issues</exception>
	private RawText GetRawText(File file, DirCacheCheckout.IStreamSupplier fileStreamSupplier, ObjectId fileId, string path, bool fromTreeWalk, string filterCommand, bool convertCrLf) {
		if (fromTreeWalk) {
			// Can't use file.openEntryStream() as we cannot control its CR-LF
			// conversion.
			using (InputStream input = FilterClean(repo, path, fileStreamSupplier.Load(), convertCrLf, filterCommand))
			{
				return new RawText(IO.ReadWholeStream(input, 0).Array());
			}
		}
		if (convertCrLf) {
			using (InputStream input = EolStreamTypeUtil.WrapInputStream(fileStreamSupplier.Load(), CoreConfig.EolStreamType.TextLf))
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
			input = EolStreamTypeUtil.WrapInputStream(input, CoreConfig.EolStreamType.TextLf);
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
		FS fs = repository.FS;
		ProcessBuilder filterProcessBuilder = fs.RunInShell(filterCommand, new string[0]);
		filterProcessBuilder.Directory(repository.WorkTree);
		filterProcessBuilder.Environment().Put(Constants.GitDirKey, repository.Directory.GetAbsolutePath());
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
		int rc = result.Rc;
		if (rc != 0) {
			throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(rc, filterCommand, path, result.Stdout.ToByteArray(4096), RawParseUtils.Decode(result.Stderr.ToByteArray(4096)))), new FilterFailedException(rc, filterCommand, path, result.Stdout.ToByteArray(4096), RawParseUtils.Decode(result.Stderr.ToByteArray(4096))));
		}
		return result.Stdout.OpenInputStreamWithAutoDestroy();
	}

	private bool NeedsCrLfConversion(File f, FileHeader fileHeader) {
		if (FileHeader.PatchType.GitBinary.Equals(fileHeader.GetPatchType())) {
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
		if (FileHeader.PatchType.GitBinary.Equals(fileHeader.GetPatchType())) {
			return false;
		}
		foreach (HunkHeader header in fileHeader.Hunks) {
			byte[] buf = header.Buffer;
			int hunkEnd = header.EndOffset;
			int lineStart = header.StartOffset;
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
			return shaStream.Hash.ToObjectId();
		}
	}

	private bool CheckOid(ObjectId baseId, ObjectId id, DiffEntry.ChangeType type, File f, string path, PatchApplier.Result result) {
		bool hashOk = false;
		if (id != null) {
			hashOk = baseId.Equals(id);
			if (!hashOk && DiffEntry.ChangeType.Add.Equals(type) && ObjectId.ZeroId().Equals(baseId)) {
				// We create a new file. The OID of an empty file is not the
				// zero id!
				hashOk = Constants.EmptyBlobId.Equals(id);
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

	/// <summary>
	/// Provide stream, along with the length of the object. We use this once to
	/// patch to the working tree, once to write the index. For on-disk
	/// operation, presumably we could stream to the destination file, and then
	/// read back the stream from disk. We don't because it is more complex.
	/// </summary>
	internal class ContentStreamLoader {
		internal DirCacheCheckout.IStreamSupplier supplier;

		internal long length;

		internal ContentStreamLoader(DirCacheCheckout.IStreamSupplier supplier, long length) {
			this.supplier = supplier;
			this.length = length;
		}
	}

	/// <summary>Applies a binary patch.</summary>
	/// <param name="path">pathname of the file to write.</param>
	/// <param name="f">destination file</param>
	/// <param name="fh">the patch to apply</param>
	/// <param name="inputSupplier">a supplier for the contents of the old file</param>
	/// <param name="id">SHA1 for the old content</param>
	/// <param name="result">The patch application result</param>
	/// <returns>a loader for the new content, or null if invalid.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="System.NotSupportedException">if an operation isn't supported</exception>
	private PatchApplier.ContentStreamLoader ApplyBinary(string path, File f, FileHeader fh, DirCacheCheckout.IStreamSupplier inputSupplier, ObjectId id, PatchApplier.Result result) {
		if (!fh.OldId.IsComplete || !fh.NewId.IsComplete) {
			result.AddError(MessageFormat.Format(JGitText.Get().applyBinaryOidTooShort, path), path, null);
			return null;
		}
		BinaryHunk hunk = fh.ForwardBinaryHunk;
		// A BinaryHunk has the start at the "literal" or "delta" token. Data
		// starts on the next line.
		int start = RawParseUtils.NextLF(hunk.Buffer, hunk.StartOffset);
		int length = hunk.EndOffset - start;
		switch (hunk.GetType().Ordinal()) {
		case 0 /* LITERAL_DEFLATED */:
			{
				// This just overwrites the file. We need to check the hash of
				// the base.
				if (!CheckOid(fh.OldId.ToObjectId(), id, fh.GetChangeType(), f, path, result)) {
					return null;
				}
				DirCacheCheckout.IStreamSupplier supp = new DirCacheCheckout.StreamSupplierLambda(() => new InflaterInputStream(new BinaryHunkInputStream(new ByteArrayInputStream(hunk.Buffer, start, length))));
				return new PatchApplier.ContentStreamLoader(supp, hunk.Size);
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
				DirCacheCheckout.IStreamSupplier supp = new DirCacheCheckout.StreamSupplierLambda(() => new BinaryDeltaInputStream(@base, new InflaterInputStream(new BinaryHunkInputStream(new ByteArrayInputStream(hunk.Buffer, start, length)))));
				// This just reads the first bits of the stream.
				long finalSize = ((BinaryDeltaInputStream)supp.Load()).ExpectedResultSize;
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
		foreach (HunkHeader hh in fh.Hunks) {
			// We assume hunks to be ordered
			if (hh.NewStartLine <= lastHunkNewLine) {
				result.AddError(JGitText.Get().applyTextPatchUnorderedHunks, fh.OldPath, hh);
				return null;
			}
			lastHunkNewLine = hh.NewStartLine;
			byte[] b = new byte[hh.EndOffset - hh.StartOffset];
			JavaSystem.Arraycopy(hh.Buffer, hh.StartOffset, b, 0, b.Length);
			RawText hrt = new RawText(b);
			List<ByteBuffer> hunkLines = new ArrayList<ByteBuffer>(hrt.Size());
			for (int i = 0; i < hrt.Size(); i++) {
				hunkLines.Add(hrt.GetRawString(i));
			}
			if (hh.NewStartLine == 0) {
				// Must be the single hunk for clearing all content
				if (fh.Hunks.Size() == 1 && CanApplyAt(hunkLines, newLines, 0)) {
					newLines.Clear();
					break;
				}
				result.AddError(JGitText.Get().applyTextPatchSingleClearingHunk, fh.OldPath, hh);
				return null;
			}
			// Hunk lines as reported by the hunk may be off, so don't rely on
			// them.
			int applyAt = hh.NewStartLine - 1 + lineNumberShift;
			// But they definitely should not go backwards.
			if (applyAt < afterLastHunk && lineNumberShift < 0) {
				applyAt = hh.NewStartLine - 1;
				lineNumberShift = 0;
			}
			if (applyAt < afterLastHunk) {
				result.AddError(JGitText.Get().applyTextPatchUnorderedHunkApplications, fh.OldPath, hh);
				return null;
			}
			bool applies = false;
			int oldLinesInHunk = hh.LinesContext + hh.GetOldImage().LinesDeleted;
			if (oldLinesInHunk <= 1) {
				// Don't shift hunks without context lines. Just try the
				// position corrected by the current lineNumberShift, and if
				// that fails, the position recorded in the hunk header.
				applies = CanApplyAt(hunkLines, newLines, applyAt);
				if (!applies && lineNumberShift != 0) {
					applyAt = hh.NewStartLine - 1;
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
					applyAt = hh.NewStartLine - 1 + lineNumberShift;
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
					result.AddError(JGitText.Get().applyTextPatchCannotApplyHunk, fh.OldPath, hh);
					return null;
				}
				// Insert conflict markers. This is best-guess because the
				// file might have changed completely. But at least we give
				// the user a graceful state that they can resolve manually.
				// An alternative to this is using the 3-way merger. This
				// only works if the pre-image SHA is contained in the repo.
				// If that was the case, cherry-picking the original commit
				// should be preferred to apply a patch.
				result.AddErrorWithGitConflict("cannot apply hunk", fh.OldPath, hh);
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
			lineNumberShift = applyAt - hh.NewStartLine + 1;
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
		else if (!rt.IsMissingNewlineAtEnd) {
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
			return new PatchApplier.ContentStreamLoader(new DirCacheCheckout.StreamSupplierLambda(() => buffer.OpenInputStream()), @out.Count);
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
		return Arrays.Equals(NoEol, 0, NoEol.Length, hunkLine.Array(), hunkLine.Position(), hunkLine.Limit());
	}

	/// <summary>An <c>InputStream</c> that updates a <see cref="SHA1"/> on every byte read.</summary>
	internal class SHA1InputStream : InputStream {
		internal readonly SHA1 hash;

		internal readonly InputStream @in;

		internal SHA1InputStream(InputStream @in, long size) {
			hash = SHA1.NewInstance();
			hash.Update(Constants.EncodedTypeString(Constants.ObjBlob));
			hash.Update(unchecked((byte)(' ')));
			hash.Update(Constants.EncodeASCII(size));
			hash.Update(unchecked((byte)(0)));
			this.@in = @in;
		}

		public virtual SHA1 Hash => hash;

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
