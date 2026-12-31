/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackedRefsTrait = NGit.PackedRefsTrait;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using TransportException = NGit.Errors.TransportException;

/// <summary>Transfers object data through a dumb transport.</summary>
/// <remarks>
/// Implementations are responsible for resolving path names relative to the
/// <c>objects/</c> subdirectory of a single remote Git repository or
/// naked object database and make the content available as a Java input stream
/// for reading during fetch. The actual object traversal logic to determine the
/// names of files to retrieve is handled through the generic, protocol
/// independent <see cref="WalkFetchConnection"/>.
/// </remarks>
internal abstract class WalkRemoteObjectDatabase {
	[Sharpen.JavaName("ROOT_DIR")] internal const string RootDir = "../";

	//$NON-NLS-1$
	[Sharpen.JavaName("INFO_PACKS")] internal const string InfoPacks = "info/packs";

	//$NON-NLS-1$
	[Sharpen.JavaName("INFO_REFS")] internal const string InfoRefs = "../info/refs";

	internal abstract URIish URI { get; }

	/// <summary>Obtain the list of available packs (if any).</summary>
	/// <returns>list of pack names; null or empty list if none are available.</returns>
	/// <exception cref="System.IO.IOException">
	/// The connection is unable to read the remote repository's list
	///             of available pack files.
	/// </exception>
	/// <remarks>
	/// Pack names should be the file name in the packs directory, that is
	/// <c>pack-035760ab452d6eebd123add421f253ce7682355a.pack</c>. Index
	/// names should not be included in the returned collection.
	/// </remarks>
	internal abstract Collection<string> GetPackNames();

	/// <summary>Obtain alternate connections to alternate object databases (if any).</summary>
	/// <returns>
	/// list of additional object databases the caller could fetch from;
	///         null or empty list if none are configured.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// The connection is unable to read the remote repository's list
	///             of configured alternates.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Alternates are typically read from the file
	/// <see cref="Constants.InfoAlternates"/> or
	/// <see cref="Constants.InfoHttpAlternates"/>.
	/// The content of each line must be resolved
	/// by the implementation and a new database reference should be returned to
	/// represent the additional location.
	/// </para><para>
	/// Alternates may reuse the same network connection handle, however the
	/// fetch connection will <c>close()</c> each created alternate.</para>
	/// </remarks>
	internal abstract Collection<WalkRemoteObjectDatabase> GetAlternates();

	/// <summary>Open a single file for reading.</summary>
	/// <param name="path">
	/// location of the file to read, relative to this objects
	///            directory (e.g.
	///            <c>cb/95df6ab7ae9e57571511ef451cf33767c26dd2</c> or
	///            <c>pack/pack-035760ab452d6eebd123add421f253ce7682355a.pack</c>).
	/// </param>
	/// <returns>a stream to read from the file. Never null.</returns>
	/// <exception cref="System.IO.FileNotFoundException">the requested file does not exist at the given location.</exception>
	/// <exception cref="System.IO.IOException">
	/// The connection is unable to read the remote's file, and the
	///             failure occurred prior to being able to determine if the file
	///             exists, or after it was determined to exist but before the
	///             stream could be created.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Implementors should make every attempt possible to ensure
	/// <see cref="System.IO.FileNotFoundException"/> is used when the remote object does not
	/// exist. However when fetching over HTTP some misconfigured servers may
	/// generate a 200 OK status message (rather than a 404 Not Found) with an
	/// HTML formatted message explaining the requested resource does not exist.
	/// Callers such as <see cref="WalkFetchConnection"/> are prepared to handle this
	/// by validating the content received, and assuming content that fails to
	/// match its hash is an incorrectly phrased FileNotFoundException.
	/// </para><para>
	/// This method is recommended for already compressed files like loose objects
	/// and pack files. For text files, see <c>openReader(String)</c>.</para>
	/// </remarks>
	internal abstract WalkRemoteObjectDatabase.FileStream Open(string path);

