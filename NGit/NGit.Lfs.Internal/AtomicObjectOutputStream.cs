/*
 * Copyright (C) 2015, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Internal;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;
using Constants = NGit.Lfs.Lib.Constants;
using CorruptLongObjectException = NGit.Lfs.Errors.CorruptLongObjectException;
using LockFile = NGit.Internal.Storage.File.LockFile;
using LongObjectId = NGit.Lfs.Lib.LongObjectId;

/*
 * Output stream writing content to a
 * {@link org.eclipse.jgit.internal.storage.file.LockFile} which is committed on
 * close(). The stream checks if the hash of the stream content matches the id.
 */
public class AtomicObjectOutputStream : OutputStream {
	private LockFile locked;

	private DigestOutputStream @out;

	private bool aborted;

	private AnyLongObjectId id;

	/*
	 * Constructor for AtomicObjectOutputStream.
	 *
	 * @param path
	 *            a {@link java.nio.file.Path} object.
	 * @param id
	 *            a {@link org.eclipse.jgit.lfs.lib.AnyLongObjectId} object.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public AtomicObjectOutputStream(Path path, AnyLongObjectId id) {
		locked = new LockFile(path.ToFile());
		locked.Lock();
		this.id = id;
		@out = new DigestOutputStream(locked.GetOutputStream(), Constants.NewMessageDigest());
	}

	/*
	 * Constructor for AtomicObjectOutputStream.
	 *
	 * @param path
	 *            a {@link java.nio.file.Path} object.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public AtomicObjectOutputStream(Path path) : this(path, null) {
	}

	/*
	 * Get the <code>id</code>.
	 *
	 * @return content hash of the object which was streamed through this
	 *         stream. May return {@code null} if called before closing this
	 *         stream.
	 */
	public virtual AnyLongObjectId GetId() {
		return id;
	}

	public override void Write(int b) {
		@out.Write(b);
	}

	public override void Write(byte[] b) {
		@out.Write(b);
	}

	public override void Write(byte[] b, int off, int len) {
		@out.Write(b, off, len);
	}

	public override void Close() {
		@out.Close();
		if (!aborted) {
			if (id != null) {
				VerifyHash();
			}
			else {
				id = LongObjectId.FromRaw(@out.GetMessageDigest().Digest());
			}
			locked.Commit();
		}
	}

	private void VerifyHash() {
		AnyLongObjectId contentHash = LongObjectId.FromRaw(@out.GetMessageDigest().Digest());
		if (!contentHash.Equals(id)) {
			Abort();
			throw new CorruptLongObjectException(id, contentHash, MessageFormat.Format(LfsText.Get().corruptLongObject, contentHash, id));
		}
	}

	/*
	 * Aborts the stream. Temporary file will be deleted
	 */
	public virtual void Abort() {
		locked.Unlock();
		aborted = true;
	}
}
