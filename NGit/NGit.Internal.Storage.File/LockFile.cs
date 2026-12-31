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
using LockFailedException = NGit.Errors.LockFailedException;
using ObjectId = NGit.ObjectId;
using ShutdownHook = NGit.Internal.Util.ShutdownHook;

/// <summary>Git style file locking and replacement.</summary>
/// <remarks>
/// To modify a ref file Git tries to use an atomic update approach: we write the
/// new data into a brand new file, then rename it in place over the old name.
/// This way we can just delete the temporary file if anything goes wrong, and
/// nothing has been damaged. To coordinate access from multiple processes at
/// once Git tries to atomically create the new temporary file under a well-known
/// name.
/// </remarks>
public class LockFile {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(LockFile));

	/// <summary>Unlock the given file.</summary>
	/// <param name="file">a <c>java.io.File</c> object.</param>
	/// <returns>true if unlocked, false if unlocking failed</returns>
	/// <remarks>
	/// This method can be used for recovering from a thrown
	/// <see cref="LockFailedException"/> . This method does
	/// not validate that the lock is or is not currently held before attempting
	/// to unlock it.
	/// </remarks>
	public static bool Unlock(File file) {
		File lockFile = GetLockFile(file);
		int flags = FileUtils.Retry | FileUtils.SkipMissing;
		try {
			FileUtils.Delete(lockFile, flags);
		}
		catch (System.IO.IOException ignored) {
			// Ignore and return whether lock file still exists
		}
		return !lockFile.Exists();
	}

	/// <summary>Get the lock file corresponding to the given file.</summary>
	/// <param name="file">given file</param>
	/// <returns>lock file</returns>
	internal static File GetLockFile(File file) {
		return new File(file.GetParentFile(), file.GetName() + Constants.LockSuffix);
	}

	/// <summary>Filter to skip over active lock files when listing a directory.</summary>
	[Sharpen.JavaName("FILTER")] internal static readonly FilenameFilter Filter = new FilenameFilterLambda((dir, name) => !name.EndsWithOrdinal(Constants.LockSuffix));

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

	private ShutdownHook.IListener shutdownListener;

	/// <summary>Create a new lock for any file.</summary>
	/// <param name="f">the file that will be locked.</param>
	public LockFile(File f) {
		Init_();
		@ref = f;
		lck = GetLockFile(@ref);
	}

	/// <summary>Try to establish the lock.</summary>
	/// <returns>
	/// true if the lock is now held by the caller; false if it is held
	///         by someone else.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the temporary output file could not be created. The caller
	///             does not hold the lock.
	/// </exception>
	public virtual bool Lock() {
		if (haveLck) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().lockAlreadyHeld, @ref));
		}
		try {
			token = CreateLockFileWithRetry();
		}
		catch (System.IO.IOException e) {
			Log.Error(JGitText.Get().failedCreateLockFile, lck, e);
			throw e;
		}
		bool obtainedLock = token.IsCreated;
		if (obtainedLock) {
			ShutdownHook.Instance.Register(shutdownListener);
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
		return FS.Detected.CreateNewFileAtomic(lck);
	}

	/// <summary>Try to establish the lock for appending.</summary>
	/// <returns>
	/// true if the lock is now held by the caller; false if it is held
	///         by someone else.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the temporary output file could not be created. The caller
	///             does not hold the lock.
	/// </exception>
	public virtual bool LockForAppend() {
		if (!Lock()) {
			return false;
		}
		CopyCurrentContent();
		isAppend = true;
		written = false;
		return true;
	}

	internal virtual bool IsLocked => haveLck;

	private FileOutputStream Stream => new FileOutputStream(lck, isAppend);

	/// <summary>Copy the current file content into the temporary file.</summary>
	/// <exception cref="System.IO.IOException">
	/// the temporary file could not be written, or a read error
	///             occurred while reading from the current file. The lock is
	///             released before throwing the underlying IO exception to the
	///             caller.
	/// </exception>
	/// <exception cref="System.Exception">
	/// the temporary file could not be written. The lock is released
	///             before throwing the underlying exception to the caller.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This method saves the current file content by inserting it into the
	/// temporary file, so that the caller can safely append rather than replace
	/// the primary file.
	/// </para><para>
	/// This method does nothing if the current file does not exist, or exists
	/// but is empty.</para>
	/// </remarks>
	public virtual void CopyCurrentContent() {
		RequireLock();
		try {
			using (FileOutputStream @out = Stream)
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

	/// <summary>Write an ObjectId and LF to the temporary file.</summary>
	/// <param name="id">
	/// the id to store in the file. The id will be written in hex,
	///            followed by a sole LF.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the temporary file could not be written. The lock is released
	///             before throwing the underlying IO exception to the caller.
	/// </exception>
	/// <exception cref="System.Exception">
	/// the temporary file could not be written. The lock is released
	///             before throwing the underlying exception to the caller.
	/// </exception>
	public virtual void Write(ObjectId id) {
		byte[] buf = new byte[Constants.ObjectIdStringLength + 1];
		id.CopyTo(buf, 0);
		buf[Constants.ObjectIdStringLength] = unchecked((byte)('\n'));
		Write(buf);
	}

	/// <summary>Write arbitrary data to the temporary file.</summary>
	/// <param name="content">
	/// the bytes to store in the temporary file. No additional bytes
	///            are added, so if the file must end with an LF it must appear
	///            at the end of the byte array.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the temporary file could not be written. The lock is released
	///             before throwing the underlying IO exception to the caller.
	/// </exception>
	/// <exception cref="System.Exception">
	/// the temporary file could not be written. The lock is released
	///             before throwing the underlying exception to the caller.
	/// </exception>
	public virtual void Write(byte[] content) {
		RequireLock();
		try {
			using (FileOutputStream @out = Stream)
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
				outer_.os = outer_.Stream;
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

	/// <summary>Obtain the direct output stream for this lock.</summary>
	/// <returns>a stream to write to the new file. The stream is unbuffered.</returns>
	/// <remarks>
	/// The stream may only be accessed once, and only after <see cref="LockFile.Lock"/> has
	/// been successfully invoked and returned true. Callers must close the
	/// stream prior to calling <see cref="LockFile.Commit"/> to commit the change.
	/// </remarks>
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

	/// <summary>Request that <see cref="LockFile.Commit"/> remember modification time.</summary>
	/// <param name="on">true if the commit method must remember the modification time.</param>
	/// <remarks>This is an alias for <c>setNeedSnapshot(true)</c>.</remarks>
	public virtual void SetNeedStatInformation(bool on) {
		SetNeedSnapshot(on);
	}

	/// <summary>
	/// Request that <see cref="LockFile.Commit"/> remember the
	/// <see cref="FileSnapshot"/>.
	/// </summary>
	/// <param name="on">true if the commit method must remember the FileSnapshot.</param>
	public virtual void SetNeedSnapshot(bool on) {
		needSnapshot = on;
	}

	/// <summary>
	/// Request that <see cref="LockFile.Commit"/> remember the
	/// <see cref="FileSnapshot"/> without using
	/// config file to get filesystem timestamp resolution.
	/// This method should be invoked before the file is accessed.
	/// It is used by FileBasedConfig to avoid endless recursion.
	/// </summary>
	/// <param name="on">true if the commit method must remember the FileSnapshot.</param>
	public virtual void SetNeedSnapshotNoConfig(bool on) {
		needSnapshot = on;
		snapshotNoConfig = on;
	}

	/// <summary>Request that <see cref="LockFile.Commit"/> force dirty data to the drive.</summary>
	/// <param name="on">true if dirty data should be forced to the drive.</param>
	public virtual void SetFSync(bool on) {
		fsync = on;
	}

	/// <summary>Wait until the lock file information differs from the old file.</summary>
	/// <exception cref="System.Threading.ThreadInterruptedException">
	/// the thread was interrupted before the last modified date of
	///             the lock file was different from the last modified date of
	///             the target file.
	/// </exception>
	/// <remarks>
	/// This method tests the last modification date. If both are the same, this
	/// method sleeps until it can force the new lock file's modification date to
	/// be later than the target file.
	/// </remarks>
	public virtual void WaitForStatChange() {
		FileSnapshot o = FileSnapshot.Save(@ref);
		FileSnapshot n = FileSnapshot.Save(lck);
		long fsTimeResolution = FS.GetFileStoreAttributes(lck.ToPath()).FsTimestampResolution.ToNanos();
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

	/// <summary>Commit this change and release the lock.</summary>
	/// <returns>
	/// true if the commit was successful and the file contains the new
	///         data; false if the commit failed and the file remains with the
	///         old data.
	/// </returns>
	/// <exception cref="System.InvalidOperationException">the lock is not held.</exception>
	/// <remarks>If this method fails (returns false) the lock is still released.</remarks>
	public virtual bool Commit() {
		ShutdownHook.Instance.Unregister(shutdownListener);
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

	/// <summary>Get the modification time of the output file when it was committed.</summary>
	/// <value>modification time of the lock file right before we committed it.</value>
	public virtual Instant CommitLastModifiedInstant => commitSnapshot.LastModifiedInstant();

	/// <summary>Get the <see cref="FileSnapshot"/> just before commit.</summary>
	/// <value>get the <see cref="FileSnapshot"/> just before commit.</value>
	public virtual FileSnapshot CommitSnapshot => commitSnapshot;

	/// <summary>Update the commit snapshot <see cref="LockFile.CommitSnapshot"/> before commit.</summary>
	/// <remarks>
	/// This may be necessary if you need time stamp before commit occurs, e.g
	/// while writing the index.
	/// </remarks>
	public virtual void CreateCommitSnapshot() {
		SaveStatInformation();
	}

	/// <summary>Unlock this file and abort this change.</summary>
	/// <remarks>The temporary file (if created) is deleted before returning.</remarks>
	public virtual void Unlock() {
		ShutdownHook.Instance.Unregister(shutdownListener);
		if (os != null) {
			try {
				os.Close();
			}
			catch (System.IO.IOException e) {
				Log.Error(MessageFormat.Format(JGitText.Get().unlockLockFileFailed, lck), e);
			}
			os = null;
		}
		if (haveLck) {
			haveLck = false;
			try {
				FileUtils.Delete(lck, FileUtils.Retry);
			}
			catch (System.IO.IOException e) {
				Log.Error(MessageFormat.Format(JGitText.Get().unlockLockFileFailed, lck), e);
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
