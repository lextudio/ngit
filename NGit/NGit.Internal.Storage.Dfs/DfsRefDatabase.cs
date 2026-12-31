/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using IRef = NGit.IRef;
using ObjectIdRef = NGit.ObjectIdRef;
using RefDatabase = NGit.RefDatabase;
using RefMap = NGit.Util.RefMap;
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

/// <summary>Abstract DfsRefDatabase class.</summary>
public abstract class DfsRefDatabase : RefDatabase {
	private readonly DfsRepository repository;

	private readonly AtomicReference<DfsRefDatabase.RefCache> cache;

	/// <summary>Initialize the reference database for a repository.</summary>
	/// <param name="repository">the repository this database instance manages references for.</param>
	protected internal DfsRefDatabase(DfsRepository repository) {
		this.repository = repository;
		this.cache = new AtomicReference<DfsRefDatabase.RefCache>();
	}

	/// <summary>Get the repository the database holds the references of.</summary>
	/// <value>the repository the database holds the references of.</value>
	protected internal virtual DfsRepository Repository => repository;

	internal virtual bool Exists() {
		return 0 < Read().Size();
	}

	public override IRef ExactRef(string name) {
		DfsRefDatabase.RefCache curr = Read();
		IRef @ref = curr.ids.Get(name);
		return @ref != null ? Resolve(@ref, 0, curr.ids) : null;
	}

	public override List<IRef> GetAdditionalRefs() {
		return Collections.EmptyList<IRef>();
	}

	public override Map<string, IRef> GetRefs(string prefix) {
		DfsRefDatabase.RefCache curr = Read();
		global::NGit.Util.RefList<IRef> packed = global::NGit.Util.RefList.EmptyList<IRef>();
		global::NGit.Util.RefList<IRef> loose = curr.ids;
		global::NGit.Util.RefList.Builder<IRef> sym = new global::NGit.Util.RefList.Builder<IRef>(curr.sym.Size());
		for (int idx = 0; idx < curr.sym.Size(); idx++) {
			IRef @ref = curr.sym.Get(idx);
			string name = @ref.Name;
			@ref = Resolve(@ref, 0, loose);
			if (@ref != null && @ref.ObjectId != null) {
				sym.Add(@ref);
			}
			else {
				// A broken symbolic reference, we have to drop it from the
				// collections the client is about to receive. Should be a
				// rare occurrence so pay a copy penalty.
				int toRemove = loose.Find(name);
				if (0 <= toRemove) {
					loose = loose.Remove(toRemove);
				}
			}
		}
		return new RefMap(prefix, packed, loose, sym.ToRefList());
	}

	private IRef Resolve(IRef @ref, int depth, global::NGit.Util.RefList<IRef> loose) {
		if (!@ref.IsSymbolic) {
			return @ref;
		}
		IRef dst = @ref.Target;
		if (RefDatabase.MaxSymbolicRefDepth <= depth) {
			return null;
		}
		// claim it doesn't exist
		dst = loose.Get(dst.Name);
		if (dst == null) {
			return @ref;
		}
		dst = Resolve(dst, depth + 1, loose);
		if (dst == null) {
			return null;
		}
		return new SymbolicRef(@ref.Name, dst);
	}

	public override IRef Peel(IRef @ref) {
		IRef oldLeaf = @ref.Leaf;
		if (oldLeaf.IsPeeled || oldLeaf.ObjectId == null) {
			return @ref;
		}
		IRef newLeaf = DoPeel(oldLeaf);
		DfsRefDatabase.RefCache cur = Read();
		int idx = cur.ids.Find(oldLeaf.Name);
		if (0 <= idx && cur.ids.Get(idx) == oldLeaf) {
			global::NGit.Util.RefList<IRef> newList = cur.ids.Set(idx, newLeaf);
			cache.CompareAndSet(cur, new DfsRefDatabase.RefCache(newList, cur));
			CachePeeledState(oldLeaf, newLeaf);
		}
		return Recreate(@ref, newLeaf, HasVersioning());
	}

