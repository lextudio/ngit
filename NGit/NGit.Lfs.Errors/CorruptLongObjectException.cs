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

/// <summary>
/// Thrown when an object id is given that doesn't match the hash of the object's
/// content
/// </summary>
public class CorruptLongObjectException : System.ArgumentException {
	private readonly AnyLongObjectId id;

	private readonly AnyLongObjectId contentHash;

	/// <summary>Corrupt long object detected.</summary>
	/// <param name="id">id of the long object</param>
	/// <param name="contentHash">hash of the long object's content</param>
	/// <param name="message">a <c>java.lang.String</c> object.</param>
	public CorruptLongObjectException(AnyLongObjectId id, AnyLongObjectId contentHash, string message) : base(message) {
		this.id = id;
		this.contentHash = contentHash;
	}

	/// <summary>Get the <c>id</c> of the object.</summary>
	/// <value>
	/// the id of the object, i.e. the expected hash of the object's
	///         content
	/// </value>
	public virtual AnyLongObjectId Id => id;

	/// <summary>Get the <c>contentHash</c>.</summary>
	/// <value>
	/// the actual hash of the object's content which doesn't match the
	///         object's id when this exception is thrown which signals that the
	///         object has been corrupted
	/// </value>
	public virtual AnyLongObjectId ContentHash => contentHash;
}
