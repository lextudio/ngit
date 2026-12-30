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
using ObjectIdRef = NGit.ObjectIdRef;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using RefMap = NGit.Util.RefMap;
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;
using SymbolicRef = NGit.SymbolicRef;

/*
 * Abstract DfsRefDatabase class.
 */
public abstract class DfsRefDatabase : RefDatabase {
	private readonly DfsRepository repository;

	private readonly AtomicReference<DfsRefDatabase.RefCache> cache;

	/*
	 * Initialize the reference database for a repository.
	 *
	 * @param repository
	 *            the repository this database instance manages references for.
	 */
	protected internal DfsRefDatabase(DfsRepository repository) {
		this.repository = repository;
		this.cache = new AtomicReference<DfsRefDatabase.RefCache>();
	}

	/*
	 * Get the repository the database holds the references of.
	 *
	 * @return the repository the database holds the references of.
	 */
	protected internal virtual DfsRepository GetRepository() {
		return repository;
	}

	internal virtual bool Exists() {
		return 0 < Read().Size();
	}

	public override Ref ExactRef(string name) {
		DfsRefDatabase.RefCache curr = Read();
		Ref @ref = curr.ids.Get(name);
		return @ref != null ? Resolve(@ref, 0, curr.ids) : null;
	}

	public override List<Ref> GetAdditionalRefs() {
		return Collections.EmptyList<Ref>();
	}