	/// <summary>Create a new connection for a discovered alternate object database</summary>
	/// <param name="location">
	/// the location of the new alternate, relative to the current
	///            object database.
	/// </param>
	/// <returns>
	/// a new database connection that can read from the specified
	///         alternate.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// The database connection cannot be established with the
	///             alternate, such as if the alternate location does not
	///             actually exist and the connection's constructor attempts to
	///             verify that.
	/// </exception>
	/// <remarks>
	/// This method is typically called by <c>readAlternates(String)</c> when
	/// subclasses us the generic alternate parsing logic for their
	/// implementation of <c>getAlternates()</c>.
	/// </remarks>
	internal abstract WalkRemoteObjectDatabase OpenAlternate(string location);

	/// <summary>Close any resources used by this connection.</summary>
	/// <remarks>
	/// If the remote repository is contacted by a network socket this method
	/// must close that network socket, disconnecting the two peers. If the
	/// remote repository is actually local (same system) this method must close
	/// any open file handles used to read the "remote" repository.
	/// </remarks>
	internal abstract void Close();

	/// <summary>Delete a file from the object database.</summary>
	/// <param name="path">
	/// name of the item to be removed, relative to the current object
	///            database.
	/// </param>
	/// <exception cref="System.IO.IOException">deletion is not supported, or deletion failed.</exception>
	/// <remarks>
	/// <para>
	/// Path may start with <c>../</c> to request deletion of a file that
	/// resides in the repository itself.
	/// </para><para>
	/// When possible empty directories must be removed, up to but not including
	/// the current object database directory itself.
	/// </para><para>
	/// This method does not support deletion of directories.</para>
	/// </remarks>
	internal virtual void DeleteFile(string path) {
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().deletingNotSupported, path));
	}

	/// <summary>Open a remote file for writing.</summary>
	/// <param name="path">
	/// name of the file to write, relative to the current object
	///            database.
	/// </param>
	/// <returns>
	/// stream to write into this file. Caller must close the stream to
	///         complete the write request. The stream is not buffered and each
	///         write may cause a network request/response so callers should
	///         buffer to smooth out small writes.
	/// </returns>
	/// <param name="monitor">
	/// (optional) progress monitor to post write completion to during
	///            the stream's close method.
	/// </param>
	/// <param name="monitorTask">(optional) task name to display during the close method.</param>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Path may start with <c>../</c> to request writing of a file that
	/// resides in the repository itself.
	/// </para><para>
	/// The requested path may or may not exist. If the path already exists as a
	/// file the file should be truncated and completely replaced.
	/// </para><para>
	/// This method creates any missing parent directories, if necessary.</para>
	/// </remarks>
	internal virtual OutputStream WriteFile(string path, IProgressMonitor monitor, string monitorTask) {
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().writingNotSupported, path));
	}

	/// <summary>Atomically write a remote file.</summary>
	/// <param name="path">
	/// name of the file to write, relative to the current object
	///            database.
	/// </param>
	/// <param name="data">complete new content of the file.</param>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This method attempts to perform as atomic of an update as it can,
	/// reducing (or eliminating) the time that clients might be able to see
	/// partial file content. This method is not suitable for very large
	/// transfers as the complete content must be passed as an argument.
	/// </para><para>
	/// Path may start with <c>../</c> to request writing of a file that
	/// resides in the repository itself.
	/// </para><para>
	/// The requested path may or may not exist. If the path already exists as a
	/// file the file should be truncated and completely replaced.
	/// </para><para>
	/// This method creates any missing parent directories, if necessary.</para>
	/// </remarks>
	internal virtual void WriteFile(string path, byte[] data) {
		using (OutputStream os = WriteFile(path, null, null))
		{
			os.Write(data);
		}
	}

	/// <summary>Delete a loose ref from the remote repository.</summary>
	/// <param name="name">
	/// name of the ref within the ref space, for example
	///            <c>refs/heads/pu</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">deletion is not supported, or deletion failed.</exception>
	internal virtual void DeleteRef(string name) {
		DeleteFile(RootDir + name);
	}

	/// <summary>Delete a reflog from the remote repository.</summary>
	/// <param name="name">
	/// name of the ref within the ref space, for example
	///            <c>refs/heads/pu</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">deletion is not supported, or deletion failed.</exception>
	internal virtual void DeleteRefLog(string name) {
		DeleteFile(RootDir + Constants.Logs + "/" + name);
		//$NON-NLS-1$
	}

	/// <summary>Overwrite (or create) a loose ref in the remote repository.</summary>
	/// <param name="name">
	/// name of the ref within the ref space, for example
	///            <c>refs/heads/pu</c>.
	/// </param>
	/// <param name="value">new value to store in this ref. Must not be null.</param>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>This method creates any missing parent directories, if necessary.</remarks>
	internal virtual void WriteRef(string name, ObjectId value) {
		ByteArrayOutputStream b;
		b = new ByteArrayOutputStream(Constants.ObjectIdStringLength + 1);
		value.CopyTo(b);
		b.Write('\n');
		WriteFile(RootDir + name, b.ToByteArray());
	}

	/// <summary>Rebuild the <c>INFO_PACKS</c> for dumb transport clients.</summary>
	/// <param name="packNames">
	/// names of available pack files, in the order they should appear
	///            in the file. Valid pack name strings are of the form
	///            <c>pack-035760ab452d6eebd123add421f253ce7682355a.pack</c>.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>
	/// This method rebuilds the contents of the <c>INFO_PACKS</c> file to
	/// match the passed list of pack names.
	/// </remarks>
	internal virtual void WriteInfoPacks(Collection<string> packNames) {
		StringBuilder w = new StringBuilder();
		foreach (string n in packNames) {
			w.Append("P ");
			//$NON-NLS-1$
			w.Append(n);
			w.Append('\n');
		}
		WriteFile(InfoPacks, Constants.EncodeASCII(w.ToString()));
	}

	/// <summary>Open a buffered reader around a file.</summary>
	/// <returns>a stream to read from the file. Never null.</returns>
	/// <param name="path">
	/// location of the file to read, relative to this objects
	///            directory (e.g. <c>info/packs</c>).
	/// </param>
	/// <exception cref="System.IO.FileNotFoundException">the requested file does not exist at the given location.</exception>
	/// <exception cref="System.IO.IOException">
	/// The connection is unable to read the remote's file, and the
	///             failure occurred prior to being able to determine if the file
	///             exists, or after it was determined to exist but before the
	///             stream could be created.
	/// </exception>
	/// <remarks>
	/// This method is suitable for reading line-oriented resources like
	/// <c>info/packs</c>, <c>info/refs</c>, and the alternates list.
	/// </remarks>
	internal virtual BufferedReader OpenReader(string path) {
		InputStream @is = Open(path).@in;
		return new BufferedReader(new InputStreamReader(@is, StandardCharsets.UTF_8));
	}

	/// <summary>Read a standard Git alternates file to discover other object databases.</summary>
	/// <param name="listPath">
	/// location of the alternate file to read, relative to this
	///            object database (e.g. <c>info/alternates</c>).
	/// </param>
	/// <returns>
	/// the list of discovered alternates. Empty list if the file exists,
	///         but no entries were discovered.
	/// </returns>
	/// <exception cref="System.IO.FileNotFoundException">the requested file does not exist at the given location.</exception>
	/// <exception cref="System.IO.IOException">
	/// The connection is unable to read the remote's file, and the
	///             failure occurred prior to being able to determine if the file
	///             exists, or after it was determined to exist but before the
	///             stream could be created.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This method is suitable for reading the standard formats of the
	/// alternates file, such as found in <c>objects/info/alternates</c>
	/// or <c>objects/info/http-alternates</c> within a Git repository.
	/// </para><para>
	/// Alternates appear one per line, with paths expressed relative to this
	/// object database.</para>
	/// </remarks>
	internal virtual Collection<WalkRemoteObjectDatabase> ReadAlternates(string listPath) {
		using (BufferedReader br = OpenReader(listPath))
		{
			Collection<WalkRemoteObjectDatabase> alts = new ArrayList<WalkRemoteObjectDatabase>();
			for (; ; ) {
				string line = br.ReadLine();
				if (line == null) {
					break;
				}
				if (!line.EndsWithOrdinal("/")) {
					line += "/";
				}
				//$NON-NLS-1$
				alts.Add(OpenAlternate(line));
			}
			return alts;
		}
	}

	/// <summary>Read a standard Git packed-refs file to discover known references.</summary>
	/// <param name="avail">
	/// return collection of references. Any existing entries will be
	///            replaced if they are found in the packed-refs file.
	/// </param>
	/// <exception cref="TransportException">an error occurred reading from the packed refs file.</exception>
	protected internal virtual void ReadPackedRefs(Map<string, IRef> avail) {
		try {
			using (BufferedReader br = OpenReader(RootDir + Constants.PackedRefs))
			{
				ReadPackedRefsImpl(avail, br);
			}
		}
		catch (System.IO.FileNotFoundException notPacked) {
			// Perhaps it wasn't worthwhile, or is just an older repository.
		}
		catch (System.IO.IOException e) {
			throw new TransportException(URI, JGitText.Get().errorInPackedRefs, e);
		}
	}

	private void ReadPackedRefsImpl(Map<string, IRef> avail, BufferedReader br) {
		IRef last = null;
		bool peeled = false;
		for (; ; ) {
			string line = br.ReadLine();
			if (line == null) {
				break;
			}
			if (line[0] == '#') {
				if (line.StartsWithOrdinal(RefDirectory.PackedRefsHeader)) {
					line = line.Substring(RefDirectory.PackedRefsHeader.Length);
					peeled = line.Contains(PackedRefsTrait.Peeled.Value());
				}
				continue;
			}
			if (line[0] == '^') {
				if (last == null) {
					throw new TransportException(JGitText.Get().peeledLineBeforeRef);
				}
				ObjectId id = ObjectId.FromString(line.Substring(1));
				last = new ObjectIdRef.PeeledTag(IRef.Storage.Packed, last.Name, last.ObjectId, id);
				avail.Put(last.Name, last);
				continue;
			}
			int sp = line.IndexOfOrdinal(' ');
			if (sp < 0) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().unrecognizedRef, line));
			}
			ObjectId id_1 = ObjectId.FromString(line.SubstringTo(0, sp));
			string name = line.Substring(sp + 1);
			if (peeled) {
				last = new ObjectIdRef.PeeledNonTag(IRef.Storage.Packed, name, id_1);
			}
			else {
				last = new ObjectIdRef.Unpeeled(IRef.Storage.Packed, name, id_1);
			}
			avail.Put(last.Name, last);
		}
	}

	internal sealed class FileStream {
		internal readonly InputStream @in;

		internal readonly long length;

		/// <summary>Create a new stream of unknown length.</summary>
		/// <param name="i">
		/// stream containing the file data. This stream will be
		///            closed by the caller when reading is complete.
		/// </param>
		internal FileStream(InputStream i) {
			@in = i;
			length = -1;
		}

		/// <summary>Create a new stream of known length.</summary>
		/// <param name="i">
		/// stream containing the file data. This stream will be
		///            closed by the caller when reading is complete.
		/// </param>
		/// <param name="n">
		/// total number of bytes available for reading through
		///            <c>i</c>.
		/// </param>
		internal FileStream(InputStream i, long n) {
			@in = i;
			length = n;
		}

		internal byte[] ToArray() {
			try {
				if (length >= 0) {
					byte[] r = new byte[(int)length];
					IO.ReadFully(@in, r, 0, r.Length);
					return r;
				}
				ByteArrayOutputStream r_1 = new ByteArrayOutputStream();
				byte[] buf = new byte[2048];
				int n;
				while ((n = @in.Read(buf)) >= 0) {
					r_1.Write(buf, 0, n);
				}
				return r_1.ToByteArray();
			}
			finally {
				@in.Close();
			}
		}
	}
}
