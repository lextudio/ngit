/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using JGitText = NGit.Internal.JGitText;
using RevBlob = NGit.Revwalk.RevBlob;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/*
 * Mutable formatter to construct a single tree object.
 *
 * This formatter does not process subtrees. Callers must handle creating each
 * subtree on their own.
 *
 * To maintain good performance for bulk operations, this formatter does not
 * validate its input. Callers are responsible for ensuring the resulting tree
 * object is correctly well formed by writing entries in the correct order.
 */
public class TreeFormatter {
	/*
	 * Compute the size of a tree entry record.
	 *
	 * This method can be used to estimate the correct size of a tree prior to
	 * allocating a formatter. Getting the size correct at allocation time
	 * ensures the internal buffer is sized correctly, reducing copying.
	 *
	 * @param mode
	 *            the mode the entry will have.
	 * @param nameLen
	 *            the length of the name, in bytes.
	 * @return the length of the record.
	 */
	public static int EntrySize(FileMode mode, int nameLen) {
		return mode.CopyToLength() + nameLen + Constants.OBJECT_ID_LENGTH + 2;
	}

	private byte[] buf;

	private int ptr;

	private TemporaryBuffer.Heap overflowBuffer;

	/*
	 * Create an empty formatter with a default buffer size.
	 */
	public TreeFormatter() : this(8192) {
	}

	/*
	 * Create an empty formatter with the specified buffer size.
	 *
	 * @param size
	 *            estimated size of the tree, in bytes. Callers can use
	 *            {@link #entrySize(FileMode, int)} to estimate the size of each
	 *            entry in advance of allocating the formatter.
	 */
	public TreeFormatter(int size) {
		buf = new byte[size];
	}

	/*
	 * Add a link to a submodule commit, mode is {@link org.eclipse.jgit.lib.FileMode#GITLINK}.
	 *
	 * @param name
	 *            name of the entry.
	 * @param commit
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(string name, RevCommit commit) {
		Append(name, FileMode.GITLINK, commit);
	}

	/*
	 * Add a subtree, mode is {@link org.eclipse.jgit.lib.FileMode#TREE}.
	 *
	 * @param name
	 *            name of the entry.
	 * @param tree
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(string name, RevTree tree) {
		Append(name, FileMode.TREE, tree);
	}

	/*
	 * Add a regular file, mode is {@link org.eclipse.jgit.lib.FileMode#REGULAR_FILE}.
	 *
	 * @param name
	 *            name of the entry.
	 * @param blob
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(string name, RevBlob blob) {
		Append(name, FileMode.REGULAR_FILE, blob);
	}

	/*
	 * Append any entry to the tree.
	 *
	 * @param name
	 *            name of the entry.
	 * @param mode
	 *            mode describing the treatment of {@code id}.
	 * @param id
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(string name, FileMode mode, AnyObjectId id) {
		Append(Constants.Encode(name), mode, id);
	}

	/*
	 * Append any entry to the tree.
	 *
	 * @param name
	 *            name of the entry. The name should be UTF-8 encoded, but file
	 *            name encoding is not a well defined concept in Git.
	 * @param mode
	 *            mode describing the treatment of {@code id}.
	 * @param id
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(byte[] name, FileMode mode, AnyObjectId id) {
		Append(name, 0, name.Length, mode, id);
	}

	/*
	 * Append any entry to the tree.
	 *
	 * @param nameBuf
	 *            buffer holding the name of the entry. The name should be UTF-8
	 *            encoded, but file name encoding is not a well defined concept
	 *            in Git.
	 * @param namePos
	 *            first position within {@code nameBuf} of the name data.
	 * @param nameLen
	 *            number of bytes from {@code nameBuf} to use as the name.
	 * @param mode
	 *            mode describing the treatment of {@code id}.
	 * @param id
	 *            the ObjectId to store in this entry.
	 */
	public virtual void Append(byte[] nameBuf, int namePos, int nameLen, FileMode mode, AnyObjectId id) {
		Append(nameBuf, namePos, nameLen, mode, id, false);
	}

	/*
	 * Append any entry to the tree.
	 *
	 * @param nameBuf
	 *            buffer holding the name of the entry. The name should be UTF-8
	 *            encoded, but file name encoding is not a well defined concept
	 *            in Git.
	 * @param namePos
	 *            first position within {@code nameBuf} of the name data.
	 * @param nameLen
	 *            number of bytes from {@code nameBuf} to use as the name.
	 * @param mode
	 *            mode describing the treatment of {@code id}.
	 * @param id
	 *            the ObjectId to store in this entry.
	 * @param allowEmptyName
	 *            allow an empty filename (creating a corrupt tree)
	 * @since 4.6
	 */
	public virtual void Append(byte[] nameBuf, int namePos, int nameLen, FileMode mode, AnyObjectId id, bool allowEmptyName) {
		if (nameLen == 0 && !allowEmptyName) {
			throw new System.ArgumentException(JGitText.Get().invalidTreeZeroLengthName);
		}
		if (FmtBuf(nameBuf, namePos, nameLen, mode)) {
			id.CopyRawTo(buf, ptr);
			ptr += Constants.OBJECT_ID_LENGTH;
		}
		else {
			try {
				FmtOverflowBuffer(nameBuf, namePos, nameLen, mode);
				id.CopyRawTo(overflowBuffer);
			}
			catch (System.IO.IOException badBuffer) {
				// This should never occur.
				throw new Sharpen.RuntimeException(Throwables.TextOf(badBuffer), badBuffer);
			}
		}
	}

