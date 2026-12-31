/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using ObjectId = NGit.ObjectId;

/// <summary>
/// An object representation
/// <see cref="PackWriter"/> can consider for
/// packing.
/// </summary>
public class StoredObjectRepresentation {
	/// <summary>Special unknown value for <see cref="StoredObjectRepresentation.Weight"/>.</summary>
	public const int WEIGHT_UNKNOWN = Integer.MAX_VALUE;

	/// <summary>Stored in pack format, as a delta to another object.</summary>
	public const int PACK_DELTA = 0;

	/// <summary>Stored in pack format, without delta.</summary>
	public const int PACK_WHOLE = 1;

	/// <summary>Only available after inflating to canonical format.</summary>
	public const int FORMAT_OTHER = 2;

	/// <summary>Get relative size of this object's packed form.</summary>
	/// <value>
	/// relative size of this object's packed form. The special value
	///         <see cref="StoredObjectRepresentation.WEIGHT_UNKNOWN"/> can be returned to indicate the
	///         implementation doesn't know, or cannot supply the weight up
	///         front.
	/// </value>
	public virtual int Weight => WEIGHT_UNKNOWN;

	/// <summary>Get the storage format type</summary>
	/// <value>
	/// the storage format type, which must be one of
	///         <see cref="StoredObjectRepresentation.PACK_DELTA"/>, <see cref="StoredObjectRepresentation.PACK_WHOLE"/>, or
	///         <see cref="StoredObjectRepresentation.FORMAT_OTHER"/>.
	/// </value>
	public virtual int Format => FORMAT_OTHER;

	/// <summary>
	/// Get identity of the object this delta applies to in order to recover the
	/// original object content.
	/// </summary>
	/// <value>
	/// identity of the object this delta applies to in order to recover
	///         the original object content. This method should only be called if
	///         <see cref="StoredObjectRepresentation.Format"/> returned <see cref="StoredObjectRepresentation.PACK_DELTA"/>.
	/// </value>
	public virtual ObjectId DeltaBase => null;

	/// <summary>
	/// Whether the current representation of the object has had delta
	/// compression attempted on it.
	/// </summary>
	/// <returns>
	/// whether the current representation of the object has had delta
	///         compression attempted on it.
	/// </returns>
	public virtual bool WasDeltaAttempted() {
		int fmt = Format;
		return fmt == PACK_DELTA || fmt == PACK_WHOLE;
	}
}
