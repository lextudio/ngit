/*
 * Copyright (C) 2008-2009, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;

/// <summary>Description of an object stored in a pack file, including offset.</summary>
/// <remarks>
/// When objects are stored in packs Git needs the ObjectId and the offset
/// (starting position of the object data) to perform random-access reads of
/// objects from the pack. This extension of ObjectId includes the offset.
/// </remarks>
public class PackedObjectInfo : global::NGit.ObjectIdOwnerMap.Entry {
	private long offset;

	private int crc;

	private int type = Constants.OBJ_BAD;

	private long sizeBeforeInflating;

	private long fullSize;

	internal PackedObjectInfo(long headerOffset, int packedCRC, AnyObjectId id) : base(id) {
		offset = headerOffset;
		crc = packedCRC;
	}

	/// <summary>Create a new structure to remember information about an object.</summary>
	/// <param name="id">the identity of the object the new instance tracks.</param>
	public PackedObjectInfo(AnyObjectId id) : base(id) {
	}

	/// <summary>Get offset in pack when object has been already written</summary>
	/// <value>
	/// offset in pack when object has been already written, or 0 if it
	///         has not been written yet
	/// </value>
	public virtual long Offset {
		get {
			return offset;
		}
		set {
			this.offset = value;
		}
	}

	/// <summary>Get the 32 bit CRC checksum for the packed data.</summary>
	/// <value>the 32 bit CRC checksum for the packed data.</value>
	public virtual int CRC {
		get {
			return crc;
		}
		set {
			this.crc = value;
		}
	}

	/// <summary>Get the object type.</summary>
	/// <value>
	/// the object type. The default type is OBJ_BAD, which is considered
	///         as unknown or invalid type.
	/// </value>
	public virtual int Type => type;

	/// <summary>Record the object type if applicable.</summary>
	/// <param name="type">the object type.</param>
	public virtual void SetType(int type) {
		this.type = type;
	}

	/// <summary>
	/// Size in storage (maybe deflated and/or deltified).
	///
	/// This is the size in storage. In packs, this is the bytes used by the
	/// object contents (themselves or as deltas) compressed by zlib (deflated).
	/// </summary>
	/// <value>size in storage</value>
	internal virtual long Size {
		get {
			return sizeBeforeInflating;
		}
		set {
			this.sizeBeforeInflating = value;
		}
	}

	/// <summary>Get full size (inflated, undeltified)</summary>
	/// <value>size of the object (inflated, undeltified)</value>
	public virtual long FullSize {
		get {
			return fullSize;
		}
		set {
			this.fullSize = value;
		}
	}
}
