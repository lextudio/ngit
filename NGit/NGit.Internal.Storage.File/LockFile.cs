/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2021, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using FileUtils = NGit.Util.FileUtils;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;

/*
 * Git style file locking and replacement.
 * <p>
 * To modify a ref file Git tries to use an atomic update approach: we write the
 * new data into a brand new file, then rename it in place over the old name.
 * This way we can just delete the temporary file if anything goes wrong, and
 * nothing has been damaged. To coordinate access from multiple processes at
 * once Git tries to atomically create the new temporary file under a well-known
 * name.
 */
public class LockFile {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(LockFile));

	/*
	 * Unlock the given file.
	 * <p>
	 * This method can be used for recovering from a thrown
	 * {@link org.eclipse.jgit.errors.LockFailedException} . This method does
	 * not validate that the lock is or is not currently held before attempting
	 * to unlock it.
	 *
	 * @param file
	 *            a {@link java.io.File} object.
	 * @return true if unlocked, false if unlocking failed
	 */
	public static bool Unlock(File file) {
		File lockFile = GetLockFile(file);
		int flags = FileUtils.RETRY | FileUtils.SKIP_MISSING;
		try {
			FileUtils.Delete(lockFile, flags);
		}
		catch (System.IO.IOException ignored) {
			// Ignore and return whether lock file still exists
		}
		return !lockFile.Exists();
	}

	/*
	 * Get the lock file corresponding to the given file.
	 *
	 * @param file
	 *            given file
	 * @return lock file
	 */
	internal static File GetLockFile(File file) {
		return new File(file.GetParentFile(), file.GetName() + Constants.LOCK_SUFFIX);
	}

	/* Filter to skip over active lock files when listing a directory. */
	internal static readonly FilenameFilter FILTER = new FilenameFilterLambda((dir, name) => !name.EndsWithOrdinal(Constants.LOCK_SUFFIX));

	private readonly File @ref;

	private readonly File lck;

	private bool haveLck;

	private FileOutputStream os;

	private bool needSnapshot;

	private bool fsync;

	private bool isAppend;

	private bool written;

	private bool snapshotNoConfig;

	private FileSnapshot commitSnapshot;

	private FS.LockToken token;

	private ShutdownHook.Listener shutdownListener;

	/*
	 * Create a new lock for any file.
	 *
	 * @param f
	 *            the file that will be locked.
	 */
	public LockFile(File f) {
		Init_();
		@ref = f;
		lck = GetLockFile(@ref);
	}

	/*
	 * Try to establish the lock.
	 *
	 * @return true if the lock is now held by the caller; false if it is held
	 *         by someone else.
	 * @throws java.io.IOException
	 *             the temporary output file could not be created. The caller
	 *             does not hold the lock.
	 */
	public virtual bool Lock() {
		if (haveLck) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().lockAlreadyHeld, @ref));
		}
		try {
			token = CreateLockFileWithRetry();
		}
		catch (System.IO.IOException e) {
			LOG.Error(JGitText.Get().failedCreateLockFile, lck, e);
			throw e;
		}
		bool obtainedLock = token.IsCreated();
		if (obtainedLock) {
			ShutdownHook.INSTANCE.Register(shutdownListener);
			haveLck = true;
			isAppend = false;
			written = false;
		}
		else {
			CloseToken();
		}
		return obtainedLock;
	}

	private FS.LockToken CreateLockFileWithRetry() {
		try {
			return CreateLockFile();
		}
		catch (NoSuchFileException e) {
			return CreateLockFile();
		}
	}

	private FS.LockToken CreateLockFile() {
		FileUtils.Mkdirs(lck.GetParentFile(), true);
		return FS.DETECTED.CreateNewFileAtomic(lck);
	}

	/*
	 * Try to establish the lock for appending.
	 *
	 * @return true if the lock is now held by the caller; false if it is held
	 *         by someone else.
	 * @throws java.io.IOException
	 *             the temporary output file could not be created. The caller
	 *             does not hold the lock.
	 */
	public virtual bool LockForAppend() {
		if (!Lock()) {
			return false;
		}
		CopyCurrentContent();
		isAppend = true;
		written = false;
		return true;
	}

	internal virtual bool IsLocked() {
		return haveLck;
	}

	private FileOutputStream GetStream() {
		return new FileOutputStream(lck, isAppend);
	}

	/*
	 * Copy the current file content into the temporary file.
	 * <p>
	 * This method saves the current file content by inserting it into the
	 * temporary file, so that the caller can safely append rather than replace
	 * the primary file.
	 * <p>
	 * This method does nothing if the current file does not exist, or exists
	 * but is empty.
	 *
	 * @throws java.io.IOException
	 *             the temporary file could not be written, or a read error
	 *             occurred while reading from the current file. The lock is
	 *             released before throwing the underlying IO exception to the
	 *             caller.
	 * @throws java.lang.RuntimeException
	 *             the temporary file could not be written. The lock is released
	 *             before throwing the underlying exception to the caller.
	 */
	public virtual void CopyCurrentContent() {
		RequireLock();
		try {
			using (FileOutputStream @out = GetStream())
			{
				try {
					using (FileInputStream fis = new FileInputStream(@ref))
					{
						if (fsync) {
							FileChannel @in = fis.GetChannel();
							long pos = 0;
							long cnt = @in.Size();
							while (0 < cnt) {
								long r = @out.GetChannel().TransferFrom(@in, pos, cnt);
								pos += r;
								cnt -= r;
							}
						}
						else {
							byte[] buf = new byte[2048];
							int r;
							while ((r = fis.Read(buf)) >= 0) {
								@out.Write(buf, 0, r);
							}
						}
					}
				}
				catch (System.IO.FileNotFoundException fnfe) {
					if (@ref.Exists()) {
						throw fnfe;
					}
					// Don't worry about a file that doesn't exist yet, it
					// conceptually has no current content to copy.
				}
			}
		}
		catch (System.IO.IOException ioe) {
			Unlock();
			throw ioe;
		}
		catch (System.Exception ioe) when (Sharpen.Throwables.IsRuntime(ioe)) {
			Unlock();
			throw ioe;
		}
		catch (System.Exception ioe) when (Sharpen.Throwables.IsError(ioe)) {
			Unlock();
			throw ioe;
		}
	}

	/*
	 * Write an ObjectId and LF to the temporary file.
	 *
	 * @param id
	 *            the id to store in the file. The id will be written in hex,
	 *            followed by a sole LF.
	 * @throws java.io.IOException
	 *             the temporary file could not be written. The lock is released
	 *             before throwing the underlying IO exception to the caller.
	 * @throws java.lang.RuntimeException
	 *             the temporary file could not be written. The lock is released
	 *             before throwing the underlying exception to the caller.
	 */
	public virtual void Write(ObjectId id) {
		byte[] buf = new byte[Constants.OBJECT_ID_STRING_LENGTH + 1];
		id.CopyTo(buf, 0);
		buf[Constants.OBJECT_ID_STRING_LENGTH] = unchecked((byte)('\n'));
		Write(buf);
	}

	/*
	 * Write arbitrary data to the temporary file.
	 *
	 * @param content
	 *            the bytes to store in the temporary file. No additional bytes
	 *            are added, so if the file must end with an LF it must appear
	 *            at the end of the byte array.
	 * @throws java.io.IOException
	 *             the temporary file could not be written. The lock is released
	 *             before throwing the underlying IO exception to the caller.
	 * @throws java.lang.RuntimeException
	 *             the temporary file could not be written. The lock is released
	 *             before throwing the underlying exception to the caller.
	 */
	public virtual void Write(byte[] content) {
		RequireLock();
		try {
			using (FileOutputStream @out = GetStream())
			{
				if (written) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockStreamClosed, @ref));
				}
				if (fsync) {
					FileChannel fc = @out.GetChannel();
					ByteBuffer buf = ByteBuffer.Wrap(content);
					while (0 < buf.Remaining()) {
						fc.Write(buf);
					}
					fc.Force(true);
				}
				else {
					@out.Write(content);
				}
				written = true;
			}
		}
		catch (System.IO.IOException ioe) {
			Unlock();
			throw ioe;
		}
		catch (System.Exception ioe) when (Sharpen.Throwables.IsRuntime(ioe)) {
			Unlock();
			throw ioe;
		}
		catch (System.Exception ioe) when (Sharpen.Throwables.IsError(ioe)) {
			Unlock();
			throw ioe;
		}
	}

	internal sealed class OutputStream_1 : OutputStream {
		internal OutputStream_1(LockFile outer_) {
			this.outer_ = outer_;
		}

		internal OutputStream @out;

		internal bool closed;

		internal OutputStream Get() {
			if (outer_.written) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockStreamMultiple, outer_.@ref));
			}
			if (@out == null) {
				outer_.os = outer_.GetStream();
				if (outer_.fsync) {
					@out = Channels.NewOutputStream(outer_.os.GetChannel());
				}
				else {
					@out = outer_.os;
				}
			}
			return @out;
		}

		public override void Write(byte[] b, int o, int n) {
			Get().Write(b, o, n);
		}

		public override void Write(byte[] b) {
			Get().Write(b);
		}

		public override void Write(int b) {
			Get().Write(b);
		}

		public override void Close() {
			if (closed) {
				return;
			}
			closed = true;
			try {
				if (outer_.written) {
					throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockStreamClosed, outer_.@ref));
				}
				if (@out != null) {
					if (outer_.fsync) {
						outer_.os.GetChannel().Force(true);
					}
					@out.Close();
					outer_.os = null;
				}
				outer_.written = true;
			}
			catch (System.IO.IOException ioe) {
				outer_.Unlock();
				throw ioe;
			}
			catch (System.Exception ioe) when (Sharpen.Throwables.IsRuntime(ioe)) {
				outer_.Unlock();
				throw ioe;
			}
			catch (System.Exception ioe) when (Sharpen.Throwables.IsError(ioe)) {
				outer_.Unlock();
				throw ioe;
			}
		}

		internal readonly LockFile outer_;
	}

	/*
	 * Obtain the direct output stream for this lock.
	 * <p>
	 * The stream may only be accessed once, and only after {@link #lock()} has
	 * been successfully invoked and returned true. Callers must close the
	 * stream prior to calling {@link #commit()} to commit the change.
	 *
	 * @return a stream to write to the new file. The stream is unbuffered.
	 */
	public virtual OutputStream GetOutputStream() {
		RequireLock();
		if (written || os != null) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().lockStreamMultiple, @ref));
		}
		return new OutputStream_1(this);
	}

	internal virtual void RequireLock() {
		if (!haveLck) {
			Unlock();
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().lockOnNotHeld, @ref));
		}
	}

	/*
	 * Request that {@link #commit()} remember modification time.
	 * <p>
	 * This is an alias for {@code setNeedSnapshot(true)}.
	 *
	 * @param on
	 *            true if the commit method must remember the modification time.
	 */
	public virtual void SetNeedStatInformation(bool on) {
		SetNeedSnapshot(on);
	}

	/*
	 * Request that {@link #commit()} remember the
	 * {@link org.eclipse.jgit.internal.storage.file.FileSnapshot}.
	 *
	 * @param on
	 *            true if the commit method must remember the FileSnapshot.
	 */
	public virtual void SetNeedSnapshot(bool on) {
		needSnapshot = on;
	}

	/*
	 * Request that {@link #commit()} remember the
	 * {@link org.eclipse.jgit.internal.storage.file.FileSnapshot} without using
	 * config file to get filesystem timestamp resolution.
	 * This method should be invoked before the file is accessed.
	 * It is used by FileBasedConfig to avoid endless recursion.
	 *
	 * @param on
	 *            true if the commit method must remember the FileSnapshot.
	 */
	public virtual void SetNeedSnapshotNoConfig(bool on) {
		needSnapshot = on;
		snapshotNoConfig = on;
	}

	/*
	 * Request that {@link #commit()} force dirty data to the drive.
	 *
	 * @param on
	 *            true if dirty data should be forced to the drive.
	 */
	public virtual void SetFSync(bool on) {
		fsync = on;
	}

	/*
	 * Wait until the lock file information differs from the old file.
	 * <p>
	 * This method tests the last modification date. If both are the same, this
	 * method sleeps until it can force the new lock file's modification date to
	 * be later than the target file.
	 *
	 * @throws java.lang.InterruptedException
	 *             the thread was interrupted before the last modified date of
	 *             the lock file was different from the last modified date of
	 *             the target file.
	 */
	public virtual void WaitForStatChange() {
		FileSnapshot o = FileSnapshot.Save(@ref);
		FileSnapshot n = FileSnapshot.Save(lck);
		long fsTimeResolution = FS.GetFileStoreAttributes(lck.ToPath()).GetFsTimestampResolution().ToNanos();
		while (o.Equals(n)) {
			TimeUnit.NANOSECONDS.Sleep(fsTimeResolution);
			try {
				Files.SetLastModifiedTime(lck.ToPath(), FileTime.From(Instant.Now()));
			}
			catch (System.IO.IOException e) {
				n.WaitUntilNotRacy();
			}
			n = FileSnapshot.Save(lck);
		}
	}

	/*
	 * Commit this change and release the lock.
	 * <p>
	 * If this method fails (returns false) the lock is still released.
	 *
	 * @return true if the commit was successful and the file contains the new
	 *         data; false if the commit failed and the file remains with the
	 *         old data.
	 * @throws java.lang.IllegalStateException
	 *             the lock is not held.
	 */
	public virtual bool Commit() {
		ShutdownHook.INSTANCE.Unregister(shutdownListener);
		if (os != null) {
			Unlock();
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().lockOnNotClosed, @ref));
		}
		SaveStatInformation();
		try {
			FileUtils.Rename(lck, @ref, StandardCopyOption.ATOMIC_MOVE);
			haveLck = false;
			isAppend = false;
			written = false;
			CloseToken();
			return true;
		}
		catch (System.IO.IOException e) {
			Unlock();
			return false;
		}
	}

	private void CloseToken() {
		if (token != null) {
			token.Close();
			token = null;
		}
	}

	private void SaveStatInformation() {
		if (needSnapshot) {
			commitSnapshot = snapshotNoConfig ? FileSnapshot.SaveNoConfig(lck) : FileSnapshot.Save(lck);
		}
	}

	/*
	 * Get the modification time of the output file when it was committed.
	 *
	 * @return modification time of the lock file right before we committed it.
	 */
	public virtual Instant GetCommitLastModifiedInstant() {
		return commitSnapshot.LastModifiedInstant();
	}

	/*
	 * Get the {@link FileSnapshot} just before commit.
	 *
	 * @return get the {@link FileSnapshot} just before commit.
	 */
	public virtual FileSnapshot GetCommitSnapshot() {
		return commitSnapshot;
	}

	/*
	 * Update the commit snapshot {@link #getCommitSnapshot()} before commit.
	 * <p>
	 * This may be necessary if you need time stamp before commit occurs, e.g
	 * while writing the index.
	 */
	public virtual void CreateCommitSnapshot() {
		SaveStatInformation();
	}

	/*
	 * Unlock this file and abort this change.
	 * <p>
	 * The temporary file (if created) is deleted before returning.
	 */
	public virtual void Unlock() {
		ShutdownHook.INSTANCE.Unregister(shutdownListener);
		if (os != null) {
			try {
				os.Close();
			}
			catch (System.IO.IOException e) {
				LOG.Error(MessageFormat.Format(JGitText.Get().unlockLockFileFailed, lck), e);
			}
			os = null;
		}
		if (haveLck) {
			haveLck = false;
			try {
				FileUtils.Delete(lck, FileUtils.RETRY);
			}
			catch (System.IO.IOException e) {
				LOG.Error(MessageFormat.Format(JGitText.Get().unlockLockFileFailed, lck), e);
			}
			finally {
				CloseToken();
			}
		}
		isAppend = false;
		written = false;
	}

	public override string ToString() {
		return "LockFile[" + lck + ", haveLck=" + Strings.Of(haveLck) + "]";
	}

	private void Init_() {
		shutdownListener = new ShutdownHook.ListenerLambda(() => this.Unlock());
	}
}
