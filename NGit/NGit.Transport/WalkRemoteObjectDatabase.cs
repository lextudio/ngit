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
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectIdRef = NGit.ObjectIdRef;
using PackedRefsTrait = NGit.PackedRefsTrait;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using TransportException = NGit.Errors.TransportException;

/*
 * Transfers object data through a dumb transport.
 * <p>
 * Implementations are responsible for resolving path names relative to the
 * <code>objects/</code> subdirectory of a single remote Git repository or
 * naked object database and make the content available as a Java input stream
 * for reading during fetch. The actual object traversal logic to determine the
 * names of files to retrieve is handled through the generic, protocol
 * independent {@link WalkFetchConnection}.
 */
internal abstract class WalkRemoteObjectDatabase {
	internal const string ROOT_DIR = "../";

	//$NON-NLS-1$
	internal const string INFO_PACKS = "info/packs";

	//$NON-NLS-1$
	internal const string INFO_REFS = "../info/refs";

	internal abstract URIish GetURI();

	/*
	 * Obtain the list of available packs (if any).
	 * <p>
	 * Pack names should be the file name in the packs directory, that is
	 * <code>pack-035760ab452d6eebd123add421f253ce7682355a.pack</code>. Index
	 * names should not be included in the returned collection.
	 *
	 * @return list of pack names; null or empty list if none are available.
	 * @throws IOException
	 *             The connection is unable to read the remote repository's list
	 *             of available pack files.
	 */
	internal abstract Collection<string> GetPackNames();

	/*
	 * Obtain alternate connections to alternate object databases (if any).
	 * <p>
	 * Alternates are typically read from the file
	 * {@link org.eclipse.jgit.lib.Constants#INFO_ALTERNATES} or
	 * {@link org.eclipse.jgit.lib.Constants#INFO_HTTP_ALTERNATES}.
	 * The content of each line must be resolved
	 * by the implementation and a new database reference should be returned to
	 * represent the additional location.
	 * <p>
	 * Alternates may reuse the same network connection handle, however the
	 * fetch connection will {@link #close()} each created alternate.
	 *
	 * @return list of additional object databases the caller could fetch from;
	 *         null or empty list if none are configured.
	 * @throws IOException
	 *             The connection is unable to read the remote repository's list
	 *             of configured alternates.
	 */
	internal abstract Collection<WalkRemoteObjectDatabase> GetAlternates();

	/*
	 * Open a single file for reading.
	 * <p>
	 * Implementors should make every attempt possible to ensure
	 * {@link FileNotFoundException} is used when the remote object does not
	 * exist. However when fetching over HTTP some misconfigured servers may
	 * generate a 200 OK status message (rather than a 404 Not Found) with an
	 * HTML formatted message explaining the requested resource does not exist.
	 * Callers such as {@link WalkFetchConnection} are prepared to handle this
	 * by validating the content received, and assuming content that fails to
	 * match its hash is an incorrectly phrased FileNotFoundException.
	 * <p>
	 * This method is recommended for already compressed files like loose objects
	 * and pack files. For text files, see {@link #openReader(String)}.
	 *
	 * @param path
	 *            location of the file to read, relative to this objects
	 *            directory (e.g.
	 *            <code>cb/95df6ab7ae9e57571511ef451cf33767c26dd2</code> or
	 *            <code>pack/pack-035760ab452d6eebd123add421f253ce7682355a.pack</code>).
	 * @return a stream to read from the file. Never null.
	 * @throws FileNotFoundException
	 *             the requested file does not exist at the given location.
	 * @throws IOException
	 *             The connection is unable to read the remote's file, and the
	 *             failure occurred prior to being able to determine if the file
	 *             exists, or after it was determined to exist but before the
	 *             stream could be created.
	 */
	internal abstract WalkRemoteObjectDatabase.FileStream Open(string path);

	/*
	 * Create a new connection for a discovered alternate object database
	 * <p>
	 * This method is typically called by {@link #readAlternates(String)} when
	 * subclasses us the generic alternate parsing logic for their
	 * implementation of {@link #getAlternates()}.
	 *
	 * @param location
	 *            the location of the new alternate, relative to the current
	 *            object database.
	 * @return a new database connection that can read from the specified
	 *         alternate.
	 * @throws IOException
	 *             The database connection cannot be established with the
	 *             alternate, such as if the alternate location does not
	 *             actually exist and the connection's constructor attempts to
	 *             verify that.
	 */
	internal abstract WalkRemoteObjectDatabase OpenAlternate(string location);

	/*
	 * Close any resources used by this connection.
	 * <p>
	 * If the remote repository is contacted by a network socket this method
	 * must close that network socket, disconnecting the two peers. If the
	 * remote repository is actually local (same system) this method must close
	 * any open file handles used to read the "remote" repository.
	 */
	internal abstract void Close();

