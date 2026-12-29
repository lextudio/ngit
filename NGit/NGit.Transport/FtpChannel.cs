/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/*
 * An interface providing FTP operations over a {@link RemoteSession}. All
 * operations are supposed to throw {@link FtpException} for remote file system
 * errors and other IOExceptions on connection errors.
 *
 * @since 5.2
 */
public interface FtpChannel {
	/*
	 * An {@link Exception} for reporting SFTP errors.
	 */
	public class FtpException : System.IO.IOException {
		public const int OK = 0;

		public const int EOF = 1;

		public const int NO_SUCH_FILE = 2;

		public const int NO_PERMISSION = 3;

		public const int UNSPECIFIED_FAILURE = 4;

		public const int PROTOCOL_ERROR = 5;

		public const int UNSUPPORTED = 8;

		internal readonly int status;

		public FtpException(string message, int status) : base(message) {
			this.status = status;
		}

		public FtpException(string message, int status, System.Exception cause) : base(message, cause) {
			this.status = status;
		}

		public virtual int GetStatus() {
			return status;
		}
	}

	/*
	 * Connects the {@link FtpChannel} to the remote end.
	 *
	 * @param timeout
	 *            for establishing the FTP connection
	 * @param unit
	 *            of the {@code timeout}
	 * @throws IOException
	 *             if an IO error occurred
	 */
	void Connect(int timeout, TimeUnit unit);

	/*
	 * Disconnects and {@link FtpChannel}.
	 */
	void Disconnect();

	/*
	 * Whether the FtpChannel is connected
	 *
	 * @return whether the {@link FtpChannel} is connected
	 */
	bool IsConnected();

	/*
	 * Changes the current remote directory.
	 *
	 * @param path
	 *            target directory
	 * @throws IOException
	 *             if the operation could not be performed remotely
	 */
	void Cd(string path);

	/*
	 * Get current remote directory path
	 *
	 * @return the current remote directory path
	 * @throws IOException
	 *             if an IO error occurred
	 */
	string Pwd();

	/*
	 * Simplified remote directory entry.
	 */
	public interface DirEntry {
		string GetFilename();

		long GetModifiedTime();

		bool IsDirectory();
	}

	/*
	 * Lists contents of a remote directory
	 *
	 * @param path
	 *            of the directory to list
	 * @return the directory entries
	 * @throws IOException
	 *             if an IO error occurred
	 */
	Collection<FtpChannel.DirEntry> Ls(string path);

	/*
	 * Deletes a directory on the remote file system. The directory must be
	 * empty.
	 *
	 * @param path
	 *            to delete
	 * @throws IOException
	 *             if an IO error occurred
	 */
	void Rmdir(string path);

	/*
	 * Creates a directory on the remote file system.
	 *
	 * @param path
	 *            to create
	 * @throws IOException
	 *             if an IO error occurred
	 */
	void Mkdir(string path);

	/*
	 * Obtain an {@link InputStream} to read the contents of a remote file.
	 *
	 * @param path
	 *            of the file to read
	 *
	 * @return the stream to read from
	 * @throws IOException
	 *             if an IO error occurred
	 */
	InputStream Get(string path);

	/*
	 * Obtain an {@link OutputStream} to write to a remote file. If the file
	 * exists already, it will be overwritten.
	 *
	 * @param path
	 *            of the file to read
	 *
	 * @return the stream to read from
	 * @throws IOException
	 *             if an IO error occurred
	 */
	OutputStream Put(string path);

	/*
	 * Deletes a file on the remote file system.
	 *
	 * @param path
	 *            to delete
	 * @throws IOException
	 *             if the file does not exist or could otherwise not be deleted
	 */
	void Rm(string path);

	/*
	 * Deletes a file on the remote file system. If the file does not exist, no
	 * exception is thrown.
	 *
	 * @param path
	 *            to delete
	 * @throws IOException
	 *             if the file exist but could not be deleted
	 */
	void Delete(string path) {
		try {
			Rm(path);
		}
		catch (System.IO.FileNotFoundException e) {
			// Ignore; it's OK if the file doesn't exist
		}
		catch (FtpChannel.FtpException f) {
			if (f.GetStatus() == FtpChannel.FtpException.NO_SUCH_FILE) {
				return;
			}
			throw f;
		}
	}

	/*
	 * Renames a file on the remote file system. If {@code to} exists, it is
	 * replaced by {@code from}. (POSIX rename() semantics)
	 *
	 * @param from
	 *            original name of the file
	 * @param to
	 *            new name of the file
	 * @throws IOException
	 *             if an IO error occurred
	 * @see <a href=
	 *      "http://pubs.opengroup.org/onlinepubs/9699919799/functions/rename.html">stdio.h:
	 *      rename()</a>
	 */
	void Rename(string from, string to);
}
