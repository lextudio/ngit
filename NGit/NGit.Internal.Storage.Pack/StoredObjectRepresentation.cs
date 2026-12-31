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
	[Sharpen.JavaName("WEIGHT_UNKNOWN")] public const int WeightUnknown = Integer.MAX_VALUE;

	/// <summary>Stored in pack format, as a delta to another object.</summary>
	[Sharpen.JavaName("PACK_DELTA")] public const int PackDelta = 0;

	/// <summary>Stored in pack format, without delta.</summary>
	[Sharpen.JavaName("PACK_WHOLE")] public const int PackWhole = 1;

	/// <summary>Only available after inflating to canonical format.</summary>
	[Sharpen.JavaName("FORMAT_OTHER")] public const int FormatOther = 2;

	/// <summary>Get relative size of this object's packed form.</summary>
	/// <value>
	/// relative size of this object's packed form. The special value
	///         <see cref="StoredObjectRepresentation.WeightUnknown"/> can be returned to indicate the
	///         implementation doesn't know, or cannot supply the weight up
	///         front.
	/// </value>
	public virtual int Weight => WeightUnknown;

	/// <summary>Get the storage format type</summary>
	/// <value>
	/// the storage format type, which must be one of
	///         <see cref="StoredObjectRepresentation.PackDelta"/>, <see cref="StoredObjectRepresentation.PackWhole"/>, or
	///         <see cref="StoredObjectRepresentation.FormatOther"/>.
	/// </value>
	public virtual int Format => FormatOther;

	/// <summary>
	/// Get identity of the object this delta applies to in order to recover the
	/// original object content.
	/// </summary>
	/// <value>
	/// identity of the object this delta applies to in order to recover
	///         the original object content. This method should only be called if
	///         <see cref="StoredObjectRepresentation.Format"/> returned <see cref="StoredObjectRepresentation.PackDelta"/>.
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
		return fmt == PackDelta || fmt == PackWhole;
	}
}
