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

/// <summary>
/// Multiple application level mark bits for
/// <see cref="RevObject"/>s.
/// </summary>
/// <seealso cref="RevFlag"/>
public class RevFlagSet : AbstractSet<RevFlag> {
	internal int mask;

	private readonly List<RevFlag> active;

	/// <summary>Create an empty set of flags.</summary>
	public RevFlagSet() {
		active = new ArrayList<RevFlag>();
	}

	/// <summary>Create a set of flags, copied from an existing set.</summary>
	/// <param name="s">the set to copy flags from.</param>
	public RevFlagSet(RevFlagSet s) {
		mask = s.mask;
		active = new ArrayList<RevFlag>(s.active);
	}

	/// <summary>Create a set of flags, copied from an existing collection.</summary>
	/// <param name="s">the collection to copy flags from.</param>
	public RevFlagSet(Collection<RevFlag> s) : this() {
		AddAll(s);
	}

	/// <inheritdoc/>
	public override bool Contains(object o) {
		if (o is RevFlag) {
			return (mask & ((RevFlag)o).mask) != 0;
		}
		return false;
	}

	/// <inheritdoc/>
	public override bool ContainsAll<T0_>(Collection<T0_> c) {
		if (c is RevFlagSet) {
			int cMask = ((RevFlagSet)(object)c).mask;
			return (mask & cMask) == cMask;
		}
		return base.ContainsAll(c);
	}

	/// <inheritdoc/>
	public override bool Add(RevFlag flag) {
		if ((mask & flag.mask) != 0) {
			return false;
		}
		mask |= flag.mask;
		int p = 0;
		while (p < active.Size() && active.Get(p).mask < flag.mask) {
			p++;
		}
		active.Add(p, flag);
		return true;
	}

	/// <inheritdoc/>
	public override bool Remove(object o) {
		RevFlag flag = (RevFlag)o;
		if ((mask & flag.mask) == 0) {
			return false;
		}
		mask &= ~flag.mask;
		for (int i = 0; i < active.Size(); i++) {
			if (active.Get(i).mask == flag.mask) {
				active.Remove(i);
			}
		}
		return true;
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<RevFlag> {
		internal Iterator_1(RevFlagSet outer_, global::Sharpen.Iterator<RevFlag> val_i) {
			this.outer_ = outer_;
			this.val_i = val_i;
		}

		internal RevFlag current;

		public bool HasNext() {
			return val_i.HasNext();
		}

		public RevFlag Next() {
			return current = val_i.Next();
		}

		public void Remove() {
			outer_.mask &= ~current.mask;
			val_i.Remove();
		}

		internal readonly global::Sharpen.Iterator<RevFlag> val_i;

		internal readonly RevFlagSet outer_;
	}

	/// <inheritdoc/>
	public override global::Sharpen.Iterator<RevFlag> Iterator() {
		global::Sharpen.Iterator<RevFlag> i = active.Iterator();
		return new Iterator_1(this, i);
	}

	/// <inheritdoc/>
	public override int Size() {
		return active.Size();
	}
}
