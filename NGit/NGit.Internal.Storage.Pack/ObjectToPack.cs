/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>
/// Per-object state used by
/// <see cref="PackWriter"/>.
/// </summary>
/// <remarks>
/// <c>PackWriter</c> uses this class to track the things it needs to include in
/// the newly generated pack file, and how to efficiently obtain the raw data for
/// each object as they are written to the output stream.
/// </remarks>
public class ObjectToPack : PackedObjectInfo {
	private const int REUSE_AS_IS = 1 << 0;

	private const int DELTA_ATTEMPTED = 1 << 1;

	private const int DO_NOT_DELTA = 1 << 2;

	private const int EDGE = 1 << 3;

	private const int ATTEMPT_DELTA_MASK = REUSE_AS_IS | DELTA_ATTEMPTED;

	private const int TYPE_SHIFT = 5;

	private const int EXT_SHIFT = 8;

	private const int EXT_MASK = 0xf;

	private const int DELTA_SHIFT = 12;

	private const int NON_EXT_MASK = ~(EXT_MASK << EXT_SHIFT);

	private const int NON_DELTA_MASK = 0xfff;

	/// <summary>Other object being packed that this will delta against.</summary>
	private ObjectId deltaBase;

	/// <summary>Bit field, from bit 0 to bit 31:</summary>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>1 bit: canReuseAsIs</description></item>
	/// <item><description>1 bit: deltaAttempted</description></item>
	/// <item><description>1 bit: doNotDelta</description></item>
	/// <item><description>1 bit: edgeObject</description></item>
	/// <item><description>1 bit: unused</description></item>
	/// <item><description>3 bits: type</description></item>
	/// <item><description>4 bits: subclass flags (if any)</description></item>
	/// <item><description>--</description></item>
	/// <item><description>20 bits: deltaDepth</description></item>
	/// </list>
	/// </remarks>
	private int flags;

	/// <summary>Hash of the object's tree path.</summary>
	private int pathHash;

	/// <summary>If present, deflated delta instruction stream for this object.</summary>
	private DeltaCache.Ref cachedDelta;

	/// <summary>Construct for the specified object id.</summary>
	/// <param name="src">object id of object for packing</param>
	/// <param name="type">real type code of the object, not its in-pack type.</param>
	public ObjectToPack(AnyObjectId src, int type) : base(src) {
		flags = type << TYPE_SHIFT;
	}

	/// <summary>
	/// Get delta base object id if object is going to be packed in delta
	/// representation
	/// </summary>
	/// <value>
	/// delta base object id if object is going to be packed in delta
	///         representation; null otherwise - if going to be packed as a whole
	///         object.
	/// </value>
	public ObjectId DeltaBaseId => deltaBase;

	/// <summary>
	/// Get delta base object to pack if object is going to be packed in delta
	/// representation and delta is specified as object to pack
	/// </summary>
	/// <value>
	/// delta base object to pack if object is going to be packed in
	///         delta representation and delta is specified as object to pack;
	///         null otherwise - if going to be packed as a whole object or delta
	///         base is specified only as id.
	/// </value>
	public ObjectToPack DeltaBase {
		get {
			if (deltaBase is ObjectToPack) {
				return (ObjectToPack)deltaBase;
			}
			return null;
		}
	}

	/// <summary>
	/// Set delta base for the object. Delta base set by this method is used
	/// by <see cref="PackWriter"/> to write object - determines its representation
	/// in a created pack.
	/// </summary>
	/// <param name="deltaBase">
	/// delta base object or null if object should be packed as a
	///            whole object.
	/// </param>
	internal void SetDeltaBase(ObjectId deltaBase) {
		this.deltaBase = deltaBase;
	}

	internal void SetCachedDelta(DeltaCache.Ref data) {
		cachedDelta = data;
	}

	internal DeltaCache.Ref PopCachedDelta() {
		DeltaCache.Ref r = cachedDelta;
		if (r != null) {
			cachedDelta = null;
		}
		return r;
	}

	internal void ClearDeltaBase() {
		this.deltaBase = null;
		if (cachedDelta != null) {
			cachedDelta.Clear();
			cachedDelta.Enqueue();
			cachedDelta = null;
		}
	}

	/// <summary>Whether object is going to be written as delta</summary>
	/// <value>true if object is going to be written as delta; false otherwise.</value>
	public bool IsDeltaRepresentation => deltaBase != null;

	/// <summary>
	/// Check if object is already written in a pack. This information is
	/// used to achieve delta-base precedence in a pack file.
	/// </summary>
	/// <value>true if object is already written; false otherwise.</value>
	public bool IsWritten {
		get {
			return 1 < Offset;
			// markWantWrite sets 1.
		}
	}

	public sealed override int Type => (flags >> TYPE_SHIFT) & 0x7;

	internal int DeltaDepth {
		get {
			return flags >>> DELTA_SHIFT;
		}
		set {
			flags = (value << DELTA_SHIFT) | (flags & NON_DELTA_MASK);
		}
	}

	internal int ChainLength {
		get {
			return DeltaDepth;
		}
		set {
			DeltaDepth = value;
		}
	}

	internal void ClearChainLength() {
		flags &= NON_DELTA_MASK;
	}

	internal bool WantWrite() {
		return Offset == 1;
	}

	internal void MarkWantWrite() {
		Offset = 1;
	}

