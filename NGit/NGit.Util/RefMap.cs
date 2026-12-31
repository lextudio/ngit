/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefComparator = NGit.RefComparator;

/// <summary>Specialized Map to present a <c>RefDatabase</c> namespace.</summary>
/// <remarks>
/// <para>
/// Although not declared as a <c>java.util.SortedMap</c>, iterators from this
/// map's projections always return references in
/// <see cref="RefComparator"/> ordering. The map's internal
/// representation is a sorted array of <see cref="Ref"/> objects,
/// which means lookup and replacement is O(log N), while insertion and removal
/// can be as expensive as O(N + log N) while the list expands or contracts.
/// Since this is not a general map implementation, all entries must be keyed by
/// the reference name.
/// </para><para>
/// This class is really intended as a helper for <c>RefDatabase</c>, which
/// needs to perform a merge-join of three sorted
/// <see cref="RefList{T}"/>s in order to present the unified
/// namespace of the packed-refs file, the loose refs/ directory tree, and the
/// resolved form of any symbolic references.</para>
/// </remarks>
public class RefMap : AbstractMap<string, Ref> {
	/// <summary>Prefix denoting the reference subspace this map contains.</summary>
	/// <remarks>
	/// All reference names in this map must start with this prefix. If the
	/// prefix is not the empty string, it must end with a '/'.
	/// </remarks>
	internal readonly string prefix;

	/// <summary>Immutable collection of the packed references at construction time.</summary>
	internal RefList<Ref> packed;

	/// <summary>Immutable collection of the loose references at construction time.</summary>
	/// <remarks>
	/// If an entry appears here and in <c>packed</c>, this entry must take
	/// precedence, as its more current. Symbolic references in this collection
	/// are typically unresolved, so they only tell us who their target is, but
	/// not the current value of the target.
	/// </remarks>
	internal RefList<Ref> loose;

	/// <summary>Immutable collection of resolved symbolic references.</summary>
	/// <remarks>
	/// This collection contains only the symbolic references we were able to
	/// resolve at map construction time. Other loose references must be read
	/// from <c>loose</c>. Every entry in this list must be matched by an entry
	/// in <c>loose</c>, otherwise it might be omitted by the map.
	/// </remarks>
	internal RefList<Ref> resolved;

	internal int size;

	internal bool sizeIsValid;

	private Set<Map.Entry<string, Ref>> entrySet;

	/// <summary>Construct an empty map with a small initial capacity.</summary>
	public RefMap() {
		prefix = "";
		//$NON-NLS-1$
		packed = RefList.EmptyList<Ref>();
		loose = RefList.EmptyList<Ref>();
		resolved = RefList.EmptyList<Ref>();
	}

	/// <summary>Construct a map to merge 3 collections together.</summary>
	/// <param name="prefix">
	/// prefix used to slice the lists down. Only references whose
	///            names start with this prefix will appear to reside in the map.
	///            Must not be null, use <c>""</c> (the empty string) to select
	///            all list items.
	/// </param>
	/// <param name="packed">
	/// items from the packed reference list, this is the last list
	///            searched.
	/// </param>
	/// <param name="loose">
	/// items from the loose reference list, this list overrides
	///            <c>packed</c> if a name appears in both.
	/// </param>
	/// <param name="resolved">
	/// resolved symbolic references. This list overrides the prior
	///            list <c>loose</c>, if an item appears in both. Items in this
	///            list must also appear in <c>loose</c>.
	/// </param>
	public RefMap(string prefix, RefList<Ref> packed, RefList<Ref> loose, RefList<Ref> resolved) {
		this.prefix = prefix;
		this.packed = RefList.Of(packed);
		this.loose = RefList.Of(loose);
		this.resolved = RefList.Of(resolved);
	}

	public override bool ContainsKey(object name) {
		return Get(name) != null;
	}

	public override Ref Get(object key) {
		string name = ToRefName((string)key);
		Ref @ref = resolved.Get(name);
		if (@ref == null) {
			@ref = loose.Get(name);
		}
		if (@ref == null) {
			@ref = packed.Get(name);
		}
		return @ref;
	}