	public override Map<string, Ref> GetRefs(string prefix) {
		DfsRefDatabase.RefCache curr = Read();
		global::NGit.Util.RefList<Ref> packed = global::NGit.Util.RefList.EmptyList<Ref>();
		global::NGit.Util.RefList<Ref> loose = curr.ids;
		global::NGit.Util.RefList.Builder<Ref> sym = new global::NGit.Util.RefList.Builder<Ref>(curr.sym.Size());
		for (int idx = 0; idx < curr.sym.Size(); idx++) {
			Ref @ref = curr.sym.Get(idx);
			string name = @ref.GetName();
			@ref = Resolve(@ref, 0, loose);
			if (@ref != null && @ref.GetObjectId() != null) {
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

	private Ref Resolve(Ref @ref, int depth, global::NGit.Util.RefList<Ref> loose) {
		if (!@ref.IsSymbolic()) {
			return @ref;
		}
		Ref dst = @ref.GetTarget();
		if (RefDatabase.MAX_SYMBOLIC_REF_DEPTH <= depth) {
			return null;
		}
		// claim it doesn't exist
		dst = loose.Get(dst.GetName());
		if (dst == null) {
			return @ref;
		}
		dst = Resolve(dst, depth + 1, loose);
		if (dst == null) {
			return null;
		}
		return new SymbolicRef(@ref.GetName(), dst);
	}

	public override Ref Peel(Ref @ref) {
		Ref oldLeaf = @ref.GetLeaf();
		if (oldLeaf.IsPeeled() || oldLeaf.GetObjectId() == null) {
			return @ref;
		}
		Ref newLeaf = DoPeel(oldLeaf);
		DfsRefDatabase.RefCache cur = Read();
		int idx = cur.ids.Find(oldLeaf.GetName());
		if (0 <= idx && cur.ids.Get(idx) == oldLeaf) {
			global::NGit.Util.RefList<Ref> newList = cur.ids.Set(idx, newLeaf);
			cache.CompareAndSet(cur, new DfsRefDatabase.RefCache(newList, cur));
			CachePeeledState(oldLeaf, newLeaf);
		}
		return Recreate(@ref, newLeaf, HasVersioning());
	}

	internal virtual Ref DoPeel(Ref leaf) {
		using (RevWalk rw = new RevWalk(repository))
		{
			RevObject obj = rw.ParseAny(leaf.GetObjectId());
			if (obj is RevTag) {
				return new ObjectIdRef.PeeledTag(leaf.GetStorage(), leaf.GetName(), leaf.GetObjectId(), rw.Peel(obj).Copy(), HasVersioning() ? leaf.GetUpdateIndex() : Ref.UNDEFINED_UPDATE_INDEX);
			}
			return new ObjectIdRef.PeeledNonTag(leaf.GetStorage(), leaf.GetName(), leaf.GetObjectId(), HasVersioning() ? leaf.GetUpdateIndex() : Ref.UNDEFINED_UPDATE_INDEX);
		}
	}

	internal static Ref Recreate(Ref old, Ref leaf, bool hasVersioning) {
		if (old.IsSymbolic()) {
			Ref dst = Recreate(old.GetTarget(), leaf, hasVersioning);
			return new SymbolicRef(old.GetName(), dst, hasVersioning ? old.GetUpdateIndex() : Ref.UNDEFINED_UPDATE_INDEX);
		}
		return leaf;
	}

	public override RefUpdate NewUpdate(string refName, bool detach) {
		bool detachingSymbolicRef = false;
		Ref @ref = ExactRef(refName);
		if (@ref == null) {
			@ref = new ObjectIdRef.Unpeeled(Ref.Storage.NEW, refName, null);
		}
		else {
			detachingSymbolicRef = detach && @ref.IsSymbolic();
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
		global::NGit.Util.RefList<Ref> all = Read().ids;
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
		if (idx < all.Size() && all.Get(idx).GetName().StartsWithOrdinal(prefix)) {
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

	internal virtual void Stored(Ref @ref) {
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

	/*
	 * Read all known references in the repository.
	 *
	 * @return all current references of the repository.
	 * @throws java.io.IOException
	 *             references cannot be accessed.
	 */
	protected internal abstract DfsRefDatabase.RefCache ScanAllRefs();

	/*
	 * Compare a reference, and put if it matches.
	 * <p>
	 * Two reference match if and only if they satisfy the following:
	 *
	 * <ul>
	 * <li>If one reference is a symbolic ref, the other one should be a symbolic
	 * ref.
	 * <li>If both are symbolic refs, the target names should be same.
	 * <li>If both are object ID refs, the object IDs should be same.
	 * </ul>
	 *
	 * @param oldRef
	 *            old value to compare to. If the reference is expected to not
	 *            exist the old value has a storage of
	 *            {@link org.eclipse.jgit.lib.Ref.Storage#NEW} and an ObjectId
	 *            value of {@code null}.
	 * @param newRef
	 *            new reference to store.
	 * @return true if the put was successful; false otherwise.
	 * @throws java.io.IOException
	 *             the reference cannot be put due to a system error.
	 */
	protected internal abstract bool CompareAndPut(Ref oldRef, Ref newRef);

	/*
	 * Compare a reference, and delete if it matches.
	 *
	 * @param oldRef
	 *            the old reference information that was previously read.
	 * @return true if the remove was successful; false otherwise.
	 * @throws java.io.IOException
	 *             the reference could not be removed due to a system error.
	 */
	protected internal abstract bool CompareAndRemove(Ref oldRef);

	/*
	 * Update the cached peeled state of a reference
	 * <p>
	 * The ref database invokes this method after it peels a reference that had
	 * not been peeled before. This allows the storage to cache the peel state
	 * of the reference, and if it is actually peelable, the target that it
	 * peels to, so that on-the-fly peeling doesn't have to happen on the next
	 * reference read.
	 *
	 * @param oldLeaf
	 *            the old reference.
	 * @param newLeaf
	 *            the new reference, with peel information.
	 */
	protected internal virtual void CachePeeledState(Ref oldLeaf, Ref newLeaf) {
		try {
			CompareAndPut(oldLeaf, newLeaf);
		}
		catch (System.IO.IOException e) {
			// Ignore an exception during caching.
		}
	}

	/* Collection of references managed by this database. */
	public class RefCache {
		internal readonly global::NGit.Util.RefList<Ref> ids;

		internal readonly global::NGit.Util.RefList<Ref> sym;

		/*
		 * Initialize a new reference cache.
		 * <p>
		 * The two reference lists supplied must be sorted in correct order
		 * (string compare order) by name.
		 *
		 * @param ids
		 *            references that carry an ObjectId, and all of {@code sym}.
		 * @param sym
		 *            references that are symbolic references to others.
		 */
		public RefCache(global::NGit.Util.RefList<Ref> ids, global::NGit.Util.RefList<Ref> sym) {
			this.ids = ids;
			this.sym = sym;
		}

		internal RefCache(global::NGit.Util.RefList<Ref> ids, DfsRefDatabase.RefCache old) : this(ids, old.sym) {
		}

		/*
		 * Get number of references
		 *
		 * @return number of references in this cache.
		 */
		public virtual int Size() {
			return ids.Size();
		}

		/*
		 * Find a reference by name.
		 *
		 * @param name
		 *            full name of the reference.
		 * @return the reference, if it exists, otherwise null.
		 */
		public virtual Ref Get(string name) {
			return ids.Get(name);
		}

		/*
		 * Obtain a modified copy of the cache with a ref stored.
		 * <p>
		 * This cache instance is not modified by this method.
		 *
		 * @param ref
		 *            reference to add or replace.
		 * @return a copy of this cache, with the reference added or replaced.
		 */
		public virtual DfsRefDatabase.RefCache Put(Ref @ref) {
			global::NGit.Util.RefList<Ref> newIds = this.ids.Put(@ref);
			global::NGit.Util.RefList<Ref> newSym = this.sym;
			if (@ref.IsSymbolic()) {
				newSym = newSym.Put(@ref);
			}
			else {
				int p = newSym.Find(@ref.GetName());
				if (0 <= p) {
					newSym = newSym.Remove(p);
				}
			}
			return new DfsRefDatabase.RefCache(newIds, newSym);
		}

		/*
		 * Obtain a modified copy of the cache with the ref removed.
		 * <p>
		 * This cache instance is not modified by this method.
		 *
		 * @param refName
		 *            reference to remove, if it exists.
		 * @return a copy of this cache, with the reference removed.
		 */
		public virtual DfsRefDatabase.RefCache Remove(string refName) {
			global::NGit.Util.RefList<Ref> newIds = this.ids;
			int p = newIds.Find(refName);
			if (0 <= p) {
				newIds = newIds.Remove(p);
			}
			global::NGit.Util.RefList<Ref> newSym = this.sym;
			p = newSym.Find(refName);
			if (0 <= p) {
				newSym = newSym.Remove(p);
			}
			return new DfsRefDatabase.RefCache(newIds, newSym);
		}
	}
}
