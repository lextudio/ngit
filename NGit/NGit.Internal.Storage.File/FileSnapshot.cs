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

/*
 * Caches when a file was last read, making it possible to detect future edits.
 * <p>
 * This object tracks the last modified time of a file. Later during an
 * invocation of {@link #isModified(File)} the object will return true if the
 * file may have been modified and should be re-read from disk.
 * <p>
 * A snapshot does not "live update" when the underlying filesystem changes.
 * Callers must poll for updates by periodically invoking
 * {@link #isModified(File)}.
 * <p>
 * To work around the "racy git" problem (where a file may be modified multiple
 * times within the granularity of the filesystem modification clock) this class
 * may return true from isModified(File) if the last modification time of the
 * file is less than 3 seconds ago.
 */
public class FileSnapshot {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FileSnapshot));

	/*
	 * An unknown file size.
	 *
	 * This value is used when a comparison needs to happen purely on the lastUpdate.
	 */
	public const long UNKNOWN_SIZE = -1;

	private static readonly Instant UNKNOWN_TIME = Instant.OfEpochMilli(-1);

	private static readonly object MISSING_FILEKEY = new object();

	private static readonly DateTimeFormatter dateFmt = DateTimeFormatter.OfPattern("yyyy-MM-dd HH:mm:ss.nnnnnnnnn").WithLocale(Locale.GetDefault()).WithZone(ZoneId.SystemDefault());

	/*
	 * A FileSnapshot that is considered to always be modified.
	 * <p>
	 * This instance is useful for application code that wants to lazily read a
	 * file, but only after {@link #isModified(File)} gets invoked. The returned
	 * snapshot contains only invalid status information.
	 */
	public static readonly FileSnapshot DIRTY = new FileSnapshot(UNKNOWN_TIME, UNKNOWN_TIME, UNKNOWN_SIZE, Duration.ZERO, MISSING_FILEKEY);

	internal sealed class FileSnapshot_1 : FileSnapshot {
		internal FileSnapshot_1(Instant base0_, Instant base1_, long base2_, Duration base3_, object base4_) : base(base0_, base1_, base2_, base3_, base4_) {
		}

		public override bool IsModified(File path) {
			return FS.DETECTED.Exists(path);
		}
	}

	/*
	 * A FileSnapshot that is clean if the file does not exist.
	 * <p>
	 * This instance is useful if the application wants to consider a missing
	 * file to be clean. {@link #isModified(File)} will return false if the file
	 * path does not exist.
	 */
	public static readonly FileSnapshot MISSING_FILE = new FileSnapshot_1(Instant.EPOCH, Instant.EPOCH, 0, Duration.ZERO, MISSING_FILEKEY);

	/*
	 * Record a snapshot for a specific file path.
	 * <p>
	 * This method should be invoked before the file is accessed.
	 *
	 * @param path
	 *            the path to later remember. The path's current status
	 *            information is saved.
	 * @return the snapshot.
	 */
	public static FileSnapshot Save(File path) {
		return new FileSnapshot(path);
	}

	/*
	 * Record a snapshot for a specific file path without using config file to
	 * get filesystem timestamp resolution.
	 * <p>
	 * This method should be invoked before the file is accessed. It is used by
	 * FileBasedConfig to avoid endless recursion.
	 *
	 * @param path
	 *            the path to later remember. The path's current status
	 *            information is saved.
	 * @return the snapshot.
	 */
	public static FileSnapshot SaveNoConfig(File path) {
		return new FileSnapshot(path, false);
	}

	private static object GetFileKey(BasicFileAttributes fileAttributes) {
		object fileKey = fileAttributes.FileKey();
		return fileKey == null ? MISSING_FILEKEY : fileKey;
	}

	/*
	 * Record a snapshot for a file for which the last modification time is
	 * already known.
	 * <p>
	 * This method should be invoked before the file is accessed.
	 * <p>
	 * Note that this method cannot rely on measuring file timestamp resolution
	 * to avoid racy git issues caused by finite file timestamp resolution since
	 * it's unknown in which filesystem the file is located. Hence the worst
	 * case fallback for timestamp resolution is used.
	 *
	 * @param modified
	 *            the last modification time of the file
	 * @return the snapshot.
	 */
	public static FileSnapshot Save(Instant modified) {
		Instant read = Instant.Now();
		return new FileSnapshot(read, modified, UNKNOWN_SIZE, FS.FileStoreAttributes.FALLBACK_TIMESTAMP_RESOLUTION, MISSING_FILEKEY);
	}

	/* Last observed modification time of the path. */
	private readonly Instant lastModified;

	/* Last wall-clock time the path was read. */
	private volatile Instant lastRead;

	/* True once {@link #lastRead} is far later than {@link #lastModified}. */
	private bool cannotBeRacilyClean;

	/* Underlying file-system size in bytes.
	 *
	 * When set to {@link #UNKNOWN_SIZE} the size is not considered for modification checks. */
	private readonly long size;

	/* measured FileStore attributes */
	private FS.FileStoreAttributes fileStoreAttributeCache;

	/*
	 * if {@code true} read filesystem time resolution from configuration file
	 * otherwise use fallback resolution
	 */
	private bool useConfig;

	/*
	 * Object that uniquely identifies the given file, or {@code
	 * null} if a file key is not available
	 */
	private readonly object fileKey;

	private readonly File file;

	/*
	 * Record a snapshot for a specific file path.
	 * <p>
	 * This method should be invoked before the file is accessed.
	 *
	 * @param file
	 *            the path to remember meta data for. The path's current status
	 *            information is saved.
	 */
	protected internal FileSnapshot(File file) : this(file, true) {
	}

	/*
	 * Record a snapshot for a specific file path.
	 * <p>
	 * This method should be invoked before the file is accessed.
	 *
	 * @param file
	 *            the path to remember meta data for. The path's current status
	 *            information is saved.
	 * @param useConfig
	 *            if {@code true} read filesystem time resolution from
	 *            configuration file otherwise use fallback resolution
	 */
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
			this.fileKey = MISSING_FILEKEY;
			return;
		}
		this.lastModified = fileAttributes.LastModifiedTime().ToInstant();
		this.size = fileAttributes.Size();
		this.fileKey = GetFileKey(fileAttributes);
		if (LOG.IsDebugEnabled()) {
			LOG.Debug("file={}, create new FileSnapshot: lastRead={}, lastModified={}, size={}, fileKey={}", file, dateFmt.Format(lastRead), dateFmt.Format(lastModified), Long.ValueOf(size), fileKey.ToString());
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

	/*
	 * Get time of last snapshot update
	 *
	 * @return time of last snapshot update
	 */
	public virtual Instant LastModifiedInstant() {
		return lastModified;
	}

	/*
	 * Get file size in bytes of last snapshot update
	 *
	 * @return file size in bytes of last snapshot update
	 */
	public virtual long Size() {
		return size;
	}

	/*
	 * Check if the path may have been modified since the snapshot was saved.
	 *
	 * @param path
	 *            the path the snapshot describes.
	 * @return true if the path needs to be read again.
	 */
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
			currFileKey = MISSING_FILEKEY;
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

	/*
	 * Update this snapshot when the content hasn't changed.
	 * <p>
	 * If the caller gets true from {@link #isModified(File)}, re-reads the
	 * content, discovers the content is identical, and
	 * {@link #equals(FileSnapshot)} is true, it can use
	 * {@link #setClean(FileSnapshot)} to make a future
	 * {@link #isModified(File)} return false. The logic goes something like
	 * this:
	 *
	 * <pre>
	 * if (snapshot.isModified(path)) {
	 *  FileSnapshot other = FileSnapshot.save(path);
	 *  Content newContent = ...;
	 *  if (oldContent.equals(newContent) &amp;&amp; snapshot.equals(other))
	 *      snapshot.setClean(other);
	 * }
	 * </pre>
	 *
	 * @param other
	 *            the other snapshot.
	 */
	public virtual void SetClean(FileSnapshot other) {
		Instant now = other.lastRead;
		if (!IsRacyClean(now)) {
			cannotBeRacilyClean = true;
		}
		lastRead = now;
	}

	/*
	 * Wait until this snapshot's file can't be racy anymore
	 *
	 * @throws InterruptedException
	 *             if sleep was interrupted
	 */
	public virtual void WaitUntilNotRacy() {
		long timestampResolution = FileStoreAttributeCache().GetFsTimestampResolution().ToNanos();
		while (IsRacyClean(Instant.Now())) {
			TimeUnit.NANOSECONDS.Sleep(timestampResolution);
		}
	}

	/*
	 * Compare two snapshots to see if they cache the same information.
	 *
	 * @param other
	 *            the other snapshot.
	 * @return true if the two snapshots share the same information.
	 */
	public virtual bool Equals(FileSnapshot other) {
		bool sizeEq = size == UNKNOWN_SIZE || other.size == UNKNOWN_SIZE || size == other.size;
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

	/*
	 * Whether #isModified(File) found the file size changed
	 *
	 * @return {@code true} if #isModified(File) found the file size changed
	 */
	internal virtual bool WasSizeChanged() {
		return sizeChanged;
	}

	/*
	 * Whether #isModified(File) found the file key changed
	 *
	 * @return {@code true} if #isModified(File) found the file key changed
	 */
	internal virtual bool WasFileKeyChanged() {
		return fileKeyChanged;
	}

	/*
	 * Whether #isModified(File) found the file's lastModified changed
	 *
	 * @return {@code true} if #isModified(File) found the file's lastModified
	 *         changed
	 */
	internal virtual bool WasLastModifiedChanged() {
		return lastModifiedChanged;
	}

	/*
	 * Whether #isModified(File) detected that lastModified is racily clean
	 *
	 * @return {@code true} if #isModified(File) detected that lastModified is
	 *         racily clean
	 */
	internal virtual bool WasLastModifiedRacilyClean() {
		return wasRacyClean;
	}

	/*
	 * Get the delta in nanoseconds between lastModified and lastRead during
	 * last racy check
	 *
	 * @return the delta in nanoseconds between lastModified and lastRead during
	 *         last racy check
	 */
	public virtual long LastDelta() {
		return delta;
	}

	/*
	 * Get the racyLimitNanos threshold in nanoseconds during last racy check
	 *
	 * @return the racyLimitNanos threshold in nanoseconds during last racy
	 *         check
	 */
	public virtual long LastRacyThreshold() {
		return racyThreshold;
	}

	public override string ToString() {
		if (this == DIRTY) {
			return "DIRTY";
		}
		if (this == MISSING_FILE) {
			return "MISSING_FILE";
		}
		return "FileSnapshot[modified: " + dateFmt.Format(lastModified) + ", read: " + dateFmt.Format(lastRead) + ", size:" + size + ", fileKey: " + fileKey + "]";
	}

	private bool IsRacyClean(Instant read) {
		racyThreshold = GetEffectiveRacyThreshold();
		delta = Duration.Between(lastModified, read).ToNanos();
		wasRacyClean = delta <= racyThreshold;
		if (LOG.IsDebugEnabled()) {
			LOG.Debug("file={}, isRacyClean={}, read={}, lastModified={}, delta={} ns, racy<={} ns", file, Boolean.ValueOf(wasRacyClean), dateFmt.Format(read), dateFmt.Format(lastModified), Long.ValueOf(delta), Long.ValueOf(racyThreshold));
		}
		return wasRacyClean;
	}

	private long GetEffectiveRacyThreshold() {
		long timestampResolution = FileStoreAttributeCache().GetFsTimestampResolution().ToNanos();
		long minRacyInterval = FileStoreAttributeCache().GetMinimalRacyInterval().ToNanos();
		long max = JavaMath.Max(timestampResolution, minRacyInterval);
		// safety margin: factor 2.5 below 100ms otherwise 1.25
		return max < 100_000_000L ? max * 5 / 2 : max * 5 / 4;
	}

	private bool IsModified(Instant currLastModified) {
		// Any difference indicates the path was modified.
		lastModifiedChanged = !lastModified.Equals(currLastModified);
		if (lastModifiedChanged) {
			if (LOG.IsDebugEnabled()) {
				LOG.Debug("file={}, lastModified changed from {} to {}", file, dateFmt.Format(lastModified), dateFmt.Format(currLastModified));
			}
			return true;
		}
		// We have already determined the last read was far enough
		// after the last modification that any new modifications
		// are certain to change the last modified time.
		if (cannotBeRacilyClean) {
			LOG.Debug("file={}, cannot be racily clean", file);
			//$NON-NLS-1$
			return false;
		}
		if (!IsRacyClean(lastRead)) {
			// Our last read should have marked cannotBeRacilyClean,
			// but this thread may not have seen the change. The read
			// of the volatile field lastRead should have fixed that.
			LOG.Debug("file={}, is unmodified", file);
			//$NON-NLS-1$
			return false;
		}
		// We last read this path too close to its last observed
		// modification time. We may have missed a modification.
		// Scan again, to ensure we still see the same state.
		LOG.Debug("file={}, is racily clean", file);
		//$NON-NLS-1$
		return true;
	}

	private bool IsFileKeyChanged(object currFileKey) {
		bool changed = currFileKey != MISSING_FILEKEY && !currFileKey.Equals(fileKey);
		if (changed) {
			LOG.Debug("file={}, FileKey changed from {} to {}", file, fileKey, currFileKey);
		}
		return changed;
	}

	private bool IsSizeChanged(long currSize) {
		bool changed = (currSize != UNKNOWN_SIZE) && (currSize != size);
		if (changed) {
			LOG.Debug("file={}, size changed from {} to {} bytes", file, Long.ValueOf(size), Long.ValueOf(currSize));
		}
		return changed;
	}

	private FS.FileStoreAttributes FileStoreAttributeCache() {
		if (fileStoreAttributeCache == null) {
			fileStoreAttributeCache = useConfig ? FS.GetFileStoreAttributes(file.ToPath().GetParent()) : FS.FileStoreAttributes.FALLBACK_FILESTORE_ATTRIBUTES;
		}
		return fileStoreAttributeCache;
	}

	private static BasicFileAttributes GetFileAttributes(File path) {
		try {
			try {
				return FS.DETECTED.FileAttributes(path);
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
				LOG.Error(msg, e);
			}
		}
		catch (System.IO.IOException e) {
			LOG.Error(e.Message, e);
		}
		throw new NoSuchElementException(path.ToString());
	}
}
