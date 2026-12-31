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

/// <summary>Base object type accessed during revision walking.</summary>
public abstract class RevObject : global::NGit.ObjectIdOwnerMap.Entry {
	[Sharpen.JavaName("PARSED")] internal const int Parsed = 1;

	internal int flags;

	internal RevObject(AnyObjectId name) : base(name) {
	}

	internal abstract void ParseHeaders(RevWalk walk);

	internal abstract void ParseBody(RevWalk walk);

	/// <summary>Get Git object type. See <see cref="Constants"/>.</summary>
	/// <value>object type</value>
	public abstract int Type { get; }

	/// <summary>Get the name of this object.</summary>
	/// <value>unique hash of this object.</value>
	public ObjectId Id => this;

	/// <summary>Test to see if the flag has been set on this object.</summary>
	/// <param name="flag">the flag to test.</param>
	/// <returns>true if the flag has been added to this object; false if not.</returns>
	public bool Has(RevFlag flag) {
		return (flags & flag.mask) != 0;
	}

	/// <summary>Test to see if any flag in the set has been set on this object.</summary>
	/// <param name="set">the flags to test.</param>
	/// <returns>
	/// true if any flag in the set has been added to this object; false
	///         if not.
	/// </returns>
	public bool HasAny(RevFlagSet set) {
		return (flags & set.mask) != 0;
	}

	/// <summary>Test to see if all flags in the set have been set on this object.</summary>
	/// <param name="set">the flags to test.</param>
	/// <returns>
	/// true if all flags of the set have been added to this object;
	///         false if some or none have been added.
	/// </returns>
	public bool HasAll(RevFlagSet set) {
		return (flags & set.mask) == set.mask;
	}

	/// <summary>Add a flag to this object.</summary>
	/// <param name="flag">the flag to mark on this object, for later testing.</param>
	/// <remarks>If the flag is already set on this object then the method has no effect.</remarks>
	public void Add(RevFlag flag) {
		flags |= flag.mask;
	}

	/// <summary>Add a set of flags to this object.</summary>
	/// <param name="set">the set of flags to mark on this object, for later testing.</param>
	public void Add(RevFlagSet set) {
		flags |= set.mask;
	}

	/// <summary>Remove a flag from this object.</summary>
	/// <param name="flag">the flag to remove from this object.</param>
	/// <remarks>If the flag is not set on this object then the method has no effect.</remarks>
	public void Remove(RevFlag flag) {
		flags &= ~flag.mask;
	}

	/// <summary>Remove a set of flags from this object.</summary>
	/// <param name="set">the flag to remove from this object.</param>
	public void Remove(RevFlagSet set) {
		flags &= ~set.mask;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		s.Append(Constants.TypeString(Type));
		s.Append(' ');
		s.Append(Name());
		s.Append(' ');
		AppendCoreFlags(s);
		return s.ToString();
	}

	/// <summary>Append a debug description of core RevFlags to a buffer.</summary>
	/// <param name="s">buffer to append a debug description of core RevFlags onto.</param>
	protected internal virtual void AppendCoreFlags(StringBuilder s) {
		s.Append((flags & RevWalk.TopoDelay) != 0 ? 'o' : '-');
		s.Append((flags & RevWalk.TopoQueued) != 0 ? 'q' : '-');
		s.Append((flags & RevWalk.TempMark) != 0 ? 't' : '-');
		s.Append((flags & RevWalk.Rewrite) != 0 ? 'r' : '-');
		s.Append((flags & RevWalk.Uninteresting) != 0 ? 'u' : '-');
		s.Append((flags & RevWalk.Seen) != 0 ? 's' : '-');
		s.Append((flags & RevWalk.Parsed) != 0 ? 'p' : '-');
	}
}
