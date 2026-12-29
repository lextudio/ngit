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

/*
 * File Utilities
 */
public class FileUtils {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FileUtils));

	private static readonly Random RNG = new Random();

	/*
	 * Option to delete given {@code File}
	 */
	public const int NONE = 0;

	/*
	 * Option to recursively delete given {@code File}
	 */
	public const int RECURSIVE = 1;

	/*
	 * Option to retry deletion if not successful
	 */
	public const int RETRY = 2;

	/*
	 * Option to skip deletion if file doesn't exist
	 */
	public const int SKIP_MISSING = 4;

	/*
	 * Option not to throw exceptions when a deletion finally doesn't succeed.
	 * @since 2.0
	 */
	public const int IGNORE_ERRORS = 8;

	/*
	 * Option to only delete empty directories. This option can be combined with
	 * {@link #RECURSIVE}
	 *
	 * @since 3.0
	 */
	public const int EMPTY_DIRECTORIES_ONLY = 16;

	/*
	 * Safe conversion from {@link java.io.File} to {@link java.nio.file.Path}.
	 *
	 * @param f
	 *            {@code File} to be converted to {@code Path}
	 * @return the path represented by the file
	 * @throws java.io.IOException
	 *             in case the path represented by the file is not valid (
	 *             {@link java.nio.file.InvalidPathException})
	 * @since 4.10
	 */
	public static Path ToPath(File f) {
		try {
			return f.ToPath();
		}
		catch (InvalidPathException ex) {
			throw new System.IO.IOException(Throwables.TextOf(ex), ex);
		}
	}

	/*
	 * Delete file or empty folder
	 *
	 * @param f
	 *            {@code File} to be deleted
	 * @throws java.io.IOException
	 *             if deletion of {@code f} fails. This may occur if {@code f}
	 *             didn't exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to delete the same file.
	 */
	public static void Delete(File f) {
		Delete(f, NONE);
	}

	/*
	 * Delete file or folder
	 *
	 * @param f
	 *            {@code File} to be deleted
	 * @param options
	 *            deletion options, {@code RECURSIVE} for recursive deletion of
	 *            a subtree, {@code RETRY} to retry when deletion failed.
	 *            Retrying may help if the underlying file system doesn't allow
	 *            deletion of files being read by another thread.
	 * @throws java.io.IOException
	 *             if deletion of {@code f} fails. This may occur if {@code f}
	 *             didn't exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to delete the same file.
	 *             This exception is not thrown when IGNORE_ERRORS is set.
	 */
	public static void Delete(File f, int options) {
		FS fs = FS.DETECTED;
		if ((options & SKIP_MISSING) != 0 && !fs.Exists(f)) {
			return;
		}
		if ((options & RECURSIVE) != 0 && fs.IsDirectory(f)) {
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
		if ((options & EMPTY_DIRECTORIES_ONLY) != 0) {
			if (f.IsDirectory()) {
				delete = true;
			}
			else if ((options & IGNORE_ERRORS) == 0) {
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
					HandleDeleteException(f, e, options, SKIP_MISSING | IGNORE_ERRORS);
					return;
				}
				catch (System.IO.FileNotFoundException e) {
					HandleDeleteException(f, e, options, SKIP_MISSING | IGNORE_ERRORS);
					return;
				}
				catch (DirectoryNotEmptyException e) {
					HandleDeleteException(f, e, options, IGNORE_ERRORS);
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
			if ((options & RETRY) != 0) {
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
			HandleDeleteException(f, t, options, IGNORE_ERRORS);
		}
	}

	private static void HandleDeleteException(File f, System.IO.IOException e, int allOptions, int checkOptions) {
		if (e != null && (allOptions & checkOptions) == 0) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().deleteFileFailed, f.GetAbsolutePath()), e);
		}
	}

	/*
	 * Rename a file or folder. If the rename fails and if we are running on a
	 * filesystem where it makes sense to repeat a failing rename then repeat
	 * the rename operation up to 9 times with 100ms sleep time between two
	 * calls. Furthermore if the destination exists and is directory hierarchy
	 * with only directories in it, the whole directory hierarchy will be
	 * deleted. If the target represents a non-empty directory structure, empty
	 * subdirectories within that structure may or may not be deleted even if
	 * the method fails. Furthermore if the destination exists and is a file
	 * then the file will be deleted and then the rename is retried.
	 * <p>
	 * This operation is <em>not</em> atomic.
	 *
	 * @see FS#retryFailedLockFileCommit()
	 * @param src
	 *            the old {@code File}
	 * @param dst
	 *            the new {@code File}
	 * @throws java.io.IOException
	 *             if the rename has failed
	 * @since 3.0
	 */
	public static void Rename(File src, File dst) {
		Rename(src, dst, StandardCopyOption.REPLACE_EXISTING);
	}

	/*
	 * Rename a file or folder using the passed
	 * {@link java.nio.file.CopyOption}s. If the rename fails and if we are
	 * running on a filesystem where it makes sense to repeat a failing rename
	 * then repeat the rename operation up to 9 times with 100ms sleep time
	 * between two calls. Furthermore if the destination exists and is a
	 * directory hierarchy with only directories in it, the whole directory
	 * hierarchy will be deleted. If the target represents a non-empty directory
	 * structure, empty subdirectories within that structure may or may not be
	 * deleted even if the method fails. Furthermore if the destination exists
	 * and is a file then the file will be replaced if
	 * {@link java.nio.file.StandardCopyOption#REPLACE_EXISTING} has been set.
	 * If {@link java.nio.file.StandardCopyOption#ATOMIC_MOVE} has been set the
	 * rename will be done atomically or fail with an
	 * {@link java.nio.file.AtomicMoveNotSupportedException}
	 *
	 * @param src
	 *            the old file
	 * @param dst
	 *            the new file
	 * @param options
	 *            options to pass to
	 *            {@link java.nio.file.Files#move(java.nio.file.Path, java.nio.file.Path, CopyOption...)}
	 * @throws java.nio.file.AtomicMoveNotSupportedException
	 *             if file cannot be moved as an atomic file system operation
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.1
	 */
	public static void Rename(File src, File dst, params CopyOption[] options) {
		int attempts = FS.DETECTED.RetryFailedLockFileCommit() ? 10 : 1;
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
							Delete(dst, EMPTY_DIRECTORIES_ONLY | RECURSIVE);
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

	/*
	 * Creates the directory named by this abstract pathname.
	 *
	 * @param d
	 *            directory to be created
	 * @throws java.io.IOException
	 *             if creation of {@code d} fails. This may occur if {@code d}
	 *             did exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to create the same
	 *             directory.
	 */
	public static void Mkdir(File d) {
		Mkdir(d, false);
	}

	/*
	 * Creates the directory named by this abstract pathname.
	 *
	 * @param d
	 *            directory to be created
	 * @param skipExisting
	 *            if {@code true} skip creation of the given directory if it
	 *            already exists in the file system
	 * @throws java.io.IOException
	 *             if creation of {@code d} fails. This may occur if {@code d}
	 *             did exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to create the same
	 *             directory.
	 */
	public static void Mkdir(File d, bool skipExisting) {
		if (!d.Mkdir()) {
			if (skipExisting && d.IsDirectory()) {
				return;
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().mkDirFailed, d.GetAbsolutePath()));
		}
	}

	/*
	 * Creates the directory named by this abstract pathname, including any
	 * necessary but nonexistent parent directories. Note that if this operation
	 * fails it may have succeeded in creating some of the necessary parent
	 * directories.
	 *
	 * @param d
	 *            directory to be created
	 * @throws java.io.IOException
	 *             if creation of {@code d} fails. This may occur if {@code d}
	 *             did exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to create the same
	 *             directory.
	 */
	public static void Mkdirs(File d) {
		Mkdirs(d, false);
	}

	/*
	 * Creates the directory named by this abstract pathname, including any
	 * necessary but nonexistent parent directories. Note that if this operation
	 * fails it may have succeeded in creating some of the necessary parent
	 * directories.
	 *
	 * @param d
	 *            directory to be created
	 * @param skipExisting
	 *            if {@code true} skip creation of the given directory if it
	 *            already exists in the file system
	 * @throws java.io.IOException
	 *             if creation of {@code d} fails. This may occur if {@code d}
	 *             did exist when the method was called. This can therefore
	 *             cause java.io.IOExceptions during race conditions when
	 *             multiple concurrent threads all try to create the same
	 *             directory.
	 */
	public static void Mkdirs(File d, bool skipExisting) {
		if (!d.Mkdirs()) {
			if (skipExisting && d.IsDirectory()) {
				return;
			}
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().mkDirsFailed, d.GetAbsolutePath()));
		}
	}

	/*
	 * Atomically creates a new, empty file named by this abstract pathname if
	 * and only if a file with this name does not yet exist. The check for the
	 * existence of the file and the creation of the file if it does not exist
	 * are a single operation that is atomic with respect to all other
	 * filesystem activities that might affect the file.
	 * <p>
	 * Note: this method should not be used for file-locking, as the resulting
	 * protocol cannot be made to work reliably. The
	 * {@link java.nio.channels.FileLock} facility should be used instead.
	 *
	 * @param f
	 *            the file to be created
	 * @throws java.io.IOException
	 *             if the named file already exists or if an I/O error occurred
	 */
	public static void CreateNewFile(File f) {
		if (!f.CreateNewFile()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().createNewFileFailed, f));
		}
	}

	/*
	 * Create a symbolic link
	 *
	 * @param path
	 *            the path of the symbolic link to create
	 * @param target
	 *            the target of the symbolic link
	 * @return the path to the symbolic link
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.2
	 */
	public static Path CreateSymLink(File path, string target) {
		Path nioPath = ToPath(path);
		if (Files.Exists(nioPath, LinkOption.NOFOLLOW_LINKS)) {
			BasicFileAttributes attrs = Files.ReadAttributes<BasicFileAttributes>(nioPath, typeof(BasicFileAttributes), LinkOption.NOFOLLOW_LINKS);
			if (attrs.IsRegularFile() || attrs.IsSymbolicLink()) {
				Delete(path);
			}
			else {
				Delete(path, EMPTY_DIRECTORIES_ONLY | RECURSIVE);
			}
		}
		if (SystemReader.GetInstance().IsWindows()) {
			target = target.Replace('/', '\\');
		}
		Path nioTarget = ToPath(new File(target));
		return Files.CreateSymbolicLink(nioPath, nioTarget);
	}

	/*
	 * Read target path of the symlink.
	 *
	 * @param path
	 *            a {@link java.io.File} object.
	 * @return target path of the symlink, or null if it is not a symbolic link
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.0
	 */
	public static string ReadSymLink(File path) {
		Path nioPath = ToPath(path);
		Path target = Files.ReadSymbolicLink(nioPath);
		string targetString = target.ToString();
		if (SystemReader.GetInstance().IsWindows()) {
			targetString = targetString.Replace('\\', '/');
		}
		else if (SystemReader.GetInstance().IsMacOS()) {
			targetString = Normalizer.Normalize(Strings.Chars(targetString), Normalizer.Form.NFC);
		}
		return targetString;
	}

	/*
	 * Create a temporary directory.
	 *
	 * @param prefix
	 *            prefix string
	 * @param suffix
	 *            suffix string
	 * @param dir
	 *            The parent dir, can be null to use system default temp dir.
	 * @return the temp dir created.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.4
	 */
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

	/*
	 * Expresses <code>other</code> as a relative file path from
	 * <code>base</code>. File-separator and case sensitivity are based on the
	 * current file system.
	 *
	 * See also
	 * {@link org.eclipse.jgit.util.FileUtils#relativizePath(String, String, String, boolean)}.
	 *
	 * @param base
	 *            Base path
	 * @param other
	 *            Destination path
	 * @return Relative path from <code>base</code> to <code>other</code>
	 * @since 4.8
	 */
	public static string RelativizeNativePath(string @base, string other) {
		return FS.DETECTED.Relativize(@base, other);
	}

	/*
	 * Expresses <code>other</code> as a relative file path from
	 * <code>base</code>. File-separator and case sensitivity are based on Git's
	 * internal representation of files (which matches Unix).
	 *
	 * See also
	 * {@link org.eclipse.jgit.util.FileUtils#relativizePath(String, String, String, boolean)}.
	 *
	 * @param base
	 *            Base path
	 * @param other
	 *            Destination path
	 * @return Relative path from <code>base</code> to <code>other</code>
	 * @since 4.8
	 */
	public static string RelativizeGitPath(string @base, string other) {
		return RelativizePath(@base, other, "/", false);
		//$NON-NLS-1$
	}

	/*
	 * Expresses <code>other</code> as a relative file path from <code>base</code>
	 * <p>
	 * For example, if called with the two following paths :
	 *
	 * <pre>
	 * <code>base = "c:\\Users\\jdoe\\eclipse\\git\\project"</code>
	 * <code>other = "c:\\Users\\jdoe\\eclipse\\git\\another_project\\pom.xml"</code>
	 * </pre>
	 *
	 * This will return "..\\another_project\\pom.xml".
	 *
	 * <p>
	 * <b>Note</b> that this will return the empty String if <code>base</code>
	 * and <code>other</code> are equal.
	 * </p>
	 *
	 * @param base
	 *            The path against which <code>other</code> should be
	 *            relativized. This will be assumed to denote the path to a
	 *            folder and not a file.
	 * @param other
	 *            The path that will be made relative to <code>base</code>.
	 * @param dirSeparator
	 *            A string that separates components of the path. In practice, this is "/" or "\\".
	 * @param caseSensitive
	 *            Whether to consider differently-cased directory names as distinct
	 * @return A relative path that, when resolved against <code>base</code>,
	 *         will yield the original <code>other</code>.
	 * @since 4.8
	 */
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

	/*
	 * Determine if an IOException is a stale NFS file handle
	 *
	 * @param ioe
	 *            an {@link java.io.IOException} object.
	 * @return a boolean true if the IOException is a stale NFS file handle
	 * @since 4.1
	 */
	public static bool IsStaleFileHandle(System.IO.IOException ioe) {
		string msg = ioe.Message;
		return msg != null && msg.ToLowerCase(Locale.ROOT).Matches("stale .*file .*handle");
		//$NON-NLS-1$
	}

	/*
	 * Determine if a throwable or a cause in its causal chain is a stale NFS
	 * file handle
	 *
	 * @param throwable
	 *            a {@link java.lang.Throwable} object.
	 * @return a boolean true if the throwable or a cause in its causal chain is
	 *         a stale NFS file handle
	 * @since 4.7
	 */
	public static bool IsStaleFileHandleInCausalChain(System.Exception throwable) {
		while (throwable != null) {
			if (throwable is System.IO.IOException && IsStaleFileHandle((System.IO.IOException)throwable)) {
				return true;
			}
			throwable = throwable.GetCause();
		}
		return false;
	}

	/*
	 * Like a {@link java.util.function.Function} but throwing an
	 * {@link Exception}.
	 *
	 * @param <A>
	 *            input type
	 * @param <B>
	 *            output type
	 * @since 6.2
	 */
	public interface IOFunction<A, B> {
		/*
		 * Performs the function.
		 *
		 * @param t
		 *            input to operate on
		 * @return the output
		 * @throws Exception
		 *             if a problem occurs
		 */
		B Apply(A t);
	}

	public sealed class IOFunctionLambda<A, B>(System.Func<A, B> body) : IOFunction<A, B> {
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

	/*
	 * Invokes the given {@link IOFunction}, performing a limited number of
	 * re-tries if exceptions occur that indicate either a stale NFS file handle
	 * or that indicate that the file may be written concurrently.
	 *
	 * @param <T>
	 *            result type
	 * @param file
	 *            to read
	 * @param reader
	 *            for reading the file and creating an instance of {@code T}
	 * @return the result of the {@code reader}, or {@code null} if the file
	 *         does not exist
	 * @throws Exception
	 *             if a problem occurs
	 * @since 6.2
	 */
	public static T ReadWithRetries<T>(File file, FileUtils.IOFunction<File, T> reader) {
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
						if (LOG.IsDebugEnabled()) {
							LOG.Debug(MessageFormat.Format(JGitText.Get().packedRefsHandleIsStale, Integer.ValueOf(retries)), e);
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

	/*
	 * Check if file is a symlink
	 *
	 * @param file
	 *            the file to be checked if it is a symbolic link
	 * @return {@code true} if the passed file is a symbolic link
	 */
	internal static bool IsSymlink(File file) {
		return Files.IsSymbolicLink(file.ToPath());
	}

	/*
	 * Get last modified timestamp of a file
	 *
	 * @param path
	 *            file path
	 * @return lastModified attribute for given file, not following symbolic
	 *         links
	 */
	internal static Instant LastModifiedInstant(Path path) {
		try {
			return Files.GetLastModifiedTime(path, LinkOption.NOFOLLOW_LINKS).ToInstant();
		}
		catch (NoSuchFileException e) {
			LOG.Debug("Cannot read lastModifiedInstant since path {} does not exist", path);
			return Instant.EPOCH;
		}
		catch (System.IO.IOException e) {
			LOG.Error(MessageFormat.Format(JGitText.Get().readLastModifiedFailed, path), e);
			return Instant.OfEpochMilli(path.ToFile().LastModified());
		}
	}

	/*
	 * Return all the attributes of a file, without following symbolic links.
	 *
	 * @param file
	 *            the file
	 * @return {@link BasicFileAttributes} of the file
	 * @throws IOException
	 *             in case of any I/O errors accessing the file
	 *
	 * @since 4.5.6
	 */
	internal static BasicFileAttributes FileAttributes(File file) {
		return Files.ReadAttributes<BasicFileAttributes>(file.ToPath(), typeof(BasicFileAttributes), LinkOption.NOFOLLOW_LINKS);
	}

	/*
	 * Set the last modified time of a file system object.
	 *
	 * @param path
	 *            file path
	 * @param time
	 *            last modified timestamp of the file
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal static void SetLastModified(Path path, Instant time) {
		Files.SetLastModifiedTime(path, FileTime.From(time));
	}

	/*
	 * Whether the file exists
	 *
	 * @param file
	 *            the file
	 * @return {@code true} if the given file exists, not following symbolic
	 *         links
	 */
	internal static bool Exists(File file) {
		return Files.Exists(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/*
	 * Check if file is hidden (on Windows)
	 *
	 * @param file
	 *            the file
	 * @return {@code true} if the given file is hidden
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal static bool IsHidden(File file) {
		return Files.IsHidden(ToPath(file));
	}

	/*
	 * Set a file hidden (on Windows)
	 *
	 * @param file
	 *            a {@link java.io.File} object.
	 * @param hidden
	 *            a boolean.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.1
	 */
	public static void SetHidden(File file, bool hidden) {
		Files.SetAttribute(ToPath(file), "dos:hidden", Boolean.ValueOf(hidden), LinkOption.NOFOLLOW_LINKS);
	}

	/*
	 * Get file length
	 *
	 * @param file
	 *            a {@link java.io.File}.
	 * @return length of the given file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.1
	 */
	public static long GetLength(File file) {
		Path nioPath = ToPath(file);
		if (Files.IsSymbolicLink(nioPath)) {
			return Files.ReadSymbolicLink(nioPath).ToString().GetBytes(StandardCharsets.UTF_8).Length;
		}
		return Files.Size(nioPath);
	}

	/*
	 * Check if file is directory
	 *
	 * @param file
	 *            the file
	 * @return {@code true} if the given file is a directory, not following
	 *         symbolic links
	 */
	internal static bool IsDirectory(File file) {
		return Files.IsDirectory(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/*
	 * Check if File is a file
	 *
	 * @param file
	 *            the file
	 * @return {@code true} if the given file is a file, not following symbolic
	 *         links
	 */
	internal static bool IsFile(File file) {
		return Files.IsRegularFile(file.ToPath(), LinkOption.NOFOLLOW_LINKS);
	}

	/*
	 * Whether the path is a directory with files in it.
	 *
	 * @param dir
	 *            directory path
	 * @return {@code true} if the given directory path contains files
	 * @throws IOException
	 *             on any I/O errors accessing the path
	 *
	 * @since 5.11
	 */
	public static bool HasFiles(Path dir) {
		using (Stream<Path> stream = Files.List(dir))
		{
			return stream.FindAny().IsPresent();
		}
	}

	/*
	 * Whether the given file can be executed.
	 *
	 * @param file
	 *            a {@link java.io.File} object.
	 * @return {@code true} if the given file can be executed.
	 * @since 4.1
	 */
	public static bool CanExecute(File file) {
		if (!IsFile(file)) {
			return false;
		}
		return Files.IsExecutable(file.ToPath());
	}

	/*
	 * Get basic file attributes
	 *
	 * @param fs
	 *            a {@link org.eclipse.jgit.util.FS} object.
	 * @param file
	 *            the file
	 * @return non null attributes object
	 */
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

	/*
	 * Get file system attributes for the given file.
	 *
	 * @param fs
	 *            a {@link org.eclipse.jgit.util.FS} object.
	 * @param file
	 *            a {@link java.io.File}.
	 * @return file system attributes for the given file.
	 * @since 4.1
	 */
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

	/*
	 * NFC normalize a file (on Mac), otherwise do nothing
	 *
	 * @param file
	 *            a {@link java.io.File}.
	 * @return on Mac: NFC normalized {@link java.io.File}, otherwise the passed
	 *         file
	 * @since 4.1
	 */
	public static File Normalize(File file) {
		if (SystemReader.GetInstance().IsMacOS()) {
			// TODO: Would it be faster to check with isNormalized first
			// assuming normalized paths are much more common
			string normalized = Normalizer.Normalize(Strings.Chars(file.GetPath()), Normalizer.Form.NFC);
			return new File(normalized);
		}
		return file;
	}

	/*
	 * On Mac: get NFC normalized form of given name, otherwise the given name.
	 *
	 * @param name
	 *            a {@link java.lang.String} object.
	 * @return on Mac: NFC normalized form of given name
	 * @since 4.1
	 */
	public static string Normalize(string name) {
		if (SystemReader.GetInstance().IsMacOS()) {
			if (name == null) {
				return null;
			}
			return Normalizer.Normalize(Strings.Chars(name), Normalizer.Form.NFC);
		}
		return name;
	}

	/*
	 * Best-effort variation of {@link java.io.File#getCanonicalFile()}
	 * returning the input file if the file cannot be canonicalized instead of
	 * throwing {@link java.io.IOException}.
	 *
	 * @param file
	 *            to be canonicalized; may be {@code null}
	 * @return canonicalized file, or the unchanged input file if
	 *         canonicalization failed or if {@code file == null}
	 * @throws java.lang.SecurityException
	 *             if {@link java.io.File#getCanonicalFile()} throws one
	 * @since 4.2
	 */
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

	/*
	 * Convert a path to String, replacing separators as necessary.
	 *
	 * @param file
	 *            a {@link java.io.File}.
	 * @return file's path as a String
	 * @since 4.10
	 */
	public static string PathToString(File file) {
		string path = file.GetPath();
		if (SystemReader.GetInstance().IsWindows()) {
			return path.Replace('\\', '/');
		}
		return path;
	}

	/*
	 * Touch the given file
	 *
	 * @param f
	 *            the file to touch
	 * @throws IOException
	 *             if an IO error occurred
	 * @since 5.1.8
	 */
	public static void Touch(Path f) {
		using (FileChannel _ = FileChannel.Open(f, StandardOpenOption.CREATE, StandardOpenOption.APPEND, StandardOpenOption.SYNC))
		{
			// touch
		}
		Files.SetLastModifiedTime(f, FileTime.From(Instant.Now()));
	}

	/*
	 * Compute a delay in a {@code min..max} interval with random jitter.
	 *
	 * @param last
	 *            amount of delay waited before the last attempt. This is used
	 *            to seed the next delay interval. Should be 0 if there was no
	 *            prior delay.
	 * @param min
	 *            shortest amount of allowable delay between attempts.
	 * @param max
	 *            longest amount of allowable delay between attempts.
	 * @return new amount of delay to wait before the next attempt.
	 *
	 * @since 5.6
	 */
	public static long Delay(long last, long min, long max) {
		long r = JavaMath.Max(0, last * 3 - min);
		if (r > 0) {
			int c = (int)JavaMath.Min(r + 1, Integer.MAX_VALUE);
			r = RNG.NextInt(c);
		}
		return JavaMath.Max(JavaMath.Min(min + r, max), min);
	}
}
