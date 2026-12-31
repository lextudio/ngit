/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>
/// A reference that indirectly points at another
/// <see cref="Ref"/>.
/// </summary>
/// <remarks>
/// A symbolic reference always derives its current value from the target
/// reference.
/// </remarks>
public class SymbolicRef : Ref {
	private readonly string name;

	private readonly Ref target;

	private readonly long updateIndex;

	/// <summary>Create a new ref pairing.</summary>
	/// <param name="refName">name of this ref.</param>
	/// <param name="target">the ref we reference and derive our value from.</param>
	public SymbolicRef(string refName, Ref target) {
		this.name = refName;
		this.target = target;
		this.updateIndex = Ref.UNDEFINED_UPDATE_INDEX;
	}

	/// <summary>Create a new ref pairing.</summary>
	/// <param name="refName">name of this ref.</param>
	/// <param name="target">the ref we reference and derive our value from.</param>
	/// <param name="updateIndex">index that increases with each update of the reference</param>
	public SymbolicRef(string refName, Ref target, long updateIndex) {
		this.name = refName;
		this.target = target;
		this.updateIndex = updateIndex;
	}

	public virtual string Name => name;

	public virtual bool IsSymbolic => true;

	public virtual Ref Leaf {
		get {
			Ref dst = Target;
			while (dst.IsSymbolic) {
				dst = dst.Target;
			}
			return dst;
		}
	}

	public virtual Ref Target => target;

	public virtual global::NGit.ObjectId ObjectId => Leaf.ObjectId;

	public virtual Ref.Storage GetStorage() {
		return Ref.Storage.LOOSE;
	}

	public virtual global::NGit.ObjectId PeeledObjectId => Leaf.PeeledObjectId;

	public virtual bool IsPeeled => Leaf.IsPeeled;

	public virtual long UpdateIndex {
		get {
			if (updateIndex == Ref.UNDEFINED_UPDATE_INDEX) {
				throw new System.NotSupportedException();
			}
			return updateIndex;
		}
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("SymbolicRef[");
		Ref cur = this;
		while (cur.IsSymbolic) {
			r.Append(cur.Name);
			r.Append(" -> ");
			cur = cur.Target;
		}
		r.Append(cur.Name);
		r.Append('=');
		r.Append(global::NGit.ObjectId.ToString(cur.ObjectId));
		r.Append("(");
		r.Append(updateIndex);
		// Print value, even if -1
		r.Append(")]");
		return r.ToString();
	}
}