	/// <summary>
	/// Whether an existing representation was selected to be reused as-is into
	/// the pack stream.
	/// </summary>
	/// <value>
	/// true if an existing representation was selected to be reused
	///         as-is into the pack stream.
	/// </value>
	public bool IsReuseAsIs => (flags & REUSE_AS_IS) != 0;

	internal void SetReuseAsIs() {
		flags |= REUSE_AS_IS;
	}

	/// <summary>Forget the reuse information previously stored.</summary>
	/// <remarks>
	/// Implementations may subclass this method, but they must also invoke the
	/// super version with <c>super.clearReuseAsIs()</c> to ensure the flag is
	/// properly cleared for the writer.
	/// </remarks>
	protected internal virtual void ClearReuseAsIs() {
		flags &= ~REUSE_AS_IS;
	}

	internal bool IsDoNotDelta => (flags & DO_NOT_DELTA) != 0;

	internal void SetDoNotDelta() {
		flags |= DO_NOT_DELTA;
	}

	internal bool IsEdge => (flags & EDGE) != 0;

	internal void SetEdge() {
		flags |= EDGE;
	}

	internal bool DoNotAttemptDelta() {
		// Do not attempt if delta attempted and object reuse.
		return (flags & ATTEMPT_DELTA_MASK) == ATTEMPT_DELTA_MASK;
	}

	internal void SetDeltaAttempted(bool deltaAttempted) {
		if (deltaAttempted) {
			flags |= DELTA_ATTEMPTED;
		}
		else {
			flags &= ~DELTA_ATTEMPTED;
		}
	}

	/// <summary>Get the extended flags on this object, in the range [0x0, 0xf].</summary>
	/// <value>the extended flags on this object, in the range [0x0, 0xf].</value>
	protected internal int ExtendedFlags {
		get {
			return (flags >>> EXT_SHIFT) & EXT_MASK;
		}
		set {
			flags = ((value & EXT_MASK) << EXT_SHIFT) | (flags & NON_EXT_MASK);
		}
	}

	/// <summary>
	/// Determine if a particular extended flag bit has been set.
	///
	/// This implementation may be faster than calling
	/// <see cref="ObjectToPack.ExtendedFlags"/> and testing the result.
	/// </summary>
	/// <param name="flag">the flag mask to test, must be between 0x0 and 0xf.</param>
	/// <returns>true if any of the bits matching the mask are non-zero.</returns>
	protected internal bool IsExtendedFlag(int flag) {
		return (flags & (flag << EXT_SHIFT)) != 0;
	}

	/// <summary>
	/// Set an extended flag bit.
	///
	/// This implementation is more efficient than getting the extended flags,
	/// adding the bit, and setting them all back.
	/// </summary>
	/// <param name="flag">the bits to set, must be between 0x0 and 0xf.</param>
	protected internal void SetExtendedFlag(int flag) {
		flags |= (flag & EXT_MASK) << EXT_SHIFT;
	}

	/// <summary>
	/// Clear an extended flag bit.
	///
	/// This implementation is more efficient than getting the extended flags,
	/// removing the bit, and setting them all back.
	/// </summary>
	/// <param name="flag">the bits to clear, must be between 0x0 and 0xf.</param>
	protected internal void ClearExtendedFlag(int flag) {
		flags &= ~((flag & EXT_MASK) << EXT_SHIFT);
	}

	internal int Format {
		get {
			if (IsReuseAsIs) {
				if (IsDeltaRepresentation) {
					return StoredObjectRepresentation.PACK_DELTA;
				}
				return StoredObjectRepresentation.PACK_WHOLE;
			}
			return StoredObjectRepresentation.FORMAT_OTHER;
		}
	}

	// Overload weight into CRC since we don't need them at the same time.
	internal int Weight {
		get {
			return CRC;
		}
		set {
			CRC = value;
		}
	}

	internal int PathHash {
		get {
			return pathHash;
		}
		set {
			pathHash = value;
		}
	}

	internal int CachedSize {
		get {
			return pathHash;
		}
		set {
			pathHash = value;
		}
	}

	/// <summary>Remember a specific representation for reuse at a later time.</summary>
	/// <param name="ref">the object representation.</param>
	/// <remarks>
	/// Implementers should remember the representation chosen, so it can be
	/// reused at a later time.
	/// <see cref="PackWriter"/> may invoke this
	/// method multiple times for the same object, each time saving the current
	/// best representation found.
	/// </remarks>
	public virtual void Select(StoredObjectRepresentation @ref) {
		// Empty by default.
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		buf.Append("ObjectToPack[");
		buf.Append(Constants.TypeString(Type));
		buf.Append(" ");
		buf.Append(Name());
		if (WantWrite()) {
			buf.Append(" wantWrite");
		}
		if (IsReuseAsIs) {
			buf.Append(" reuseAsIs");
		}
		if (IsDoNotDelta) {
			buf.Append(" doNotDelta");
		}
		if (IsEdge) {
			buf.Append(" edge");
		}
		if (DeltaDepth > 0) {
			buf.Append(" depth=").Append(DeltaDepth);
		}
		if (IsDeltaRepresentation) {
			if (DeltaBase != null) {
				buf.Append(" base=inpack:").Append(DeltaBase.Name());
			}
			else {
				buf.Append(" base=edge:").Append(DeltaBaseId.Name());
			}
		}
		if (IsWritten) {
			buf.Append(" offset=").Append(Offset);
		}
		buf.Append("]");
		return buf.ToString();
	}
}