	public override Ref Put(string keyName, Ref value) {
		string name = ToRefName(keyName);
		if (!name.Equals(value.Name)) {
			throw new System.ArgumentException();
		}
		if (!resolved.IsEmpty) {
			// Collapse the resolved list into the loose list so we
			// can discard it and stop joining the two together.
			foreach (Ref @ref in resolved) {
				loose = loose.Put(@ref);
			}
			resolved = RefList.EmptyList<Ref>();
		}
		int idx = loose.Find(name);
		if (0 <= idx) {
			Ref prior = loose.Get(name);
			loose = loose.Set(idx, value);
			return prior;
		}
		Ref prior_1 = Get(keyName);
		loose = loose.Add(idx, value);
		sizeIsValid = false;
		return prior_1;
	}

	public override Ref Remove(object key) {
		string name = ToRefName((string)key);
		Ref res = null;
		int idx;
		if (0 <= (idx = packed.Find(name))) {
			res = packed.Get(name);
			packed = packed.Remove(idx);
			sizeIsValid = false;
		}
		if (0 <= (idx = loose.Find(name))) {
			res = loose.Get(name);
			loose = loose.Remove(idx);
			sizeIsValid = false;
		}
		if (0 <= (idx = resolved.Find(name))) {
			res = resolved.Get(name);
			resolved = resolved.Remove(idx);
			sizeIsValid = false;
		}
		return res;
	}

	public override bool IsEmpty() {
		return EntrySet().IsEmpty();
	}

	internal sealed class AbstractSet_1 : AbstractSet<Map.Entry<string, Ref>> {
		internal AbstractSet_1(RefMap outer_) {
			this.outer_ = outer_;
		}

		public override global::Sharpen.Iterator<Map.Entry<string, Ref>> Iterator() {
			return new RefMap.SetIterator(this.outer_);
		}

		public override int Size() {
			if (!outer_.sizeIsValid) {
				outer_.size = 0;
				global::Sharpen.Iterator<object> i = outer_.EntrySet().Iterator();
				for (; i.HasNext(); i.Next()) {
					outer_.size++;
				}
				outer_.sizeIsValid = true;
			}
			return outer_.size;
		}

		public override bool IsEmpty() {
			if (outer_.sizeIsValid) {
				return 0 == outer_.size;
			}
			return !Iterator().HasNext();
		}

		public override void Clear() {
			outer_.packed = RefList.EmptyList<Ref>();
			outer_.loose = RefList.EmptyList<Ref>();
			outer_.resolved = RefList.EmptyList<Ref>();
			outer_.size = 0;
			outer_.sizeIsValid = true;
		}

		internal readonly RefMap outer_;
	}

	public override Set<Map.Entry<string, Ref>> EntrySet() {
		if (entrySet == null) {
			entrySet = new AbstractSet_1(this);
		}
		return entrySet;
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		bool first = true;
		r.Append('[');
		foreach (Ref @ref in Values()) {
			if (first) {
				first = false;
			}
			else {
				r.Append(", ");
			}
			//$NON-NLS-1$
			r.Append(@ref);
		}
		r.Append(']');
		return r.ToString();
	}

	/// <summary>Create a <c>Collector</c> for <see cref="Ref"/>.</summary>
	/// <param name="mergeFunction">merge function</param>
	/// <returns><c>Collector</c> for <see cref="Ref"/></returns>
	public static Collector<Ref, object, RefMap> ToRefMap(BinaryOperator<Ref> mergeFunction) {
		return Collectors.CollectingAndThen<Ref, object, RefList<Ref>, RefMap>(RefList.ToRefList<Ref>(mergeFunction), new FunctionLambda<RefList<Ref>, RefMap>((refs) => new RefMap("", refs, RefList.EmptyList<Ref>(), RefList.EmptyList<Ref>())));
	}

	private string ToRefName(string name) {
		if (0 < prefix.Length) {
			name = prefix + name;
		}
		return name;
	}

