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

/*
 * Per-object state used by
 * {@link org.eclipse.jgit.internal.storage.pack.PackWriter}.
 * <p>
 * {@code PackWriter} uses this class to track the things it needs to include in
 * the newly generated pack file, and how to efficiently obtain the raw data for
 * each object as they are written to the output stream.
 */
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

	/* Other object being packed that this will delta against. */
	private ObjectId deltaBase;

	/*
	 * Bit field, from bit 0 to bit 31:
	 * <ul>
	 * <li>1 bit: canReuseAsIs</li>
	 * <li>1 bit: deltaAttempted</li>
	 * <li>1 bit: doNotDelta</li>
	 * <li>1 bit: edgeObject</li>
	 * <li>1 bit: unused</li>
	 * <li>3 bits: type</li>
	 * <li>4 bits: subclass flags (if any)</li>
	 * <li>--</li>
	 * <li>20 bits: deltaDepth</li>
	 * </ul>
	 */
	private int flags;

	/* Hash of the object's tree path. */
	private int pathHash;

	/* If present, deflated delta instruction stream for this object. */
	private DeltaCache.Ref cachedDelta;

	/*
	 * Construct for the specified object id.
	 *
	 * @param src
	 *            object id of object for packing
	 * @param type
	 *            real type code of the object, not its in-pack type.
	 */
	public ObjectToPack(AnyObjectId src, int type) : base(src) {
		flags = type << TYPE_SHIFT;
	}

	/*
	 * Get delta base object id if object is going to be packed in delta
	 * representation
	 *
	 * @return delta base object id if object is going to be packed in delta
	 *         representation; null otherwise - if going to be packed as a whole
	 *         object.
	 */
	public ObjectId GetDeltaBaseId() {
		return deltaBase;
	}

	/*
	 * Get delta base object to pack if object is going to be packed in delta
	 * representation and delta is specified as object to pack
	 *
	 * @return delta base object to pack if object is going to be packed in
	 *         delta representation and delta is specified as object to pack;
	 *         null otherwise - if going to be packed as a whole object or delta
	 *         base is specified only as id.
	 */
	public ObjectToPack GetDeltaBase() {
		if (deltaBase is ObjectToPack) {
			return (ObjectToPack)deltaBase;
		}
		return null;
	}

	/*
	 * Set delta base for the object. Delta base set by this method is used
	 * by {@link PackWriter} to write object - determines its representation
	 * in a created pack.
	 *
	 * @param deltaBase
	 *            delta base object or null if object should be packed as a
	 *            whole object.
	 *
	 */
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

	/*
	 * Whether object is going to be written as delta
	 *
	 * @return true if object is going to be written as delta; false otherwise.
	 */
	public bool IsDeltaRepresentation() {
		return deltaBase != null;
	}

	/*
	 * Check if object is already written in a pack. This information is
	 * used to achieve delta-base precedence in a pack file.
	 *
	 * @return true if object is already written; false otherwise.
	 */
	public bool IsWritten() {
		return 1 < GetOffset();
		// markWantWrite sets 1.
	}

	public sealed override int GetType() {
		return (flags >> TYPE_SHIFT) & 0x7;
	}

	internal int GetDeltaDepth() {
		return flags >>> DELTA_SHIFT;
	}

	internal void SetDeltaDepth(int d) {
		flags = (d << DELTA_SHIFT) | (flags & NON_DELTA_MASK);
	}

	internal int GetChainLength() {
		return GetDeltaDepth();
	}

	internal void SetChainLength(int len) {
		SetDeltaDepth(len);
	}

	internal void ClearChainLength() {
		flags &= NON_DELTA_MASK;
	}

	internal bool WantWrite() {
		return GetOffset() == 1;
	}

	internal void MarkWantWrite() {
		SetOffset(1);
	}

	/*
	 * Whether an existing representation was selected to be reused as-is into
	 * the pack stream.
	 *
	 * @return true if an existing representation was selected to be reused
	 *         as-is into the pack stream.
	 */
	public bool IsReuseAsIs() {
		return (flags & REUSE_AS_IS) != 0;
	}

	internal void SetReuseAsIs() {
		flags |= REUSE_AS_IS;
	}

	/*
	 * Forget the reuse information previously stored.
	 * <p>
	 * Implementations may subclass this method, but they must also invoke the
	 * super version with {@code super.clearReuseAsIs()} to ensure the flag is
	 * properly cleared for the writer.
	 */
	protected internal virtual void ClearReuseAsIs() {
		flags &= ~REUSE_AS_IS;
	}

	internal bool IsDoNotDelta() {
		return (flags & DO_NOT_DELTA) != 0;
	}

	internal void SetDoNotDelta() {
		flags |= DO_NOT_DELTA;
	}

	internal bool IsEdge() {
		return (flags & EDGE) != 0;
	}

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

	/*
	 * Get the extended flags on this object, in the range [0x0, 0xf].
	 *
	 * @return the extended flags on this object, in the range [0x0, 0xf].
	 */
	protected internal int GetExtendedFlags() {
		return (flags >>> EXT_SHIFT) & EXT_MASK;
	}

	/*
	 * Determine if a particular extended flag bit has been set.
	 *
	 * This implementation may be faster than calling
	 * {@link #getExtendedFlags()} and testing the result.
	 *
	 * @param flag
	 *            the flag mask to test, must be between 0x0 and 0xf.
	 * @return true if any of the bits matching the mask are non-zero.
	 */
	protected internal bool IsExtendedFlag(int flag) {
		return (flags & (flag << EXT_SHIFT)) != 0;
	}

	/*
	 * Set an extended flag bit.
	 *
	 * This implementation is more efficient than getting the extended flags,
	 * adding the bit, and setting them all back.
	 *
	 * @param flag
	 *            the bits to set, must be between 0x0 and 0xf.
	 */
	protected internal void SetExtendedFlag(int flag) {
		flags |= (flag & EXT_MASK) << EXT_SHIFT;
	}

	/*
	 * Clear an extended flag bit.
	 *
	 * This implementation is more efficient than getting the extended flags,
	 * removing the bit, and setting them all back.
	 *
	 * @param flag
	 *            the bits to clear, must be between 0x0 and 0xf.
	 */
	protected internal void ClearExtendedFlag(int flag) {
		flags &= ~((flag & EXT_MASK) << EXT_SHIFT);
	}

	/*
	 * Set the extended flags used by the subclass.
	 *
	 * Subclass implementations may store up to 4 bits of information inside of
	 * the internal flags field already used by the base ObjectToPack instance.
	 *
	 * @param extFlags
	 *            additional flag bits to store in the flags field. Due to space
	 *            constraints only values [0x0, 0xf] are permitted.
	 */
	protected internal void SetExtendedFlags(int extFlags) {
		flags = ((extFlags & EXT_MASK) << EXT_SHIFT) | (flags & NON_EXT_MASK);
	}

	internal int GetFormat() {
		if (IsReuseAsIs()) {
			if (IsDeltaRepresentation()) {
				return StoredObjectRepresentation.PACK_DELTA;
			}
			return StoredObjectRepresentation.PACK_WHOLE;
		}
		return StoredObjectRepresentation.FORMAT_OTHER;
	}

	// Overload weight into CRC since we don't need them at the same time.
	internal int GetWeight() {
		return GetCRC();
	}

	internal void SetWeight(int weight) {
		SetCRC(weight);
	}

	internal int GetPathHash() {
		return pathHash;
	}

	internal void SetPathHash(int hc) {
		pathHash = hc;
	}

	internal int GetCachedSize() {
		return pathHash;
	}

	internal void SetCachedSize(int sz) {
		pathHash = sz;
	}

	/*
	 * Remember a specific representation for reuse at a later time.
	 * <p>
	 * Implementers should remember the representation chosen, so it can be
	 * reused at a later time.
	 * {@link org.eclipse.jgit.internal.storage.pack.PackWriter} may invoke this
	 * method multiple times for the same object, each time saving the current
	 * best representation found.
	 *
	 * @param ref
	 *            the object representation.
	 */
	public virtual void Select(StoredObjectRepresentation @ref) {
		// Empty by default.
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		buf.Append("ObjectToPack[");
		buf.Append(Constants.TypeString(GetType()));
		buf.Append(" ");
		buf.Append(Name());
		if (WantWrite()) {
			buf.Append(" wantWrite");
		}
		if (IsReuseAsIs()) {
			buf.Append(" reuseAsIs");
		}
		if (IsDoNotDelta()) {
			buf.Append(" doNotDelta");
		}
		if (IsEdge()) {
			buf.Append(" edge");
		}
		if (GetDeltaDepth() > 0) {
			buf.Append(" depth=").Append(GetDeltaDepth());
		}
		if (IsDeltaRepresentation()) {
			if (GetDeltaBase() != null) {
				buf.Append(" base=inpack:").Append(GetDeltaBase().Name());
			}
			else {
				buf.Append(" base=edge:").Append(GetDeltaBaseId().Name());
			}
		}
		if (IsWritten()) {
			buf.Append(" offset=").Append(GetOffset());
		}
		buf.Append("]");
		return buf.ToString();
	}
}
