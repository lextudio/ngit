/*
 * Copyright (C) 2023, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using CheckoutLimiter = NGit.Internal.Util.CheckoutLimiter;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FS = NGit.Util.FS;
using FileMode = NGit.FileMode;
using FileModeCache = NGit.FileModeCache;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using RawParseUtils = NGit.Util.RawParseUtils;
using Repository = NGit.Repository;
using SystemReader = NGit.Util.SystemReader;

/// <summary>An object that can be used to check out many files.</summary>
public class Checkout {
	private readonly FileModeCache cache;

	private readonly global::NGit.Treewalk.WorkingTreeOptions options;

	private readonly CheckoutLimiter limiter;

	private bool recursiveDelete;

	/// <summary>
	/// Creates a new <see cref="Checkout"/> for checking out from the given
	/// repository.
	/// </summary>
	/// <param name="repo">the <see cref="Repository"/> to check out from</param>
	public Checkout(Repository repo) : this(repo, null) {
	}

	/// <summary>
	/// Creates a new <see cref="Checkout"/> for checking out from the given
	/// repository.
	/// </summary>
	/// <param name="repo">the <see cref="Repository"/> to check out from</param>
	/// <param name="options">
	/// the <see cref="global::NGit.Treewalk.WorkingTreeOptions"/> to use; if <c>null</c>,
	///            read from the <c>repo</c> config when this object is
	///            created
	/// </param>
	public Checkout(Repository repo, global::NGit.Treewalk.WorkingTreeOptions options) : this(repo, options, repo.CheckoutLimits) {
	}

	/// <summary>
	/// Creates a new <see cref="Checkout"/> for checking out from the given
	/// repository with explicit write limits.
	/// </summary>
	/// <param name="repo">the <see cref="Repository"/> to check out from</param>
	/// <param name="options">
	/// the <see cref="global::NGit.Treewalk.WorkingTreeOptions"/> to use; if <c>null</c>, read
	///            from the <c>repo</c> config when this object is created
	/// </param>
	/// <param name="limits">explicit per-operation checkout limits</param>
	public Checkout(Repository repo, global::NGit.Treewalk.WorkingTreeOptions options, CheckoutLimits limits) {
		this.cache = new FileModeCache(repo);
		this.options = options != null ? options : repo.GetConfig().Get<global::NGit.Treewalk.WorkingTreeOptions>(global::NGit.Treewalk.WorkingTreeOptions.KEY);
		this.limiter = CheckoutLimiter.Create(Objects.RequireNonNull<CheckoutLimits>(limits));
	}

	/// <summary>
	/// Retrieves the <see cref="global::NGit.Treewalk.WorkingTreeOptions"/> of the repository that are
	/// used.
	/// </summary>
	/// <value>the <see cref="global::NGit.Treewalk.WorkingTreeOptions"/></value>
	public virtual global::NGit.Treewalk.WorkingTreeOptions WorkingTreeOptions => options;

	/// <summary>
	/// Defines whether directories that are in the way of the file to be checked
	/// out shall be deleted recursively.
	/// </summary>
	/// <param name="recursive">whether to delete such directories recursively</param>
	/// <returns><c>this</c></returns>
	public virtual Checkout SetRecursiveDeletion(bool recursive) {
		this.recursiveDelete = recursive;
		return this;
	}

	/// <summary>
	/// Ensure that the given parent directory exists, and cache the information
	/// that gitPath refers to a file.
	/// </summary>
	/// <param name="gitPath">of the file to be written</param>
	/// <param name="parentDir">
	/// directory in which the file shall be placed, assumed to be the
	///            parent of the <c>gitPath</c>
	/// </param>
	/// <param name="makeSpace">
	/// whether to delete a possibly existing file at
	///            <c>parentDir</c>
	/// </param>
	/// <exception cref="System.IO.IOException">if the directory cannot be created, if necessary</exception>
	public virtual void SafeCreateParentDirectory(string gitPath, File parentDir, bool makeSpace) {
		cache.SafeCreateParentDirectory(gitPath, parentDir, makeSpace);
	}

	/// <summary>Checks out the gitlink given by the <see cref="DirCacheEntry"/>.</summary>
	/// <param name="entry"><see cref="DirCacheEntry"/> to check out</param>
	/// <param name="gitPath">
	/// the git path of the entry, if known already; otherwise
	///            <c>null</c> and it's read from the entry itself
	/// </param>
	/// <exception cref="System.IO.IOException">if the gitlink cannot be checked out</exception>
	public virtual void CheckoutGitlink(DirCacheEntry entry, string gitPath) {
		limiter.RecordFile();
		FS fs = cache.Repository.FS;
		File workingTree = cache.Repository.WorkTree;
		string path = gitPath != null ? gitPath : entry.PathString;
		File gitlinkDir = new File(workingTree, path);
		File parentDir = gitlinkDir.GetParentFile();
		FileModeCache.CacheItem cachedParent = cache.SafeCreateDirectory(path, parentDir, false);
		FileUtils.Mkdirs(gitlinkDir, true);
		cachedParent.Insert(path.Substring(path.LastIndexOfOrdinal('/') + 1), FileMode.GITLINK);
		entry.SetLastModified(fs.LastModifiedInstant(gitlinkDir));
	}

	/// <summary>Checks out the file given by the <see cref="DirCacheEntry"/>.</summary>
	/// <param name="entry"><see cref="DirCacheEntry"/> to check out</param>
	/// <param name="metadata">
	/// <see cref="DirCacheCheckout.CheckoutMetadata"/> to use for CR/LF handling and
	///            smudge filtering
	/// </param>
	/// <param name="reader"><see cref="ObjectReader"/> to use</param>
	/// <param name="gitPath">
	/// the git path of the entry, if known already; otherwise
	///            <c>null</c> and it's read from the entry itself
	/// </param>
	/// <exception cref="System.IO.IOException">if the file cannot be checked out</exception>
	public virtual void DoCheckout(DirCacheEntry entry, DirCacheCheckout.CheckoutMetadata metadata, ObjectReader reader, string gitPath) {
		limiter.RecordFile();
		if (metadata == null) {
			metadata = DirCacheCheckout.CheckoutMetadata.EMPTY;
		}
		FS fs = cache.Repository.FS;
		string path = gitPath != null ? gitPath : entry.PathString;
		File f = new File(cache.Repository.WorkTree, path);
		File parentDir = f.GetParentFile();
		bool isSymlink = Objects.Equals(entry.FileMode, FileMode.SYMLINK) && options.SymLinks == CoreConfig.SymLinks.TRUE;
		if (isSymlink) {
			if (limiter.HasByteLimit()) {
				// Charge exact symlink target size before loading into memory.
				limiter.RecordBytes(GetBlobSize(reader, entry.ObjectId));
			}
			ObjectLoader ol = reader.Open(entry.ObjectId);
			FileModeCache.CacheItem cachedParent = cache.SafeCreateDirectory(path, parentDir, true);
			byte[] bytes = ol.Bytes;
			string target = RawParseUtils.Decode(bytes);
			if (recursiveDelete && Files.IsDirectory(f.ToPath(), LinkOption.NOFOLLOW_LINKS)) {
				FileUtils.Delete(f, FileUtils.RECURSIVE);
			}
			fs.CreateSymLink(f, target);
			cachedParent.Insert(f.GetName(), FileMode.SYMLINK);
			entry.Length = bytes.Length;
			entry.SetLastModified(fs.LastModifiedInstant(f));
			return;
		}
		if (limiter.HasByteLimit() && !MayShrinkDuringCheckout(metadata)) {
			// Pre-check only; actual written bytes are debited by wrapOutputStream below.
			limiter.CheckBytes(GetBlobSize(reader, entry.ObjectId));
		}
		ObjectLoader ol_1 = reader.Open(entry.ObjectId);
		FileModeCache.CacheItem cachedParent_1 = cache.SafeCreateDirectory(path, parentDir, true);
		File tmpFile = WriteTempFile(f, parentDir, path, metadata, new DirCacheCheckout.StreamSupplierLambda(() => ol_1.OpenStream()));
		// The entry needs to correspond to the on-disk file size. If the
		// content was filtered (either by autocrlf handling or smudge
		// filters) ask the file system again for the length. Otherwise the
		// object loader knows the size
		if (metadata.eolStreamType == CoreConfig.EolStreamType.DIRECT && metadata.smudgeFilterCommand == null) {
			entry.SetLength(ol_1.Size);
		}
		else {
			entry.SetLength(tmpFile.Length());
		}
		if (options.IsFileMode && fs.SupportsExecute()) {
			if (FileMode.EXECUTABLE_FILE.Equals(entry.RawMode)) {
				if (!fs.CanExecute(tmpFile)) {
					fs.SetExecute(tmpFile, true);
				}
			}
			else {
				if (fs.CanExecute(tmpFile)) {
					fs.SetExecute(tmpFile, false);
				}
			}
		}
		MoveTempFile(tmpFile, f, cachedParent_1);
		entry.SetLastModified(fs.LastModifiedInstant(f));
	}

	/// <summary>
	/// Writes streamed content to <c>gitPath</c> in the working tree while
	/// enforcing this <see cref="Checkout"/>'s limits.
	/// </summary>
	/// <param name="inputStream">supplies the content to write</param>
	/// <param name="metadata">
	/// <see cref="DirCacheCheckout.CheckoutMetadata"/> to use for CR/LF handling and smudge
	///            filtering, or <c>null</c> for defaults
	/// </param>
	/// <param name="gitPath">repository-relative path of the file to write</param>
	/// <exception cref="System.IO.IOException">
	/// if <c>gitPath</c> is invalid, the file cannot be written, or
	///             checkout limits are exceeded
	/// </exception>
	public virtual void DoCheckout(DirCacheCheckout.StreamSupplier inputStream, DirCacheCheckout.CheckoutMetadata metadata, string gitPath) {
		Objects.RequireNonNull<DirCacheCheckout.StreamSupplier>(inputStream);
		Objects.RequireNonNull<string>(gitPath);
		SystemReader.GetInstance().CheckPath(gitPath);
		File f = new File(cache.Repository.WorkTree, gitPath);
		File parentDir = f.GetParentFile();
		limiter.RecordFile();
		if (metadata == null) {
			metadata = DirCacheCheckout.CheckoutMetadata.EMPTY;
		}
		FS fs = cache.Repository.FS;
		FileModeCache.CacheItem cachedParent = cache.SafeCreateDirectory(gitPath, parentDir, false);
		bool preserveExecute = fs.SupportsExecute() && Files.IsRegularFile(f.ToPath(), LinkOption.NOFOLLOW_LINKS) && fs.CanExecute(f);
		File tmpFile = WriteTempFile(f, parentDir, gitPath, metadata, inputStream);
		if (preserveExecute) {
			fs.SetExecute(tmpFile, true);
		}
		MoveTempFile(tmpFile, f, cachedParent);
	}

	private File WriteTempFile(File f, File parentDir, string gitPath, DirCacheCheckout.CheckoutMetadata metadata, DirCacheCheckout.StreamSupplier inputStream) {
		File tmpFile = CreateTempFile(f, parentDir);
		try {
			using (OutputStream @out = limiter.WrapOutputStream(new FileOutputStream(tmpFile)))
			{
				DirCacheCheckout.GetContent(cache.Repository, gitPath, metadata, inputStream, options, @out);
			}
		}
		catch (System.Exception t) {
			try {
				FileUtils.Delete(tmpFile, FileUtils.SKIP_MISSING);
			}
			catch (System.IO.IOException cleanupEx) {
				t.AddSuppressed(cleanupEx);
			}
			throw t;
		}
		return tmpFile;
	}

	private void MoveTempFile(File tmpFile, File f, FileModeCache.CacheItem cachedParent) {
		try {
			bool isDir = Files.IsDirectory(f.ToPath(), LinkOption.NOFOLLOW_LINKS);
			if (recursiveDelete && isDir) {
				FileUtils.Delete(f, FileUtils.RECURSIVE);
			}
			if (cache.Repository.IsWorkTreeCaseInsensitive && !isDir) {
				// We cannot rely on rename via Files.move() to work correctly
				// if the target exists in a case variant. For instance with JDK
				// 17 on Mac OS, the existing case-variant name is kept. On
				// Windows 11 it would work and use the name given in 'f'.
				FileUtils.Delete(f, FileUtils.SKIP_MISSING);
			}
			FileUtils.Rename(tmpFile, f, StandardCopyOption.ATOMIC_MOVE);
			cachedParent.Remove(f.GetName());
		}
		catch (System.IO.IOException e) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().renameFileFailed, tmpFile.GetPath(), f.GetPath()), e);
		}
		finally {
			if (tmpFile.Exists()) {
				FileUtils.Delete(tmpFile);
			}
		}
	}

	/// <summary>
	/// Creates a temp file starting with the prefix "._" followed by the name of
	/// the given file, truncated to a maximum of 50 characters if necessary. The
	/// temp file is created in the given parent directory. If the last character
	/// of the truncated name is a high surrogate, it is removed to avoid
	/// creating an invalid file name. Some filesystems have a limit of 255 bytes
	/// for file names, hence the truncation to 50 characters to allow for the
	/// "._" prefix and potential multi-byte characters.
	/// </summary>
	/// <param name="f">file to create a temp file for</param>
	/// <param name="parentDir">parent directory in which to create the temp file</param>
	/// <returns>the temp file created</returns>
	/// <exception cref="System.IO.IOException">if an I/O error occurs while creating the temp file</exception>
	private File CreateTempFile(File f, File parentDir) {
		int MAXLENGTH = 50;
		string name = f.GetName();
		if (name.Length > MAXLENGTH) {
			if (Character.IsHighSurrogate(name[MAXLENGTH - 1])) {
				name = name.SubstringTo(0, MAXLENGTH - 1);
			}
			else {
				name = name.SubstringTo(0, MAXLENGTH);
			}
		}
		return File.CreateTempFile("._" + name, null, parentDir);
		//$NON-NLS-1$
	}

	private static bool MayShrinkDuringCheckout(DirCacheCheckout.CheckoutMetadata metadata) {
		return metadata.smudgeFilterCommand != null || metadata.eolStreamType == CoreConfig.EolStreamType.TEXT_LF || metadata.eolStreamType == CoreConfig.EolStreamType.AUTO_LF;
	}

	private static long GetBlobSize(ObjectReader reader, ObjectId blobId) {
		long rawSize = reader.GetObjectSize(blobId, Constants.OBJ_BLOB);
		if (rawSize < 0L) {
			throw new CorruptObjectException(blobId, JGitText.Get().corruptObjectNegativeSize);
		}
		return rawSize;
	}
}