	internal virtual string ToMapKey(Ref @ref) {
		string name = @ref.Name;
		if (0 < prefix.Length) {
			name = name.Substring(prefix.Length);
		}
		return name;
	}

	internal class SetIterator : Iterator<Map.Entry<string, Ref>> {
		internal int packedIdx;

		internal int looseIdx;

		internal int resolvedIdx;

		internal Map.Entry<string, Ref> next;

		internal SetIterator(RefMap outer_) {
			this.outer_ = outer_;
			if (0 < outer_.prefix.Length) {
				packedIdx = -(outer_.packed.Find(outer_.prefix) + 1);
				looseIdx = -(outer_.loose.Find(outer_.prefix) + 1);
				resolvedIdx = -(outer_.resolved.Find(outer_.prefix) + 1);
			}
		}

		public virtual bool HasNext() {
			if (next == null) {
				next = Peek();
			}
			return next != null;
		}

		public virtual Map.Entry<string, Ref> Next() {
			if (HasNext()) {
				Map.Entry<string, Ref> r = next;
				next = Peek();
				return r;
			}
			throw new NoSuchElementException();
		}

		public virtual Map.Entry<string, Ref> Peek() {
			if (packedIdx < outer_.packed.Size() && looseIdx < outer_.loose.Size()) {
				Ref p = outer_.packed.Get(packedIdx);
				Ref l = outer_.loose.Get(looseIdx);
				int cmp = RefComparator.CompareTo(p, l);
				if (cmp < 0) {
					packedIdx++;
					return ToEntry(p);
				}
				if (cmp == 0) {
					packedIdx++;
				}
				looseIdx++;
				return ToEntry(ResolveLoose(l));
			}
			if (looseIdx < outer_.loose.Size()) {
				return ToEntry(ResolveLoose(outer_.loose.Get(looseIdx++)));
			}
			if (packedIdx < outer_.packed.Size()) {
				return ToEntry(outer_.packed.Get(packedIdx++));
			}
			return null;
		}

		internal Ref ResolveLoose(Ref l) {
			if (resolvedIdx < outer_.resolved.Size()) {
				Ref r = outer_.resolved.Get(resolvedIdx);
				int cmp = RefComparator.CompareTo(l, r);
				if (cmp == 0) {
					resolvedIdx++;
					return r;
				}
				else if (cmp > 0) {
					// WTF, we have a symbolic entry but no match
					// in the loose collection. That's an error.
					throw new System.InvalidOperationException();
				}
			}
			return l;
		}

		internal RefMap.Ent ToEntry(Ref p) {
			if (p.Name.StartsWithOrdinal(outer_.prefix)) {
				return new RefMap.Ent(this.outer_, p);
			}
			packedIdx = outer_.packed.Size();
			looseIdx = outer_.loose.Size();
			resolvedIdx = outer_.resolved.Size();
			return null;
		}

		public virtual void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly RefMap outer_;
	}

	internal class Ent : Map.Entry<string, Ref> {
		internal Ref @ref;

		internal Ent(RefMap outer_, Ref @ref) {
			this.outer_ = outer_;
			this.@ref = @ref;
		}

		public virtual string GetKey() {
			return outer_.ToMapKey(@ref);
		}

		public virtual Ref GetValue() {
			return @ref;
		}

		public virtual Ref SetValue(Ref value) {
			Ref prior = outer_.Put(GetKey(), value);
			@ref = value;
			return prior;
		}

		public override int GetHashCode() {
			return GetKey().GetHashCode();
		}

		public override bool Equals(object obj) {
			if (obj is RefMap.Ent entry) {
				object key = entry.GetKey();
				object val = entry.GetValue();
				if (key is string && val is Ref) {
					Ref r = (Ref)val;
					if (r.Name.Equals(@ref.Name)) {
						ObjectId a = r.ObjectId;
						ObjectId b = @ref.ObjectId;
						if (a != null && b != null && AnyObjectId.IsEqual(a, b)) {
							return true;
						}
					}
				}
			}
			return false;
		}

		public override string ToString() {
			return @ref.ToString();
		}

		internal readonly RefMap outer_;
	}
}