	/*
	 * Append any entry to the tree.
	 *
	 * @param nameBuf
	 *            buffer holding the name of the entry. The name should be UTF-8
	 *            encoded, but file name encoding is not a well defined concept
	 *            in Git.
	 * @param namePos
	 *            first position within {@code nameBuf} of the name data.
	 * @param nameLen
	 *            number of bytes from {@code nameBuf} to use as the name.
	 * @param mode
	 *            mode describing the treatment of {@code id}.
	 * @param idBuf
	 *            buffer holding the raw ObjectId of the entry.
	 * @param idPos
	 *            first position within {@code idBuf} to copy the id from.
	 */
	public virtual void Append(byte[] nameBuf, int namePos, int nameLen, FileMode mode, byte[] idBuf, int idPos) {
		if (FmtBuf(nameBuf, namePos, nameLen, mode)) {
			JavaSystem.Arraycopy(idBuf, idPos, buf, ptr, Constants.OBJECT_ID_LENGTH);
			ptr += Constants.OBJECT_ID_LENGTH;
		}
		else {
			try {
				FmtOverflowBuffer(nameBuf, namePos, nameLen, mode);
				overflowBuffer.Write(idBuf, idPos, Constants.OBJECT_ID_LENGTH);
			}
			catch (System.IO.IOException badBuffer) {
				// This should never occur.
				throw new Sharpen.RuntimeException(Throwables.TextOf(badBuffer), badBuffer);
			}
		}
	}

	private bool FmtBuf(byte[] nameBuf, int namePos, int nameLen, FileMode mode) {
		if (buf == null || buf.Length < ptr + EntrySize(mode, nameLen)) {
			return false;
		}
		mode.CopyTo(buf, ptr);
		ptr += mode.CopyToLength();
		buf[ptr++] = unchecked((byte)(' '));
		JavaSystem.Arraycopy(nameBuf, namePos, buf, ptr, nameLen);
		ptr += nameLen;
		buf[ptr++] = 0;
		return true;
	}

	private void FmtOverflowBuffer(byte[] nameBuf, int namePos, int nameLen, FileMode mode) {
		if (buf != null) {
			overflowBuffer = new TemporaryBuffer.Heap(Integer.MAX_VALUE);
			overflowBuffer.Write(buf, 0, ptr);
			buf = null;
		}
		mode.CopyTo(overflowBuffer);
		overflowBuffer.Write((sbyte)(unchecked((byte)(' '))));
		overflowBuffer.Write(nameBuf, namePos, nameLen);
		overflowBuffer.Write((sbyte)(unchecked((byte)(0))));
	}

	/*
	 * Insert this tree and obtain its ObjectId.
	 *
	 * @param ins
	 *            the inserter to store the tree.
	 * @return computed ObjectId of the tree
	 * @throws java.io.IOException
	 *             the tree could not be stored.
	 */
	public virtual ObjectId InsertTo(ObjectInserter ins) {
		if (buf != null) {
			return ins.Insert(Constants.OBJ_TREE, buf, 0, ptr);
		}
		long len = overflowBuffer.Length();
		return ins.Insert(Constants.OBJ_TREE, len, overflowBuffer.OpenInputStream());
	}

	/*
	 * Compute the ObjectId for this tree
	 *
	 * @param ins a {@link org.eclipse.jgit.lib.ObjectInserter} object.
	 * @return ObjectId for this tree
	 */
	public virtual ObjectId ComputeId(ObjectInserter ins) {
		if (buf != null) {
			return ins.IdFor(Constants.OBJ_TREE, buf, 0, ptr);
		}
		long len = overflowBuffer.Length();
		try {
			return ins.IdFor(Constants.OBJ_TREE, len, overflowBuffer.OpenInputStream());
		}
		catch (System.IO.IOException e) {
			// this should never happen
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
	}

	/*
	 * Copy this formatter's buffer into a byte array.
	 *
	 * This method is not efficient, as it needs to create a copy of the
	 * internal buffer in order to supply an array of the correct size to the
	 * caller. If the buffer is just to pass to an ObjectInserter, consider
	 * using {@link org.eclipse.jgit.lib.ObjectInserter#insert(TreeFormatter)}
	 * instead.
	 *
	 * @return a copy of this formatter's buffer.
	 */
	public virtual byte[] ToByteArray() {
		if (buf != null) {
			byte[] r = new byte[ptr];
			JavaSystem.Arraycopy(buf, 0, r, 0, ptr);
			return r;
		}
		try {
			return overflowBuffer.ToByteArray();
		}
		catch (System.IO.IOException err) {
			// This should never happen, its read failure on a byte array.
			throw new Sharpen.RuntimeException(Throwables.TextOf(err), err);
		}
	}

	public override string ToString() {
		byte[] raw = ToByteArray();
		CanonicalTreeParser p = new CanonicalTreeParser();
		p.Reset(raw);
		StringBuilder r = new StringBuilder();
		r.Append("Tree={");
		if (!p.Eof()) {
			r.Append('\n');
			try {
				(new ObjectChecker()).CheckTree(raw);
			}
			catch (CorruptObjectException error) {
				r.Append("*** ERROR: ").Append(error.Message).Append("\n");
				r.Append('\n');
			}
		}
		while (!p.Eof()) {
			FileMode mode = p.GetEntryFileMode();
			r.Append(mode);
			r.Append(' ');
			r.Append(Constants.TypeString(mode.GetObjectType()));
			r.Append(' ');
			r.Append(p.GetEntryObjectId().Name());
			r.Append(' ');
			r.Append(p.GetEntryPathString());
			r.Append('\n');
			p.Next();
		}
		r.Append("}");
		return r.ToString();
	}
}
