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

/// <summary>
/// An interface providing FTP operations over a <see cref="IRemoteSession"/>. All
/// operations are supposed to throw <see cref="IFtpChannel.FtpException"/> for remote file system
/// errors and other IOExceptions on connection errors.
/// </summary>
[Sharpen.JavaName("FtpChannel")]
public interface IFtpChannel {
	/// <summary>An <see cref="System.Exception"/> for reporting SFTP errors.</summary>
	public class FtpException : System.IO.IOException {
		[Sharpen.JavaName("OK")] public const int Ok = 0;

		[Sharpen.JavaName("EOF")] public const int Eof = 1;

		[Sharpen.JavaName("NO_SUCH_FILE")] public const int NoSuchFile = 2;

		[Sharpen.JavaName("NO_PERMISSION")] public const int NoPermission = 3;

		[Sharpen.JavaName("UNSPECIFIED_FAILURE")] public const int UnspecifiedFailure = 4;

		[Sharpen.JavaName("PROTOCOL_ERROR")] public const int ProtocolError = 5;

		[Sharpen.JavaName("UNSUPPORTED")] public const int Unsupported = 8;

		internal readonly int status;

		public FtpException(string message, int status) : base(message) {
			this.status = status;
		}

		public FtpException(string message, int status, System.Exception cause) : base(message, cause) {
			this.status = status;
		}

		public virtual int Status => status;
	}

	/// <summary>Connects the <see cref="IFtpChannel"/> to the remote end.</summary>
	/// <param name="timeout">for establishing the FTP connection</param>
	/// <param name="unit">of the <c>timeout</c></param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	void Connect(int timeout, TimeUnit unit);

	/// <summary>Disconnects and <see cref="IFtpChannel"/>.</summary>
	void Disconnect();

	/// <summary>Whether the FtpChannel is connected</summary>
	/// <value>whether the <see cref="IFtpChannel"/> is connected</value>
	bool IsConnected { get; }

	/// <summary>Changes the current remote directory.</summary>
	/// <param name="path">target directory</param>
	/// <exception cref="System.IO.IOException">if the operation could not be performed remotely</exception>
	void Cd(string path);

	/// <summary>Get current remote directory path</summary>
	/// <returns>the current remote directory path</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	string Pwd();

	/// <summary>Simplified remote directory entry.</summary>
	[Sharpen.JavaName("DirEntry")]
	public interface IDirEntry {
		string Filename { get; }

		long ModifiedTime { get; }

		bool IsDirectory { get; }
	}

	/// <summary>Lists contents of a remote directory</summary>
	/// <param name="path">of the directory to list</param>
	/// <returns>the directory entries</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	Collection<IFtpChannel.IDirEntry> Ls(string path);

	/// <summary>
	/// Deletes a directory on the remote file system. The directory must be
	/// empty.
	/// </summary>
	/// <param name="path">to delete</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	void Rmdir(string path);

	/// <summary>Creates a directory on the remote file system.</summary>
	/// <param name="path">to create</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	void Mkdir(string path);

	/// <summary>Obtain an <c>InputStream</c> to read the contents of a remote file.</summary>
	/// <param name="path">of the file to read</param>
	/// <returns>the stream to read from</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	InputStream Get(string path);

	/// <summary>
	/// Obtain an <c>OutputStream</c> to write to a remote file. If the file
	/// exists already, it will be overwritten.
	/// </summary>
	/// <param name="path">of the file to read</param>
	/// <returns>the stream to read from</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	OutputStream Put(string path);

	/// <summary>Deletes a file on the remote file system.</summary>
	/// <param name="path">to delete</param>
	/// <exception cref="System.IO.IOException">if the file does not exist or could otherwise not be deleted</exception>
	void Rm(string path);

	/// <summary>
	/// Deletes a file on the remote file system. If the file does not exist, no
	/// exception is thrown.
	/// </summary>
	/// <param name="path">to delete</param>
	/// <exception cref="System.IO.IOException">if the file exist but could not be deleted</exception>
	void Delete(string path) {
		try {
			Rm(path);
		}
		catch (System.IO.FileNotFoundException e) {
			// Ignore; it's OK if the file doesn't exist
		}
		catch (IFtpChannel.FtpException f) {
			if (f.Status == IFtpChannel.FtpException.NoSuchFile) {
				return;
			}
			throw f;
		}
	}

	/// <summary>
	/// Renames a file on the remote file system. If <c>to</c> exists, it is
	/// replaced by <c>from</c>. (POSIX rename() semantics)
	/// </summary>
	/// <param name="from">original name of the file</param>
	/// <param name="to">new name of the file</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <seealso href="http://pubs.opengroup.org/onlinepubs/9699919799/functions/rename.html"/>
	void Rename(string from, string to);
}