	/*
	 * Delete a file from the object database.
	 * <p>
	 * Path may start with <code>../</code> to request deletion of a file that
	 * resides in the repository itself.
	 * <p>
	 * When possible empty directories must be removed, up to but not including
	 * the current object database directory itself.
	 * <p>
	 * This method does not support deletion of directories.
	 *
	 * @param path
	 *            name of the item to be removed, relative to the current object
	 *            database.
	 * @throws IOException
	 *             deletion is not supported, or deletion failed.
	 */
	internal virtual void DeleteFile(string path) {
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().deletingNotSupported, path));
	}

	/*
	 * Open a remote file for writing.
	 * <p>
	 * Path may start with <code>../</code> to request writing of a file that
	 * resides in the repository itself.
	 * <p>
	 * The requested path may or may not exist. If the path already exists as a
	 * file the file should be truncated and completely replaced.
	 * <p>
	 * This method creates any missing parent directories, if necessary.
	 *
	 * @param path
	 *            name of the file to write, relative to the current object
	 *            database.
	 * @return stream to write into this file. Caller must close the stream to
	 *         complete the write request. The stream is not buffered and each
	 *         write may cause a network request/response so callers should
	 *         buffer to smooth out small writes.
	 * @param monitor
	 *            (optional) progress monitor to post write completion to during
	 *            the stream's close method.
	 * @param monitorTask
	 *            (optional) task name to display during the close method.
	 * @throws IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	internal virtual OutputStream WriteFile(string path, ProgressMonitor monitor, string monitorTask) {
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().writingNotSupported, path));
	}

	/*
	 * Atomically write a remote file.
	 * <p>
	 * This method attempts to perform as atomic of an update as it can,
	 * reducing (or eliminating) the time that clients might be able to see
	 * partial file content. This method is not suitable for very large
	 * transfers as the complete content must be passed as an argument.
	 * <p>
	 * Path may start with <code>../</code> to request writing of a file that
	 * resides in the repository itself.
	 * <p>
	 * The requested path may or may not exist. If the path already exists as a
	 * file the file should be truncated and completely replaced.
	 * <p>
	 * This method creates any missing parent directories, if necessary.
	 *
	 * @param path
	 *            name of the file to write, relative to the current object
	 *            database.
	 * @param data
	 *            complete new content of the file.
	 * @throws IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	internal virtual void WriteFile(string path, byte[] data) {
		using (OutputStream os = WriteFile(path, null, null))
		{
			os.Write(data);
		}
	}

	/*
	 * Delete a loose ref from the remote repository.
	 *
	 * @param name
	 *            name of the ref within the ref space, for example
	 *            <code>refs/heads/pu</code>.
	 * @throws IOException
	 *             deletion is not supported, or deletion failed.
	 */
	internal virtual void DeleteRef(string name) {
		DeleteFile(ROOT_DIR + name);
	}

	/*
	 * Delete a reflog from the remote repository.
	 *
	 * @param name
	 *            name of the ref within the ref space, for example
	 *            <code>refs/heads/pu</code>.
	 * @throws IOException
	 *             deletion is not supported, or deletion failed.
	 */
	internal virtual void DeleteRefLog(string name) {
		DeleteFile(ROOT_DIR + Constants.LOGS + "/" + name);
		//$NON-NLS-1$
	}

	/*
	 * Overwrite (or create) a loose ref in the remote repository.
	 * <p>
	 * This method creates any missing parent directories, if necessary.
	 *
	 * @param name
	 *            name of the ref within the ref space, for example
	 *            <code>refs/heads/pu</code>.
	 * @param value
	 *            new value to store in this ref. Must not be null.
	 * @throws IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	internal virtual void WriteRef(string name, ObjectId value) {
		ByteArrayOutputStream b;
		b = new ByteArrayOutputStream(Constants.OBJECT_ID_STRING_LENGTH + 1);
		value.CopyTo(b);
		b.Write('\n');
		WriteFile(ROOT_DIR + name, b.ToByteArray());
	}

	/*
	 * Rebuild the {@link #INFO_PACKS} for dumb transport clients.
	 * <p>
	 * This method rebuilds the contents of the {@link #INFO_PACKS} file to
	 * match the passed list of pack names.
	 *
	 * @param packNames
	 *            names of available pack files, in the order they should appear
	 *            in the file. Valid pack name strings are of the form
	 *            <code>pack-035760ab452d6eebd123add421f253ce7682355a.pack</code>.
	 * @throws IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	internal virtual void WriteInfoPacks(Collection<string> packNames) {
		StringBuilder w = new StringBuilder();
		foreach (string n in packNames) {
			w.Append("P ");
			//$NON-NLS-1$
			w.Append(n);
			w.Append('\n');
		}
		WriteFile(INFO_PACKS, Constants.EncodeASCII(w.ToString()));
	}

	/*
	 * Open a buffered reader around a file.
	 * <p>
	 * This method is suitable for reading line-oriented resources like
	 * <code>info/packs</code>, <code>info/refs</code>, and the alternates list.
	 *
	 * @return a stream to read from the file. Never null.
	 * @param path
	 *            location of the file to read, relative to this objects
	 *            directory (e.g. <code>info/packs</code>).
	 * @throws FileNotFoundException
	 *             the requested file does not exist at the given location.
	 * @throws IOException
	 *             The connection is unable to read the remote's file, and the
	 *             failure occurred prior to being able to determine if the file
	 *             exists, or after it was determined to exist but before the
	 *             stream could be created.
	 */
	internal virtual BufferedReader OpenReader(string path) {
		InputStream @is = Open(path).@in;
		return new BufferedReader(new InputStreamReader(@is, StandardCharsets.UTF_8));
	}

	/*
	 * Read a standard Git alternates file to discover other object databases.
	 * <p>
	 * This method is suitable for reading the standard formats of the
	 * alternates file, such as found in <code>objects/info/alternates</code>
	 * or <code>objects/info/http-alternates</code> within a Git repository.
	 * <p>
	 * Alternates appear one per line, with paths expressed relative to this
	 * object database.
	 *
	 * @param listPath
	 *            location of the alternate file to read, relative to this
	 *            object database (e.g. <code>info/alternates</code>).
	 * @return the list of discovered alternates. Empty list if the file exists,
	 *         but no entries were discovered.
	 * @throws FileNotFoundException
	 *             the requested file does not exist at the given location.
	 * @throws IOException
	 *             The connection is unable to read the remote's file, and the
	 *             failure occurred prior to being able to determine if the file
	 *             exists, or after it was determined to exist but before the
	 *             stream could be created.
	 */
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

	/*
	 * Read a standard Git packed-refs file to discover known references.
	 *
	 * @param avail
	 *            return collection of references. Any existing entries will be
	 *            replaced if they are found in the packed-refs file.
	 * @throws org.eclipse.jgit.errors.TransportException
	 *             an error occurred reading from the packed refs file.
	 */
	protected internal virtual void ReadPackedRefs(Map<string, Ref> avail) {
		try {
			using (BufferedReader br = OpenReader(ROOT_DIR + Constants.PACKED_REFS))
			{
				ReadPackedRefsImpl(avail, br);
			}
		}
		catch (System.IO.FileNotFoundException notPacked) {
			// Perhaps it wasn't worthwhile, or is just an older repository.
		}
		catch (System.IO.IOException e) {
			throw new TransportException(GetURI(), JGitText.Get().errorInPackedRefs, e);
		}
	}

	private void ReadPackedRefsImpl(Map<string, Ref> avail, BufferedReader br) {
		Ref last = null;
		bool peeled = false;
		for (; ; ) {
			string line = br.ReadLine();
			if (line == null) {
				break;
			}
			if (line[0] == '#') {
				if (line.StartsWithOrdinal(RefDirectory.PACKED_REFS_HEADER)) {
					line = line.Substring(RefDirectory.PACKED_REFS_HEADER.Length);
					peeled = line.Contains(PackedRefsTrait.PEELED.Value());
				}
				continue;
			}
			if (line[0] == '^') {
				if (last == null) {
					throw new TransportException(JGitText.Get().peeledLineBeforeRef);
				}
				ObjectId id = ObjectId.FromString(line.Substring(1));
				last = new ObjectIdRef.PeeledTag(Ref.Storage.PACKED, last.GetName(), last.GetObjectId(), id);
				avail.Put(last.GetName(), last);
				continue;
			}
			int sp = line.IndexOfOrdinal(' ');
			if (sp < 0) {
				throw new TransportException(MessageFormat.Format(JGitText.Get().unrecognizedRef, line));
			}
			ObjectId id_1 = ObjectId.FromString(line.SubstringTo(0, sp));
			string name = line.Substring(sp + 1);
			if (peeled) {
				last = new ObjectIdRef.PeeledNonTag(Ref.Storage.PACKED, name, id_1);
			}
			else {
				last = new ObjectIdRef.Unpeeled(Ref.Storage.PACKED, name, id_1);
			}
			avail.Put(last.GetName(), last);
		}
	}

	internal sealed class FileStream {
		internal readonly InputStream @in;

		internal readonly long length;

		/*
		 * Create a new stream of unknown length.
		 *
		 * @param i
		 *            stream containing the file data. This stream will be
		 *            closed by the caller when reading is complete.
		 */
		internal FileStream(InputStream i) {
			@in = i;
			length = -1;
		}

		/*
		 * Create a new stream of known length.
		 *
		 * @param i
		 *            stream containing the file data. This stream will be
		 *            closed by the caller when reading is complete.
		 * @param n
		 *            total number of bytes available for reading through
		 *            <code>i</code>.
		 */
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
