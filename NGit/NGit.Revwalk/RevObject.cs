/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;

/*
 * Base object type accessed during revision walking.
 */
public abstract class RevObject : global::NGit.ObjectIdOwnerMap.Entry {
	internal const int PARSED = 1;

	internal int flags;

	internal RevObject(AnyObjectId name) : base(name) {
	}

	internal abstract void ParseHeaders(RevWalk walk);

	internal abstract void ParseBody(RevWalk walk);

	/*
	 * Get Git object type. See {@link org.eclipse.jgit.lib.Constants}.
	 *
	 * @return object type
	 */
	public abstract int GetType();

	/*
	 * Get the name of this object.
	 *
	 * @return unique hash of this object.
	 */
	public ObjectId GetId() {
		return this;
	}

	/*
	 * Test to see if the flag has been set on this object.
	 *
	 * @param flag
	 *            the flag to test.
	 * @return true if the flag has been added to this object; false if not.
	 */
	public bool Has(RevFlag flag) {
		return (flags & flag.mask) != 0;
	}

	/*
	 * Test to see if any flag in the set has been set on this object.
	 *
	 * @param set
	 *            the flags to test.
	 * @return true if any flag in the set has been added to this object; false
	 *         if not.
	 */
	public bool HasAny(RevFlagSet set) {
		return (flags & set.mask) != 0;
	}

	/*
	 * Test to see if all flags in the set have been set on this object.
	 *
	 * @param set
	 *            the flags to test.
	 * @return true if all flags of the set have been added to this object;
	 *         false if some or none have been added.
	 */
	public bool HasAll(RevFlagSet set) {
		return (flags & set.mask) == set.mask;
	}

	/*
	 * Add a flag to this object.
	 * <p>
	 * If the flag is already set on this object then the method has no effect.
	 *
	 * @param flag
	 *            the flag to mark on this object, for later testing.
	 */
	public void Add(RevFlag flag) {
		flags |= flag.mask;
	}

	/*
	 * Add a set of flags to this object.
	 *
	 * @param set
	 *            the set of flags to mark on this object, for later testing.
	 */
	public void Add(RevFlagSet set) {
		flags |= set.mask;
	}

	/*
	 * Remove a flag from this object.
	 * <p>
	 * If the flag is not set on this object then the method has no effect.
	 *
	 * @param flag
	 *            the flag to remove from this object.
	 */
	public void Remove(RevFlag flag) {
		flags &= ~flag.mask;
	}

	/*
	 * Remove a set of flags from this object.
	 *
	 * @param set
	 *            the flag to remove from this object.
	 */
	public void Remove(RevFlagSet set) {
		flags &= ~set.mask;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		s.Append(Constants.TypeString(GetType()));
		s.Append(' ');
		s.Append(Name());
		s.Append(' ');
		AppendCoreFlags(s);
		return s.ToString();
	}

	/*
	 * Append a debug description of core RevFlags to a buffer.
	 *
	 * @param s
	 *            buffer to append a debug description of core RevFlags onto.
	 */
	protected internal virtual void AppendCoreFlags(StringBuilder s) {
		s.Append((flags & RevWalk.TOPO_DELAY) != 0 ? 'o' : '-');
		s.Append((flags & RevWalk.TOPO_QUEUED) != 0 ? 'q' : '-');
		s.Append((flags & RevWalk.TEMP_MARK) != 0 ? 't' : '-');
		s.Append((flags & RevWalk.REWRITE) != 0 ? 'r' : '-');
		s.Append((flags & RevWalk.UNINTERESTING) != 0 ? 'u' : '-');
		s.Append((flags & RevWalk.SEEN) != 0 ? 's' : '-');
		s.Append((flags & RevWalk.PARSED) != 0 ? 'p' : '-');
	}
}