	internal virtual IRef DoPeel(IRef leaf) {
		using (RevWalk rw = new RevWalk(repository))
		{
			RevObject obj = rw.ParseAny(leaf.ObjectId);
			if (obj is RevTag) {
				return new ObjectIdRef.PeeledTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId, rw.Peel(obj).Copy(), HasVersioning() ? leaf.UpdateIndex : IRef.UndefinedUpdateIndex);
			}
			return new ObjectIdRef.PeeledNonTag(leaf.GetStorage(), leaf.Name, leaf.ObjectId, HasVersioning() ? leaf.UpdateIndex : IRef.UndefinedUpdateIndex);
		}
	}

	internal static IRef Recreate(IRef old, IRef leaf, bool hasVersioning) {
		if (old.IsSymbolic) {
			IRef dst = Recreate(old.Target, leaf, hasVersioning);
			return new SymbolicRef(old.Name, dst, hasVersioning ? old.UpdateIndex : IRef.UndefinedUpdateIndex);
		}
		return leaf;
	}

	public override RefUpdate NewUpdate(string refName, bool detach) {
		bool detachingSymbolicRef = false;
		IRef @ref = ExactRef(refName);
		if (@ref == null) {
			@ref = new ObjectIdRef.Unpeeled(IRef.Storage.New, refName, null);
		}
		else {
			detachingSymbolicRef = detach && @ref.IsSymbolic;
		}
		DfsRefUpdate update = new DfsRefUpdate(this, @ref);
		if (detachingSymbolicRef) {
			update.SetDetachingSymbolicRef();
		}
		return update;
	}

	public override RefRename NewRename(string fromName, string toName) {
		RefUpdate src = NewUpdate(fromName, true);
		RefUpdate dst = NewUpdate(toName, true);
		return new DfsRefRename(src, dst);
	}

	public override bool IsNameConflicting(string refName) {
		global::NGit.Util.RefList<IRef> all = Read().ids;
		// Cannot be nested within an existing reference.
		int lastSlash = refName.LastIndexOfOrdinal('/');
		while (0 < lastSlash) {
			string needle = refName.SubstringTo(0, lastSlash);
			if (all.Contains(needle)) {
				return true;
			}
			lastSlash = refName.LastIndexOfOrdinal('/', lastSlash - 1);
		}
		// Cannot be the container of an existing reference.
		string prefix = refName + '/';
		int idx = -(all.Find(prefix) + 1);
		if (idx < all.Size() && all.Get(idx).Name.StartsWithOrdinal(prefix)) {
			return true;
		}
		return false;
	}

	public override void Create() {
		// Nothing to do.
	}

	public override void Refresh() {
		ClearCache();
	}

	public override void Close() {
		ClearCache();
	}

	internal virtual void ClearCache() {
		cache.Set(null);
	}

	internal virtual void Stored(IRef @ref) {
		DfsRefDatabase.RefCache oldCache;
		DfsRefDatabase.RefCache newCache;
		do {
			oldCache = cache.Get();
			if (oldCache == null) {
				return;
			}
			newCache = oldCache.Put(@ref);
		} while (!cache.CompareAndSet(oldCache, newCache));
	}

	internal virtual void Removed(string refName) {
		DfsRefDatabase.RefCache oldCache;
		DfsRefDatabase.RefCache newCache;
		do {
			oldCache = cache.Get();
			if (oldCache == null) {
				return;
			}
			newCache = oldCache.Remove(refName);
		} while (!cache.CompareAndSet(oldCache, newCache));
	}

	private DfsRefDatabase.RefCache Read() {
		DfsRefDatabase.RefCache c = cache.Get();
		if (c == null) {
			c = ScanAllRefs();
			cache.Set(c);
		}
		return c;
	}

	/// <summary>Read all known references in the repository.</summary>
	/// <returns>all current references of the repository.</returns>
	/// <exception cref="System.IO.IOException">references cannot be accessed.</exception>
	protected internal abstract DfsRefDatabase.RefCache ScanAllRefs();

	/// <summary>Compare a reference, and put if it matches.</summary>
	/// <param name="oldRef">
	/// old value to compare to. If the reference is expected to not
	///            exist the old value has a storage of
	///            <see cref="IRef.Storage.New"/> and an ObjectId
	///            value of <c>null</c>.
	/// </param>
	/// <param name="newRef">new reference to store.</param>
	/// <returns>true if the put was successful; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">the reference cannot be put due to a system error.</exception>
	/// <remarks>
	/// <para>
	/// Two reference match if and only if they satisfy the following:
	///
	/// </para><list type="bullet">
	/// <item><description>If one reference is a symbolic ref, the other one should be a symbolic
	/// ref.
	/// </description></item><item><description>If both are symbolic refs, the target names should be same.
	/// </description></item><item><description>If both are object ID refs, the object IDs should be same.
	/// </description></item></list>
	/// </remarks>
	protected internal abstract bool CompareAndPut(IRef oldRef, IRef newRef);

	/// <summary>Compare a reference, and delete if it matches.</summary>
	/// <param name="oldRef">the old reference information that was previously read.</param>
	/// <returns>true if the remove was successful; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">the reference could not be removed due to a system error.</exception>
	protected internal abstract bool CompareAndRemove(IRef oldRef);

	/// <summary>Update the cached peeled state of a reference</summary>
	/// <param name="oldLeaf">the old reference.</param>
	/// <param name="newLeaf">the new reference, with peel information.</param>
	/// <remarks>
	/// The ref database invokes this method after it peels a reference that had
	/// not been peeled before. This allows the storage to cache the peel state
	/// of the reference, and if it is actually peelable, the target that it
	/// peels to, so that on-the-fly peeling doesn't have to happen on the next
	/// reference read.
	/// </remarks>
	protected internal virtual void CachePeeledState(IRef oldLeaf, IRef newLeaf) {
		try {
			CompareAndPut(oldLeaf, newLeaf);
		}
		catch (System.IO.IOException e) {
			// Ignore an exception during caching.
		}
	}

	/// <summary>Collection of references managed by this database.</summary>
	public class RefCache {
		internal readonly global::NGit.Util.RefList<IRef> ids;

		internal readonly global::NGit.Util.RefList<IRef> sym;

		/// <summary>Initialize a new reference cache.</summary>
		/// <param name="ids">references that carry an ObjectId, and all of <c>sym</c>.</param>
		/// <param name="sym">references that are symbolic references to others.</param>
		/// <remarks>
		/// The two reference lists supplied must be sorted in correct order
		/// (string compare order) by name.
		/// </remarks>
		public RefCache(global::NGit.Util.RefList<IRef> ids, global::NGit.Util.RefList<IRef> sym) {
			this.ids = ids;
			this.sym = sym;
		}

		internal RefCache(global::NGit.Util.RefList<IRef> ids, DfsRefDatabase.RefCache old) : this(ids, old.sym) {
		}

		/// <summary>Get number of references</summary>
		/// <returns>number of references in this cache.</returns>
		public virtual int Size() {
			return ids.Size();
		}

		/// <summary>Find a reference by name.</summary>
		/// <param name="name">full name of the reference.</param>
		/// <returns>the reference, if it exists, otherwise null.</returns>
		public virtual IRef Get(string name) {
			return ids.Get(name);
		}

		/// <summary>Obtain a modified copy of the cache with a ref stored.</summary>
		/// <param name="ref">reference to add or replace.</param>
		/// <returns>a copy of this cache, with the reference added or replaced.</returns>
		/// <remarks>This cache instance is not modified by this method.</remarks>
		public virtual DfsRefDatabase.RefCache Put(IRef @ref) {
			global::NGit.Util.RefList<IRef> newIds = this.ids.Put(@ref);
			global::NGit.Util.RefList<IRef> newSym = this.sym;
			if (@ref.IsSymbolic) {
				newSym = newSym.Put(@ref);
			}
			else {
				int p = newSym.Find(@ref.Name);
				if (0 <= p) {
					newSym = newSym.Remove(p);
				}
			}
			return new DfsRefDatabase.RefCache(newIds, newSym);
		}

		/// <summary>Obtain a modified copy of the cache with the ref removed.</summary>
		/// <param name="refName">reference to remove, if it exists.</param>
		/// <returns>a copy of this cache, with the reference removed.</returns>
		/// <remarks>This cache instance is not modified by this method.</remarks>
		public virtual DfsRefDatabase.RefCache Remove(string refName) {
			global::NGit.Util.RefList<IRef> newIds = this.ids;
			int p = newIds.Find(refName);
			if (0 <= p) {
				newIds = newIds.Remove(p);
			}
			global::NGit.Util.RefList<IRef> newSym = this.sym;
			p = newSym.Find(refName);
			if (0 <= p) {
				newSym = newSym.Remove(p);
			}
			return new DfsRefDatabase.RefCache(newIds, newSym);
		}
	}
}
