/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;

/// <summary>Caches when a file was last read, making it possible to detect future edits.</summary>
/// <remarks>
/// <para>
/// This object tracks the last modified time of a file. Later during an
/// invocation of <see cref="FileSnapshot.IsModified"/> the object will return true if the
/// file may have been modified and should be re-read from disk.
/// </para><para>
/// A snapshot does not "live update" when the underlying filesystem changes.
/// Callers must poll for updates by periodically invoking
/// <see cref="FileSnapshot.IsModified"/>.
/// </para><para>
/// To work around the "racy git" problem (where a file may be modified multiple
/// times within the granularity of the filesystem modification clock) this class
/// may return true from isModified(File) if the last modification time of the
/// file is less than 3 seconds ago.</para>
/// </remarks>
public class FileSnapshot {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(FileSnapshot));

	/// <summary>
	/// An unknown file size.
	///
	/// This value is used when a comparison needs to happen purely on the lastUpdate.
	/// </summary>
	[Sharpen.JavaName("UNKNOWN_SIZE")] public const long UnknownSize = -1;

	[Sharpen.JavaName("UNKNOWN_TIME")] private static readonly Instant UnknownTime = Instant.OfEpochMilli(-1);

	[Sharpen.JavaName("MISSING_FILEKEY")] private static readonly object MissingFilekey = new object();

	private static readonly DateTimeFormatter dateFmt = DateTimeFormatter.OfPattern("yyyy-MM-dd HH:mm:ss.nnnnnnnnn").WithLocale(Locale.GetDefault()).WithZone(ZoneId.SystemDefault());

	/// <summary>A FileSnapshot that is considered to always be modified.</summary>
	/// <remarks>
	/// This instance is useful for application code that wants to lazily read a
	/// file, but only after <see cref="FileSnapshot.IsModified"/> gets invoked. The returned
	/// snapshot contains only invalid status information.
	/// </remarks>
	[Sharpen.JavaName("DIRTY")] public static readonly FileSnapshot Dirty = new FileSnapshot(UnknownTime, UnknownTime, UnknownSize, Duration.ZERO, MissingFilekey);

	internal sealed class FileSnapshot_1 : FileSnapshot {
		internal FileSnapshot_1(Instant base0_, Instant base1_, long base2_, Duration base3_, object base4_) : base(base0_, base1_, base2_, base3_, base4_) {
		}

		public override bool IsModified(File path) {
			return FS.Detected.Exists(path);
		}
	}

	/// <summary>A FileSnapshot that is clean if the file does not exist.</summary>
	/// <remarks>
	/// This instance is useful if the application wants to consider a missing
	/// file to be clean. <see cref="FileSnapshot.IsModified"/> will return false if the file
	/// path does not exist.
	/// </remarks>
	[Sharpen.JavaName("MISSING_FILE")] public static readonly FileSnapshot MissingFile = new FileSnapshot_1(Instant.EPOCH, Instant.EPOCH, 0, Duration.ZERO, MissingFilekey);

	/// <summary>Record a snapshot for a specific file path.</summary>
	/// <param name="path">
	/// the path to later remember. The path's current status
	///            information is saved.
	/// </param>
	/// <returns>the snapshot.</returns>
	/// <remarks>This method should be invoked before the file is accessed.</remarks>
	public static FileSnapshot Save(File path) {
		return new FileSnapshot(path);
	}

	/// <summary>
	/// Record a snapshot for a specific file path without using config file to
	/// get filesystem timestamp resolution.
	/// </summary>
	/// <param name="path">
	/// the path to later remember. The path's current status
	///            information is saved.
	/// </param>
	/// <returns>the snapshot.</returns>
	/// <remarks>
	/// This method should be invoked before the file is accessed. It is used by
	/// FileBasedConfig to avoid endless recursion.
	/// </remarks>
	public static FileSnapshot SaveNoConfig(File path) {
		return new FileSnapshot(path, false);
	}

	private static object GetFileKey(BasicFileAttributes fileAttributes) {
		object fileKey = fileAttributes.FileKey();
		return fileKey == null ? MissingFilekey : fileKey;
	}

	/// <summary>
	/// Record a snapshot for a file for which the last modification time is
	/// already known.
	/// </summary>
	/// <param name="modified">the last modification time of the file</param>
	/// <returns>the snapshot.</returns>
	/// <remarks>
	/// <para>
	/// This method should be invoked before the file is accessed.
	/// </para><para>
	/// Note that this method cannot rely on measuring file timestamp resolution
	/// to avoid racy git issues caused by finite file timestamp resolution since
	/// it's unknown in which filesystem the file is located. Hence the worst
	/// case fallback for timestamp resolution is used.</para>
	/// </remarks>
	public static FileSnapshot Save(Instant modified) {
		Instant read = Instant.Now();
		return new FileSnapshot(read, modified, UnknownSize, FS.FileStoreAttributes.FallbackTimestampResolution, MissingFilekey);
	}

	/// <summary>Last observed modification time of the path.</summary>
	private readonly Instant lastModified;

	/// <summary>Last wall-clock time the path was read.</summary>
	private volatile Instant lastRead;

	/// <summary>True once <c>lastRead</c> is far later than <c>lastModified</c>.</summary>
	private bool cannotBeRacilyClean;

	/// <summary>
	/// Underlying file-system size in bytes.
	///
	/// When set to <see cref="FileSnapshot.UnknownSize"/> the size is not considered for modification checks.
	/// </summary>
	private readonly long size;

	/// <summary>measured FileStore attributes</summary>
	private FS.FileStoreAttributes fileStoreAttributeCache;

	/// <summary>
	/// if <c>true</c> read filesystem time resolution from configuration file
	/// otherwise use fallback resolution
	/// </summary>
	private bool useConfig;

	/// <summary>
	/// Object that uniquely identifies the given file, or <c>null</c> if a file key is not available
	/// </summary>
	private readonly object fileKey;

	private readonly File file;

	/// <summary>Record a snapshot for a specific file path.</summary>
	/// <param name="file">
	/// the path to remember meta data for. The path's current status
	///            information is saved.
	/// </param>
	/// <remarks>This method should be invoked before the file is accessed.</remarks>
	protected internal FileSnapshot(File file) : this(file, true) {
	}

	/// <summary>Record a snapshot for a specific file path.</summary>
	/// <param name="file">
	/// the path to remember meta data for. The path's current status
	///            information is saved.
	/// </param>
	/// <param name="useConfig">
	/// if <c>true</c> read filesystem time resolution from
	///            configuration file otherwise use fallback resolution
	/// </param>
	/// <remarks>This method should be invoked before the file is accessed.</remarks>
	protected internal FileSnapshot(File file, bool useConfig) {
		this.file = file;
		this.lastRead = Instant.Now();
		this.useConfig = useConfig;
		BasicFileAttributes fileAttributes = null;
		try {
			fileAttributes = GetFileAttributes(file);
		}
		catch (NoSuchElementException e) {
			this.lastModified = Instant.EPOCH;
			this.size = 0L;
			this.fileKey = MissingFilekey;
			return;
		}
		this.lastModified = fileAttributes.LastModifiedTime().ToInstant();
		this.size = fileAttributes.Size();
		this.fileKey = GetFileKey(fileAttributes);
		if (Log.IsDebugEnabled()) {
			Log.Debug("file={}, create new FileSnapshot: lastRead={}, lastModified={}, size={}, fileKey={}", file, dateFmt.Format(lastRead), dateFmt.Format(lastModified), Long.ValueOf(size), fileKey.ToString());
		}
	}

	private FileSnapshot(Instant read, Instant modified, long size, Duration fsTimestampResolution, object fileKey) {
		this.file = null;
		this.lastRead = read;
		this.lastModified = modified;
		this.fileStoreAttributeCache = new FS.FileStoreAttributes(fsTimestampResolution);
		this.size = size;
		this.fileKey = fileKey;
	}

	private bool sizeChanged;

	private bool fileKeyChanged;

	private bool lastModifiedChanged;

	private bool wasRacyClean;

	private long delta;

	private long racyThreshold;

	/// <summary>Get time of last snapshot update</summary>
	/// <returns>time of last snapshot update</returns>
	public virtual Instant LastModifiedInstant() {
		return lastModified;
	}

	/// <summary>Get file size in bytes of last snapshot update</summary>
	/// <returns>file size in bytes of last snapshot update</returns>
	public virtual long Size() {
		return size;
	}

	/// <summary>Check if the path may have been modified since the snapshot was saved.</summary>
	/// <param name="path">the path the snapshot describes.</param>
	/// <returns>true if the path needs to be read again.</returns>
	public virtual bool IsModified(File path) {
		Instant currLastModified;
		long currSize;
		object currFileKey;
		try {
			BasicFileAttributes fileAttributes = GetFileAttributes(path);
			currLastModified = fileAttributes.LastModifiedTime().ToInstant();
			currSize = fileAttributes.Size();
			currFileKey = GetFileKey(fileAttributes);
		}
		catch (NoSuchElementException e) {
			currLastModified = Instant.EPOCH;
			currSize = 0L;
			currFileKey = MissingFilekey;
		}
		sizeChanged = IsSizeChanged(currSize);
		if (sizeChanged) {
			return true;
		}
		fileKeyChanged = IsFileKeyChanged(currFileKey);
		if (fileKeyChanged) {
			return true;
		}
		lastModifiedChanged = IsModified(currLastModified);
		if (lastModifiedChanged) {
			return true;
		}
		return false;
	}

	/// <summary>Update this snapshot when the content hasn't changed.</summary>
	/// <param name="other">the other snapshot.</param>
	/// <remarks>
	/// If the caller gets true from <see cref="FileSnapshot.IsModified"/>, re-reads the
	/// content, discovers the content is identical, and
	/// <see cref="FileSnapshot.Equals"/> is true, it can use
	/// <see cref="FileSnapshot.SetClean"/> to make a future
	/// <see cref="FileSnapshot.IsModified"/> return false. The logic goes something like
	/// this:
	///
	/// <code>
	/// if (snapshot.isModified(path)) {
	///  FileSnapshot other = FileSnapshot.save(path);
	///  Content newContent = ...;
	///  if (oldContent.equals(newContent) &amp;&amp; snapshot.equals(other))
	///      snapshot.setClean(other);
	/// }
	/// </code>
	/// </remarks>
	public virtual void SetClean(FileSnapshot other) {
		Instant now = other.lastRead;
		if (!IsRacyClean(now)) {
			cannotBeRacilyClean = true;
		}
		lastRead = now;
	}

	/// <summary>Wait until this snapshot's file can't be racy anymore</summary>
	/// <exception cref="System.Threading.ThreadInterruptedException">if sleep was interrupted</exception>
	public virtual void WaitUntilNotRacy() {
		long timestampResolution = FileStoreAttributeCache().FsTimestampResolution.ToNanos();
		while (IsRacyClean(Instant.Now())) {
			TimeUnit.NANOSECONDS.Sleep(timestampResolution);
		}
	}

	/// <summary>Compare two snapshots to see if they cache the same information.</summary>
	/// <param name="other">the other snapshot.</param>
	/// <returns>true if the two snapshots share the same information.</returns>
	public virtual bool Equals(FileSnapshot other) {
		bool sizeEq = size == UnknownSize || other.size == UnknownSize || size == other.size;
		return lastModified.Equals(other.lastModified) && sizeEq && Objects.Equals(fileKey, other.fileKey);
	}

	public override bool Equals(object obj) {
		if ((object)this == (object)obj) {
			return true;
		}
		if (obj == null) {
			return false;
		}
		if (!(obj is FileSnapshot)) {
			return false;
		}
		FileSnapshot other = (FileSnapshot)obj;
		return Equals(other);
	}

	public override int GetHashCode() {
		return Objects.Hash(lastModified, Long.ValueOf(size), fileKey);
	}

	/// <summary>Whether #isModified(File) found the file size changed</summary>
	/// <returns><c>true</c> if #isModified(File) found the file size changed</returns>
	internal virtual bool WasSizeChanged() {
		return sizeChanged;
	}

	/// <summary>Whether #isModified(File) found the file key changed</summary>
	/// <returns><c>true</c> if #isModified(File) found the file key changed</returns>
	internal virtual bool WasFileKeyChanged() {
		return fileKeyChanged;
	}

	/// <summary>Whether #isModified(File) found the file's lastModified changed</summary>
	/// <returns>
	/// <c>true</c> if #isModified(File) found the file's lastModified
	///         changed
	/// </returns>
	internal virtual bool WasLastModifiedChanged() {
		return lastModifiedChanged;
	}

	/// <summary>Whether #isModified(File) detected that lastModified is racily clean</summary>
	/// <returns>
	/// <c>true</c> if #isModified(File) detected that lastModified is
	///         racily clean
	/// </returns>
	internal virtual bool WasLastModifiedRacilyClean() {
		return wasRacyClean;
	}

	/// <summary>
	/// Get the delta in nanoseconds between lastModified and lastRead during
	/// last racy check
	/// </summary>
	/// <returns>
	/// the delta in nanoseconds between lastModified and lastRead during
	///         last racy check
	/// </returns>
	public virtual long LastDelta() {
		return delta;
	}

	/// <summary>Get the racyLimitNanos threshold in nanoseconds during last racy check</summary>
	/// <returns>
	/// the racyLimitNanos threshold in nanoseconds during last racy
	///         check
	/// </returns>
	public virtual long LastRacyThreshold() {
		return racyThreshold;
	}

	public override string ToString() {
		if (this == Dirty) {
			return "DIRTY";
		}
		if (this == MissingFile) {
			return "MISSING_FILE";
		}
		return "FileSnapshot[modified: " + dateFmt.Format(lastModified) + ", read: " + dateFmt.Format(lastRead) + ", size:" + size + ", fileKey: " + fileKey + "]";
	}

	private bool IsRacyClean(Instant read) {
		racyThreshold = EffectiveRacyThreshold;
		delta = Duration.Between(lastModified, read).ToNanos();
		wasRacyClean = delta <= racyThreshold;
		if (Log.IsDebugEnabled()) {
			Log.Debug("file={}, isRacyClean={}, read={}, lastModified={}, delta={} ns, racy<={} ns", file, Boolean.ValueOf(wasRacyClean), dateFmt.Format(read), dateFmt.Format(lastModified), Long.ValueOf(delta), Long.ValueOf(racyThreshold));
		}
		return wasRacyClean;
	}

	private long EffectiveRacyThreshold {
		get {
			long timestampResolution = FileStoreAttributeCache().FsTimestampResolution.ToNanos();
			long minRacyInterval = FileStoreAttributeCache().MinimalRacyInterval.ToNanos();
			long max = JavaMath.Max(timestampResolution, minRacyInterval);
			// safety margin: factor 2.5 below 100ms otherwise 1.25
			return max < 100_000_000L ? max * 5 / 2 : max * 5 / 4;
		}
	}

	private bool IsModified(Instant currLastModified) {
		// Any difference indicates the path was modified.
		lastModifiedChanged = !lastModified.Equals(currLastModified);
		if (lastModifiedChanged) {
			if (Log.IsDebugEnabled()) {
				Log.Debug("file={}, lastModified changed from {} to {}", file, dateFmt.Format(lastModified), dateFmt.Format(currLastModified));
			}
			return true;
		}
		// We have already determined the last read was far enough
		// after the last modification that any new modifications
		// are certain to change the last modified time.
		if (cannotBeRacilyClean) {
			Log.Debug("file={}, cannot be racily clean", file);
			//$NON-NLS-1$
			return false;
		}
		if (!IsRacyClean(lastRead)) {
			// Our last read should have marked cannotBeRacilyClean,
			// but this thread may not have seen the change. The read
			// of the volatile field lastRead should have fixed that.
			Log.Debug("file={}, is unmodified", file);
			//$NON-NLS-1$
			return false;
		}
		// We last read this path too close to its last observed
		// modification time. We may have missed a modification.
		// Scan again, to ensure we still see the same state.
		Log.Debug("file={}, is racily clean", file);
		//$NON-NLS-1$
		return true;
	}

	private bool IsFileKeyChanged(object currFileKey) {
		bool changed = currFileKey != MissingFilekey && !currFileKey.Equals(fileKey);
		if (changed) {
			Log.Debug("file={}, FileKey changed from {} to {}", file, fileKey, currFileKey);
		}
		return changed;
	}

	private bool IsSizeChanged(long currSize) {
		bool changed = (currSize != UnknownSize) && (currSize != size);
		if (changed) {
			Log.Debug("file={}, size changed from {} to {} bytes", file, Long.ValueOf(size), Long.ValueOf(currSize));
		}
		return changed;
	}

	private FS.FileStoreAttributes FileStoreAttributeCache() {
		if (fileStoreAttributeCache == null) {
			fileStoreAttributeCache = useConfig ? FS.GetFileStoreAttributes(file.ToPath().GetParent()) : FS.FileStoreAttributes.FallbackFilestoreAttributes;
		}
		return fileStoreAttributeCache;
	}

	private static BasicFileAttributes GetFileAttributes(File path) {
		try {
			try {
				return FS.Detected.FileAttributes(path);
			}
			catch (System.IO.IOException e) {
				if (!FileUtils.IsStaleFileHandle(e)) {
					throw e;
				}
			}
		}
		catch (NoSuchFileException e) {
			// ignore
		}
		catch (FileSystemException e) {
			string msg = e.Message;
			if (!msg.EndsWithOrdinal("Not a directory")) {
				//$NON-NLS-1$
				Log.Error(msg, e);
			}
		}
		catch (System.IO.IOException e) {
			Log.Error(e.Message, e);
		}
		throw new NoSuchElementException(path.ToString());
	}
}
