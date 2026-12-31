/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2010, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2010, Jens Baumgart <jens.baumgart@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/// <summary>File Utilities</summary>
public class FileUtils {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FileUtils));

	[Sharpen.JavaName("RNG")] private static readonly Random Rng = new Random();

	/// <summary>Option to delete given <c>File</c></summary>
	[Sharpen.JavaName("NONE")] public const int None = 0;

	/// <summary>Option to recursively delete given <c>File</c></summary>
	[Sharpen.JavaName("RECURSIVE")] public const int Recursive = 1;

	/// <summary>Option to retry deletion if not successful</summary>
	[Sharpen.JavaName("RETRY")] public const int Retry = 2;

	/// <summary>Option to skip deletion if file doesn't exist</summary>
	[Sharpen.JavaName("SKIP_MISSING")] public const int SkipMissing = 4;

	/// <summary>Option not to throw exceptions when a deletion finally doesn't succeed.</summary>
	[Sharpen.JavaName("IGNORE_ERRORS")] public const int IgnoreErrors = 8;

	/// <summary>
	/// Option to only delete empty directories. This option can be combined with
	/// <see cref="FileUtils.Recursive"/>
	/// </summary>
	[Sharpen.JavaName("EMPTY_DIRECTORIES_ONLY")] public const int EmptyDirectoriesOnly = 16;

	/// <summary>Safe conversion from <c>java.io.File</c> to <c>java.nio.file.Path</c>.</summary>
	/// <param name="f"><c>File</c> to be converted to <c>Path</c></param>
	/// <returns>the path represented by the file</returns>
	/// <exception cref="System.IO.IOException">
	/// in case the path represented by the file is not valid (
	///             <c>java.nio.file.InvalidPathException</c>)
	/// </exception>
	public static Path ToPath(File f) {
		try {
			return f.ToPath();
		}
		catch (InvalidPathException ex) {
			throw new System.IO.IOException(Throwables.TextOf(ex), ex);
		}
	}

	/// <summary>Delete file or empty folder</summary>
	/// <param name="f"><c>File</c> to be deleted</param>
	/// <exception cref="System.IO.IOException">
	/// if deletion of <c>f</c> fails. This may occur if <c>f</c>
	///             didn't exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to delete the same file.
	/// </exception>
	public static void Delete(File f) {
		Delete(f, None);
	}

	/// <summary>Delete file or folder</summary>
	/// <param name="f"><c>File</c> to be deleted</param>
	/// <param name="options">
	/// deletion options, <c>RECURSIVE</c> for recursive deletion of
	///            a subtree, <c>RETRY</c> to retry when deletion failed.
	///            Retrying may help if the underlying file system doesn't allow
	///            deletion of files being read by another thread.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// if deletion of <c>f</c> fails. This may occur if <c>f</c>
	///             didn't exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to delete the same file.
	///             This exception is not thrown when IGNORE_ERRORS is set.
	/// </exception>
	public static void Delete(File f, int options) {
		FS fs = FS.Detected;
		if ((options & SkipMissing) != 0 && !fs.Exists(f)) {
			return;
		}
		if ((options & Recursive) != 0 && fs.IsDirectory(f)) {
			File[] items = f.ListFiles();
			if (items != null) {
				List<File> files = new ArrayList<File>();
				List<File> dirs = new ArrayList<File>();
				foreach (File c in items) {
					if (c.IsFile()) {
						files.Add(c);
					}
					else {
						dirs.Add(c);
					}
				}
				// Try to delete files first, otherwise options
				// EMPTY_DIRECTORIES_ONLY|RECURSIVE will delete empty
				// directories before aborting, depending on order.
				foreach (File file in files) {
					Delete(file, options);
				}
				foreach (File d in dirs) {
					Delete(d, options);
				}
			}
		}
		bool delete = false;
		if ((options & EmptyDirectoriesOnly) != 0) {
			if (f.IsDirectory()) {
				delete = true;
			}
			else if ((options & IgnoreErrors) == 0) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().deleteFileFailed, f.GetAbsolutePath()));
			}
		}
		else {
			delete = true;
		}
		if (delete) {
			System.IO.IOException t = null;
			Path p = f.ToPath();
			bool tryAgain;
			do {
				tryAgain = false;
				try {
					Files.Delete(p);
					return;
				}
				catch (NoSuchFileException e) {
					HandleDeleteException(f, e, options, SkipMissing | IgnoreErrors);
					return;
				}
				catch (System.IO.FileNotFoundException e) {
					HandleDeleteException(f, e, options, SkipMissing | IgnoreErrors);
					return;
				}
				catch (DirectoryNotEmptyException e) {
					HandleDeleteException(f, e, options, IgnoreErrors);
					return;
				}
				catch (System.IO.IOException e) {
					if (!f.CanWrite()) {
						tryAgain = f.SetWritable(true);
					}
					if (!tryAgain) {
						t = e;
					}
				}
			} while (tryAgain);
			if ((options & Retry) != 0) {
				for (int i = 1; i < 10; i++) {
					try {
						Thread.Sleep(100);
					}
					catch (System.Threading.ThreadInterruptedException ex) {
						// ignore
					}
					try {
						Files.DeleteIfExists(p);
						return;
					}
					catch (System.IO.IOException e) {
						t = e;
					}
				}
			}
			HandleDeleteException(f, t, options, IgnoreErrors);
		}
	}

	private static void HandleDeleteException(File f, System.IO.IOException e, int allOptions, int checkOptions) {
		if (e != null && (allOptions & checkOptions) == 0) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().deleteFileFailed, f.GetAbsolutePath()), e);
		}
	}

	/// <summary>
	/// Rename a file or folder. If the rename fails and if we are running on a
	/// filesystem where it makes sense to repeat a failing rename then repeat
	/// the rename operation up to 9 times with 100ms sleep time between two
	/// calls. Furthermore if the destination exists and is directory hierarchy
	/// with only directories in it, the whole directory hierarchy will be
	/// deleted. If the target represents a non-empty directory structure, empty
	/// subdirectories within that structure may or may not be deleted even if
	/// the method fails. Furthermore if the destination exists and is a file
	/// then the file will be deleted and then the rename is retried.
	/// </summary>
	/// <seealso cref="FS.RetryFailedLockFileCommit"/>
	/// <param name="src">the old <c>File</c></param>
	/// <param name="dst">the new <c>File</c></param>
	/// <exception cref="System.IO.IOException">if the rename has failed</exception>
	/// <remarks>This operation is not atomic.</remarks>
	public static void Rename(File src, File dst) {
		Rename(src, dst, StandardCopyOption.REPLACE_EXISTING);
	}

	/// <summary>
	/// Rename a file or folder using the passed
	/// <c>java.nio.file.CopyOption</c>s. If the rename fails and if we are
	/// running on a filesystem where it makes sense to repeat a failing rename
	/// then repeat the rename operation up to 9 times with 100ms sleep time
	/// between two calls. Furthermore if the destination exists and is a
	/// directory hierarchy with only directories in it, the whole directory
	/// hierarchy will be deleted. If the target represents a non-empty directory
	/// structure, empty subdirectories within that structure may or may not be
	/// deleted even if the method fails. Furthermore if the destination exists
	/// and is a file then the file will be replaced if
	/// <c>java.nio.file.StandardCopyOption.REPLACE_EXISTING</c> has been set.
	/// If <c>java.nio.file.StandardCopyOption.ATOMIC_MOVE</c> has been set the
	/// rename will be done atomically or fail with an
	/// <c>java.nio.file.AtomicMoveNotSupportedException</c>
	/// </summary>
	/// <param name="src">the old file</param>
	/// <param name="dst">the new file</param>
	/// <param name="options">
	/// options to pass to
	///            <c>java.nio.file.Files.move(java.nio.file.Path, java.nio.file.Path, CopyOption...)</c>
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Throws <c>java.nio.file.AtomicMoveNotSupportedException</c> if file cannot be moved as an atomic file system operation
	/// </remarks>
	public static void Rename(File src, File dst, params CopyOption[] options) {
		int attempts = FS.Detected.RetryFailedLockFileCommit() ? 10 : 1;
		System.IO.IOException finalError = null;
		while (--attempts >= 0) {
			try {
				Files.Move(ToPath(src), ToPath(dst), options);
				return;
			}
			catch (AtomicMoveNotSupportedException e) {
				throw e;
			}
			catch (System.IO.IOException e) {
				if (attempts == 0) {
					// Only delete on the last attempt.
					try {
						if (!dst.Delete()) {
							Delete(dst, EmptyDirectoriesOnly | Recursive);
						}
						// On *nix there is no try, you do or do not
						Files.Move(ToPath(src), ToPath(dst), options);
						return;
					}
					catch (System.IO.IOException e2) {
						e2.AddSuppressed(e);
						finalError = e2;
					}
				}
			}
			if (attempts > 0) {
				try {
					Thread.Sleep(100);
				}
				catch (System.Threading.ThreadInterruptedException e) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().renameFileFailed, src.GetAbsolutePath(), dst.GetAbsolutePath()), e);
				}
			}
		}
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().renameFileFailed, src.GetAbsolutePath(), dst.GetAbsolutePath()), finalError);
	}

	/// <summary>Creates the directory named by this abstract pathname.</summary>
	/// <param name="d">directory to be created</param>
	/// <exception cref="System.IO.IOException">
	/// if creation of <c>d</c> fails. This may occur if <c>d</c>
	///             did exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to create the same
	///             directory.
	/// </exception>
	public static void Mkdir(File d) {
		Mkdir(d, false);
	}

	/// <summary>Creates the directory named by this abstract pathname.</summary>
	/// <param name="d">directory to be created</param>
	/// <param name="skipExisting">
	/// if <c>true</c> skip creation of the given directory if it
	///            already exists in the file system
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// if creation of <c>d</c> fails. This may occur if <c>d</c>
	///             did exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to create the same
	///             directory.
	/// </exception>
	public static void Mkdir(File d, bool skipExisting) {
		if (!d.Mkdir()) {
			if (skipExisting && d.IsDirectory()) {
				return;
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().mkDirFailed, d.GetAbsolutePath()));
		}
	}

	/// <summary>
	/// Creates the directory named by this abstract pathname, including any
	/// necessary but nonexistent parent directories. Note that if this operation
	/// fails it may have succeeded in creating some of the necessary parent
	/// directories.
	/// </summary>
	/// <param name="d">directory to be created</param>
	/// <exception cref="System.IO.IOException">
	/// if creation of <c>d</c> fails. This may occur if <c>d</c>
	///             did exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to create the same
	///             directory.
	/// </exception>
	public static void Mkdirs(File d) {
		Mkdirs(d, false);
	}

	/// <summary>
	/// Creates the directory named by this abstract pathname, including any
	/// necessary but nonexistent parent directories. Note that if this operation
	/// fails it may have succeeded in creating some of the necessary parent
	/// directories.
	/// </summary>
	/// <param name="d">directory to be created</param>
	/// <param name="skipExisting">
	/// if <c>true</c> skip creation of the given directory if it
	///            already exists in the file system
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// if creation of <c>d</c> fails. This may occur if <c>d</c>
	///             did exist when the method was called. This can therefore
	///             cause java.io.IOExceptions during race conditions when
	///             multiple concurrent threads all try to create the same
	///             directory.
	/// </exception>
	public static void Mkdirs(File d, bool skipExisting) {
		if (!d.Mkdirs()) {
			if (skipExisting && d.IsDirectory()) {
				return;
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().mkDirsFailed, d.GetAbsolutePath()));
		}
	}

	/// <summary>
	/// Atomically creates a new, empty file named by this abstract pathname if
	/// and only if a file with this name does not yet exist. The check for the
	/// existence of the file and the creation of the file if it does not exist
	/// are a single operation that is atomic with respect to all other
	/// filesystem activities that might affect the file.
	/// </summary>
	/// <param name="f">the file to be created</param>
	/// <exception cref="System.IO.IOException">if the named file already exists or if an I/O error occurred</exception>
	/// <remarks>
	/// Note: this method should not be used for file-locking, as the resulting
	/// protocol cannot be made to work reliably. The
	/// <c>java.nio.channels.FileLock</c> facility should be used instead.
	/// </remarks>
	public static void CreateNewFile(File f) {
		if (!f.CreateNewFile()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().createNewFileFailed, f));
		}
	}

	/// <summary>Create a symbolic link</summary>
	/// <param name="path">the path of the symbolic link to create</param>
	/// <param name="target">the target of the symbolic link</param>
	/// <returns>the path to the symbolic link</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static Path CreateSymLink(File path, string target) {
		Path nioPath = ToPath(path);
		if (Files.Exists(nioPath, LinkOption.NOFOLLOW_LINKS)) {
			BasicFileAttributes attrs = Files.ReadAttributes<BasicFileAttributes>(nioPath, typeof(BasicFileAttributes), LinkOption.NOFOLLOW_LINKS);
			if (attrs.IsRegularFile() || attrs.IsSymbolicLink()) {
				Delete(path);
			}
			else {
				Delete(path, EmptyDirectoriesOnly | Recursive);
			}
		}
		if (SystemReader.GetInstance().IsWindows) {
			target = target.Replace('/', '\\');
		}
		Path nioTarget = ToPath(new File(target));
		return Files.CreateSymbolicLink(nioPath, nioTarget);
	}

	/// <summary>Read target path of the symlink.</summary>
	/// <param name="path">a <c>java.io.File</c> object.</param>
	/// <returns>target path of the symlink, or null if it is not a symbolic link</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static string ReadSymLink(File path) {
		Path nioPath = ToPath(path);
		Path target = Files.ReadSymbolicLink(nioPath);
		string targetString = target.ToString();
		if (SystemReader.GetInstance().IsWindows) {
			targetString = targetString.Replace('\\', '/');
		}
		else if (SystemReader.GetInstance().IsMacOS) {
			targetString = Normalizer.Normalize(Strings.Chars(targetString), Normalizer.Form.NFC);
		}
		return targetString;
	}

	/// <summary>Create a temporary directory.</summary>
	/// <param name="prefix">prefix string</param>
	/// <param name="suffix">suffix string</param>
	/// <param name="dir">The parent dir, can be null to use system default temp dir.</param>
	/// <returns>the temp dir created.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static File CreateTempDir(string prefix, string suffix, File dir) {
		int RETRIES = 1;
		// When something bad happens, retry once.
		for (int i = 0; i < RETRIES; i++) {
			File tmp = File.CreateTempFile(prefix, suffix, dir);
			if (!tmp.Delete()) {
				continue;
			}
			if (!tmp.Mkdir()) {
				continue;
			}
			return tmp;
		}
		throw new System.IO.IOException(JGitText.Get().cannotCreateTempDir);
	}

	/// <summary>
	/// Expresses <c>other</c> as a relative file path from
	/// <c>base</c>. File-separator and case sensitivity are based on the
	/// current file system.
	///
	/// See also
	/// <see cref="FileUtils.RelativizePath"/>.
	/// </summary>
	/// <param name="base">Base path</param>
	/// <param name="other">Destination path</param>
	/// <returns>Relative path from <c>base</c> to <c>other</c></returns>
	public static string RelativizeNativePath(string @base, string other) {
		return FS.Detected.Relativize(@base, other);
	}

	/// <summary>
	/// Expresses <c>other</c> as a relative file path from
	/// <c>base</c>. File-separator and case sensitivity are based on Git's
	/// internal representation of files (which matches Unix).
	///
	/// See also
	/// <see cref="FileUtils.RelativizePath"/>.
	/// </summary>
	/// <param name="base">Base path</param>
	/// <param name="other">Destination path</param>
	/// <returns>Relative path from <c>base</c> to <c>other</c></returns>
	public static string RelativizeGitPath(string @base, string other) {
		return RelativizePath(@base, other, "/", false);
		//$NON-NLS-1$
	}

	/// <summary>Expresses <c>other</c> as a relative file path from <c>base</c></summary>
	/// <param name="base">
	/// The path against which <c>other</c> should be
	///            relativized. This will be assumed to denote the path to a
	///            folder and not a file.
	/// </param>
	/// <param name="other">The path that will be made relative to <c>base</c>.</param>
	/// <param name="dirSeparator">A string that separates components of the path. In practice, this is "/" or "\\".</param>
	/// <param name="caseSensitive">Whether to consider differently-cased directory names as distinct</param>
	/// <returns>
	/// A relative path that, when resolved against <c>base</c>,
	///         will yield the original <c>other</c>.
	/// </returns>
	/// <remarks>
	/// <para>
	/// For example, if called with the two following paths :
	///
	/// <code>
	/// base = "c:\\Users\\jdoe\\eclipse\\git\\project"
	/// other = "c:\\Users\\jdoe\\eclipse\\git\\another_project\\pom.xml"
	/// </code>
	///
	/// This will return "..\\another_project\\pom.xml".
	///
	/// </para><para>
	/// Note that this will return the empty String if <c>base</c>
	/// and <c>other</c> are equal.
	/// </para>
	/// </remarks>
	public static string RelativizePath(string @base, string other, string dirSeparator, bool caseSensitive) {
		if (@base.Equals(other)) {
			return "";
		}
		//$NON-NLS-1$
		string[] baseSegments = @base.SplitRegex(Pattern.Quote(dirSeparator));
		string[] otherSegments = other.SplitRegex(Pattern.Quote(dirSeparator));
		int commonPrefix = 0;
		while (commonPrefix < baseSegments.Length && commonPrefix < otherSegments.Length) {
			if (caseSensitive && baseSegments[commonPrefix].Equals(otherSegments[commonPrefix])) {
				commonPrefix++;
			}
			else if (!caseSensitive && baseSegments[commonPrefix].EqualsIgnoreCase(otherSegments[commonPrefix])) {
				commonPrefix++;
			}
			else {
				break;
			}
		}
		StringBuilder builder = new StringBuilder();
		for (int i = commonPrefix; i < baseSegments.Length; i++) {
			builder.Append("..").Append(dirSeparator);
		}
		//$NON-NLS-1$
		for (int i = commonPrefix; i < otherSegments.Length; i++) {
			builder.Append(otherSegments[i]);
			if (i < otherSegments.Length - 1) {
				builder.Append(dirSeparator);
			}
		}
		return builder.ToString();
	}

	/// <summary>Determine if an IOException is a stale NFS file handle</summary>
	/// <param name="ioe">an <see cref="System.IO.IOException"/> object.</param>
	/// <returns>a boolean true if the IOException is a stale NFS file handle</returns>
	public static bool IsStaleFileHandle(System.IO.IOException ioe) {
		string msg = ioe.Message;
		return msg != null && msg.ToLowerCase(Locale.ROOT).Matches("stale .*file .*handle");
		//$NON-NLS-1$
	}

	/// <summary>
	/// Determine if a throwable or a cause in its causal chain is a stale NFS
	/// file handle
	/// </summary>
	/// <param name="throwable">a <c>java.lang.Throwable</c> object.</param>
	/// <returns>
	/// a boolean true if the throwable or a cause in its causal chain is
	///         a stale NFS file handle
	/// </returns>
	public static bool IsStaleFileHandleInCausalChain(System.Exception throwable) {
		while (throwable != null) {
			if (throwable is System.IO.IOException && IsStaleFileHandle((System.IO.IOException)throwable)) {
				return true;
			}
			throwable = throwable.GetCause();
		}
		return false;
	}

	/// <summary>
	/// Like a <c>java.util.function.Function</c> but throwing an
	/// <see cref="System.Exception"/>.
	/// </summary>
	/// <typeparam name="A">input type</typeparam>
	/// <typeparam name="B">output type</typeparam>
	[Sharpen.JavaName("IOFunction")]
	public interface IIOFunction<A, B> {
		/// <summary>Performs the function.</summary>
		/// <param name="t">input to operate on</param>
		/// <returns>the output</returns>
		/// <exception cref="System.Exception">if a problem occurs</exception>
		B Apply(A t);
	}

	public sealed class IOFunctionLambda<A, B>(System.Func<A, B> body) : IIOFunction<A, B> {
		public B Apply(A a0) {
			return body(a0);
		}
	}

	private static void BackOff(long delay, System.IO.IOException cause) {
		try {
			Thread.Sleep(delay);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			System.IO.IOException interruption = new InterruptedIOException();
			interruption.InitCause(e);
			interruption.AddSuppressed(cause);
			Thread.CurrentThread().Interrupt();
			// Re-set flag
			throw interruption;
		}
	}

	/// <summary>
	/// Invokes the given <see cref="FileUtils.IIOFunction{A,B}"/>, performing a limited number of
	/// re-tries if exceptions occur that indicate either a stale NFS file handle
	/// or that indicate that the file may be written concurrently.
	/// </summary>
	/// <typeparam name="T">result type</typeparam>
	/// <param name="file">to read</param>
	/// <param name="reader">for reading the file and creating an instance of <c>T</c></param>
	/// <returns>
	/// the result of the <c>reader</c>, or <c>null</c> if the file
	///         does not exist
	/// </returns>
	/// <exception cref="System.Exception">if a problem occurs</exception>
	public static T ReadWithRetries<T>(File file, FileUtils.IIOFunction<File, T> reader) {
		int maxStaleRetries = 5;
		int retries = 0;
		long backoff = 50;
		while (true) {
			try {
				try {
					return reader.Apply(file);
				}
				catch (System.IO.IOException e) {
					if (IsStaleFileHandleInCausalChain(e) && retries < maxStaleRetries) {
						if (Log.IsDebugEnabled()) {
							Log.Debug(MessageFormat.Format(JGitText.Get().packedRefsHandleIsStale, Integer.ValueOf(retries)), e);
						}
						retries++;
						continue;
					}
					throw e;
				}
			}
			catch (System.IO.FileNotFoundException noFile) {
				if (!file.IsFile()) {
					return default;
				}
				// Probably Windows and some other thread is writing the file
				// concurrently.
				if (backoff > 1000) {
					throw noFile;
				}
				BackOff(backoff, noFile);
				backoff *= 2;
				// 50, 100, 200, 400, 800 ms
			}
		}
	}

	/// <summary>Check if file is a symlink</summary>
	/// <param name="file">the file to be checked if it is a symbolic link</param>
	/// <returns><c>true</c> if the passed file is a symbolic link</returns>
	internal static bool IsSymlink(File file) {
		return Files.IsSymbolicLink(file.ToPath());
	}

	/// <summary>Get last modified timestamp of a file</summary>
	/// <param name="path">file path</param>
	/// <returns>
	/// lastModified attribute for given file, not following symbolic
	///         links
	/// </returns>
	internal static Instant LastModifiedInstant(Path path) {
		try {
			return Files.GetLastModifiedTime(path, LinkOption.NOFOLLOW_LINKS).ToInstant();
		}
		catch (NoSuchFileException e) {
			Log.Debug("Cannot read lastModifiedInstant since path {} does not exist", path);
			return Instant.EPOCH;
		}
		catch (System.IO.IOException e) {
			Log.Error(MessageFormat.Format(JGitText.Get().readLastModifiedFailed, path), e);
			return Instant.OfEpochMilli(path.ToFile().LastModified());
		}
	}

	/// <summary>Return all the attributes of a file, without following symbolic links.</summary>
	/// <param name="file">the file</param>
	/// <returns><c>BasicFileAttributes</c> of the file</returns>
	/// <exception cref="System.IO.IOException">in case of any I/O errors accessing the file</exception>
	internal static BasicFileAttributes FileAttributes(File file) {
		return Files.ReadAttributes<BasicFileAttributes>(file.ToPath(), typeof(BasicFileAttributes), LinkOption.NOFOLLOW_LINKS);
	}

	/// <summary>Set the last modified time of a file system object.</summary>
	/// <param name="path">file path</param>
	/// <param name="time">last modified timestamp of the file</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal static void SetLastModified(Path path, Instant time) {
		Files.SetLastModifiedTime(path, FileTime.From(time));
	}

	/// <summary>Whether the file exists</summary>
	/// <param name="file">the file</param>
	/// <returns>
	/// <c>true</c> if the given file exists, not following symbolic
	///         links
	/// </returns>
	internal static bool Exists(File file) {
		return Files.Exists(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/// <summary>Check if file is hidden (on Windows)</summary>
	/// <param name="file">the file</param>
	/// <returns><c>true</c> if the given file is hidden</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal static bool IsHidden(File file) {
		return Files.IsHidden(ToPath(file));
	}

	/// <summary>Set a file hidden (on Windows)</summary>
	/// <param name="file">a <c>java.io.File</c> object.</param>
	/// <param name="hidden">a boolean.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static void SetHidden(File file, bool hidden) {
		Files.SetAttribute(ToPath(file), "dos:hidden", Boolean.ValueOf(hidden), LinkOption.NOFOLLOW_LINKS);
	}

	/// <summary>Get file length</summary>
	/// <param name="file">a <c>java.io.File</c>.</param>
	/// <returns>length of the given file</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static long GetLength(File file) {
		Path nioPath = ToPath(file);
		if (Files.IsSymbolicLink(nioPath)) {
			return Files.ReadSymbolicLink(nioPath).ToString().GetBytes(StandardCharsets.UTF_8).Length;
		}
		return Files.Size(nioPath);
	}

	/// <summary>Check if file is directory</summary>
	/// <param name="file">the file</param>
	/// <returns>
	/// <c>true</c> if the given file is a directory, not following
	///         symbolic links
	/// </returns>
	internal static bool IsDirectory(File file) {
		return Files.IsDirectory(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/// <summary>Check if File is a file</summary>
	/// <param name="file">the file</param>
	/// <returns>
	/// <c>true</c> if the given file is a file, not following symbolic
	///         links
	/// </returns>
	internal static bool IsFile(File file) {
		return Files.IsRegularFile(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/// <summary>Whether the path is a directory with files in it.</summary>
	/// <param name="dir">directory path</param>
	/// <returns><c>true</c> if the given directory path contains files</returns>
	/// <exception cref="System.IO.IOException">on any I/O errors accessing the path</exception>
	public static bool HasFiles(Path dir) {
		using (Stream<Path> stream = Files.List(dir))
		{
			return stream.FindAny().IsPresent();
		}
	}

	/// <summary>Whether the given file can be executed.</summary>
	/// <param name="file">a <c>java.io.File</c> object.</param>
	/// <returns><c>true</c> if the given file can be executed.</returns>
	public static bool CanExecute(File file) {
		if (!IsFile(file)) {
			return false;
		}
		return Files.IsExecutable(file.ToPath());
	}

	/// <summary>Get basic file attributes</summary>
	/// <param name="fs">a <see cref="FS"/> object.</param>
	/// <param name="file">the file</param>
	/// <returns>non null attributes object</returns>
	internal static FS.Attributes GetFileAttributesBasic(FS fs, File file) {
		try {
			Path nioPath = ToPath(file);
			BasicFileAttributes readAttributes = nioPath.GetFileSystem().Provider().GetFileAttributeView<BasicFileAttributeView>(nioPath, typeof(BasicFileAttributeView), LinkOption.NOFOLLOW_LINKS).ReadAttributes();
			FS.Attributes attributes = new FS.Attributes(fs, file, true, readAttributes.IsDirectory(), fs.SupportsExecute() ? file.CanExecute() : false, readAttributes.IsSymbolicLink(), readAttributes.IsRegularFile(), readAttributes.CreationTime().ToMillis(), readAttributes.LastModifiedTime().ToInstant(), readAttributes.IsSymbolicLink() ? Constants.Encode(ReadSymLink(file)).Length : readAttributes.Size());
			return attributes;
		}
		catch (System.IO.IOException e) {
			return new FS.Attributes(file, fs);
		}
	}

	/// <summary>Get file system attributes for the given file.</summary>
	/// <param name="fs">a <see cref="FS"/> object.</param>
	/// <param name="file">a <c>java.io.File</c>.</param>
	/// <returns>file system attributes for the given file.</returns>
	public static FS.Attributes GetFileAttributesPosix(FS fs, File file) {
		try {
			Path nioPath = ToPath(file);
			PosixFileAttributes readAttributes = nioPath.GetFileSystem().Provider().GetFileAttributeView<PosixFileAttributeView>(nioPath, typeof(PosixFileAttributeView), LinkOption.NOFOLLOW_LINKS).ReadAttributes();
			FS.Attributes attributes = new FS.Attributes(fs, file, true, readAttributes.IsDirectory(), readAttributes.Permissions().Contains(PosixFilePermission.OWNER_EXECUTE), readAttributes.IsSymbolicLink(), readAttributes.IsRegularFile(), readAttributes.CreationTime().ToMillis(), readAttributes.LastModifiedTime().ToInstant(), readAttributes.Size());
			return attributes;
		}
		catch (System.IO.IOException e) {
			return new FS.Attributes(file, fs);
		}
	}

	/// <summary>NFC normalize a file (on Mac), otherwise do nothing</summary>
	/// <param name="file">a <c>java.io.File</c>.</param>
	/// <returns>
	/// on Mac: NFC normalized <c>java.io.File</c>, otherwise the passed
	///         file
	/// </returns>
	public static File Normalize(File file) {
		if (SystemReader.GetInstance().IsMacOS) {
			// TODO: Would it be faster to check with isNormalized first
			// assuming normalized paths are much more common
			string normalized = Normalizer.Normalize(Strings.Chars(file.GetPath()), Normalizer.Form.NFC);
			return new File(normalized);
		}
		return file;
	}

	/// <summary>On Mac: get NFC normalized form of given name, otherwise the given name.</summary>
	/// <param name="name">a <c>java.lang.String</c> object.</param>
	/// <returns>on Mac: NFC normalized form of given name</returns>
	public static string Normalize(string name) {
		if (SystemReader.GetInstance().IsMacOS) {
			if (name == null) {
				return null;
			}
			return Normalizer.Normalize(Strings.Chars(name), Normalizer.Form.NFC);
		}
		return name;
	}

	/// <summary>
	/// Best-effort variation of <c>java.io.File.getCanonicalFile()</c>
	/// returning the input file if the file cannot be canonicalized instead of
	/// throwing <see cref="System.IO.IOException"/>.
	/// </summary>
	/// <param name="file">to be canonicalized; may be <c>null</c></param>
	/// <returns>
	/// canonicalized file, or the unchanged input file if
	///         canonicalization failed or if <c>file == null</c>
	/// </returns>
	/// <exception cref="System.Security.SecurityException">if <c>java.io.File.getCanonicalFile()</c> throws one</exception>
	public static File Canonicalize(File file) {
		if (file == null) {
			return null;
		}
		try {
			return file.GetCanonicalFile();
		}
		catch (System.IO.IOException e) {
			return file;
		}
	}

	/// <summary>Convert a path to String, replacing separators as necessary.</summary>
	/// <param name="file">a <c>java.io.File</c>.</param>
	/// <returns>file's path as a String</returns>
	public static string PathToString(File file) {
		string path = file.GetPath();
		if (SystemReader.GetInstance().IsWindows) {
			return path.Replace('\\', '/');
		}
		return path;
	}

	/// <summary>Touch the given file</summary>
	/// <param name="f">the file to touch</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static void Touch(Path f) {
		using (FileChannel _ = FileChannel.Open(f, StandardOpenOption.CREATE, StandardOpenOption.APPEND, StandardOpenOption.SYNC))
		{
			// touch
		}
		Files.SetLastModifiedTime(f, FileTime.From(Instant.Now()));
	}

	/// <summary>Compute a delay in a <c>min..max</c> interval with random jitter.</summary>
	/// <param name="last">
	/// amount of delay waited before the last attempt. This is used
	///            to seed the next delay interval. Should be 0 if there was no
	///            prior delay.
	/// </param>
	/// <param name="min">shortest amount of allowable delay between attempts.</param>
	/// <param name="max">longest amount of allowable delay between attempts.</param>
	/// <returns>new amount of delay to wait before the next attempt.</returns>
	public static long Delay(long last, long min, long max) {
		long r = JavaMath.Max(0, last * 3 - min);
		if (r > 0) {
			int c = (int)JavaMath.Min(r + 1, Integer.MAX_VALUE);
			r = Rng.NextInt(c);
		}
		return JavaMath.Max(JavaMath.Min(min + r, max), min);
	}
}
