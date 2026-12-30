/*
 * Copyright (C) 2015, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Errors;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;

/*
 * Thrown when an object id is given that doesn't match the hash of the object's
 * content
 *
 * @since 4.3
 */
public class CorruptLongObjectException : System.ArgumentException {
	private readonly AnyLongObjectId id;

	private readonly AnyLongObjectId contentHash;

	/*
	 * Corrupt long object detected.
	 *
	 * @param id
	 *            id of the long object
	 * @param contentHash
	 *            hash of the long object's content
	 * @param message a {@link java.lang.String} object.
	 */
	public CorruptLongObjectException(AnyLongObjectId id, AnyLongObjectId contentHash, string message) : base(message) {
		this.id = id;
		this.contentHash = contentHash;
	}

	/*
	 * Get the <code>id</code> of the object.
	 *
	 * @return the id of the object, i.e. the expected hash of the object's
	 *         content
	 */
	public virtual AnyLongObjectId GetId() {
		return id;
	}

	/*
	 * Get the <code>contentHash</code>.
	 *
	 * @return the actual hash of the object's content which doesn't match the
	 *         object's id when this exception is thrown which signals that the
	 *         object has been corrupted
	 */
	public virtual AnyLongObjectId GetContentHash() {
		return contentHash;
	}
}
