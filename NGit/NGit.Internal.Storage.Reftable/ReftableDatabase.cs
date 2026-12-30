/*
 * Copyright (C) 2017, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using ObjectId = NGit.ObjectId;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using ReflogReader = NGit.ReflogReader;

/*
 * Operations on {@link MergedReftable} that is common to various reftable-using
 * subclasses of {@link RefDatabase}. See
 * {@link org.eclipse.jgit.internal.storage.dfs.DfsReftableDatabase} for an
 * example.
 */
public abstract class ReftableDatabase {
	// Protects mergedTables.
	private readonly ReentrantLock @lock = new ReentrantLock(true);

	private Reftable mergedTables;

	/*
	 * ReftableDatabase lazily initializes its merged reftable on the first read after
	 * construction or clearCache() call. This function should always instantiate a new
	 * MergedReftable based on the list of reftables specified by the underlying storage.
	 *
	 * @return the ReftableStack for this instance
	 * @throws IOException
	 *             on I/O problems.
	 */
	public abstract MergedReftable OpenMergedReftable();

	/*
	 * Get next update index
	 *
	 * @return the next available logical timestamp for an additional reftable
	 *         in the stack.
	 * @throws java.io.IOException
	 *             on I/O problems.
	 */
	public virtual long NextUpdateIndex() {
		@lock.Lock();
		try {
			return Reader().MaxUpdateIndex() + 1;
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Get ReflogReader
	 *
	 * @return a ReflogReader for the given ref
	 * @param refname
	 *            the name of the ref.
	 * @throws IOException
	 *             on I/O problems
	 */
	public virtual ReflogReader GetReflogReader(string refname) {
		@lock.Lock();
		try {
			return new ReftableReflogReader(@lock, Reader(), refname);
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Create a ReceiveCommand for the change from oldRef to newRef
	 *
	 * @return a ReceiveCommand for the change from oldRef to newRef
	 * @param oldRef
	 *            a ref
	 * @param newRef
	 *            a ref
	 */
	public static ReceiveCommand ToCommand(Ref oldRef, Ref newRef) {
		ObjectId oldId = ToId(oldRef);
		ObjectId newId = ToId(newRef);
		string name = oldRef != null ? oldRef.GetName() : newRef.GetName();
		if (oldRef != null && oldRef.IsSymbolic()) {
			if (newRef != null) {
				if (newRef.IsSymbolic()) {
					return ReceiveCommand.Link(oldRef.GetTarget().GetName(), newRef.GetTarget().GetName(), name);
				}
				// This should pass in oldId for compat with
				// RefDirectoryUpdate
				return ReceiveCommand.Unlink(oldRef.GetTarget().GetName(), newId, name);
			}
			return ReceiveCommand.Unlink(oldRef.GetTarget().GetName(), ObjectId.ZeroId(), name);
		}
		if (newRef != null && newRef.IsSymbolic()) {
			if (oldRef != null) {
				if (oldRef.IsSymbolic()) {
					return ReceiveCommand.Link(oldRef.GetTarget().GetName(), newRef.GetTarget().GetName(), name);
				}
				return ReceiveCommand.Link(oldId, newRef.GetTarget().GetName(), name);
			}
			return ReceiveCommand.Link(ObjectId.ZeroId(), newRef.GetTarget().GetName(), name);
		}
		return new ReceiveCommand(oldId, newId, name);
	}

	private static ObjectId ToId(Ref @ref) {
		if (@ref != null) {
			ObjectId id = @ref.GetObjectId();
			if (id != null) {
				return id;
			}
		}
		return ObjectId.ZeroId();
	}

	/*
	 * Get lock
	 *
	 * @return the lock protecting underlying ReftableReaders against concurrent
	 *         reads.
	 */
	public virtual ReentrantLock GetLock() {
		return @lock;
	}

	/*
	 * Get reader for merged reftable
	 *
	 * @return the merged reftable that is implemented by the stack of
	 *         reftables. Return value must be accessed under lock.
	 * @throws IOException
	 *             on I/O problems
	 */
	private Reftable Reader() {
		if (!@lock.IsLocked()) {
			throw new System.InvalidOperationException("must hold lock to access merged table");
			//$NON-NLS-1$
		}
		if (mergedTables == null) {
			mergedTables = OpenMergedReftable();
		}
		return mergedTables;
	}

	/*
	 * Whether refName is conflicting
	 *
	 * @return whether the given refName would be illegal in a repository that
	 *         uses loose refs.
	 * @param refName
	 *            the name to check
	 * @param added
	 *            a sorted set of refs we pretend have been added to the
	 *            database.
	 * @param deleted
	 *            a set of refs we pretend have been removed from the database.
	 * @throws IOException
	 *             on I/O problems
	 */
	public virtual bool IsNameConflicting(string refName, TreeSet<string> added, Set<string> deleted) {
		@lock.Lock();
		try {
			Reftable table = Reader();
			// Cannot be nested within an existing reference.
			int lastSlash = refName.LastIndexOfOrdinal('/');
			while (0 < lastSlash) {
				string prefix = refName.SubstringTo(0, lastSlash);
				if (!deleted.Contains(prefix) && (table.HasRef(prefix) || added.Contains(prefix))) {
					return true;
				}
				lastSlash = refName.LastIndexOfOrdinal('/', lastSlash - 1);
			}
			// Cannot be the container of an existing reference.
			string prefix_1 = refName + '/';
			RefCursor c = table.SeekRefsWithPrefix(prefix_1);
			while (c.Next()) {
				if (!deleted.Contains(c.GetRef().GetName())) {
					return true;
				}
			}
			string it = added.Ceiling(refName + '/');
			if (it != null && it.StartsWithOrdinal(prefix_1)) {
				return true;
			}
			return false;
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Read a single reference.
	 * <p>
	 * This method expects an unshortened reference name and does not search
	 * using the standard search path.
	 *
	 * @param name
	 *            the unabbreviated name of the reference.
	 * @return the reference (if it exists); else {@code null}.
	 * @throws java.io.IOException
	 *             the reference space cannot be accessed.
	 */
	public virtual Ref ExactRef(string name) {
		@lock.Lock();
		try {
			Reftable table = Reader();
			Ref @ref = table.ExactRef(name);
			if (@ref != null && @ref.IsSymbolic()) {
				return table.Resolve(@ref);
			}
			return @ref;
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Returns refs whose names start with a given prefix.
	 *
	 * @param prefix
	 *            string that names of refs should start with; may be empty (to
	 *            return all refs).
	 * @return immutable list of refs whose names start with {@code prefix}.
	 * @throws java.io.IOException
	 *             the reference space cannot be accessed.
	 */
	public virtual List<Ref> GetRefsByPrefix(string prefix) {
		List<Ref> all = new ArrayList<Ref>();
		@lock.Lock();
		try {
			Reftable table = Reader();
			using (RefCursor rc = RefDatabase.ALL.Equals(prefix) ? table.AllRefs() : table.SeekRefsWithPrefix(prefix))
			{
				while (rc.Next()) {
					Ref @ref = table.Resolve(rc.GetRef());
					if (@ref != null && @ref.GetObjectId() != null) {
						all.Add(@ref);
					}
				}
			}
		}
		finally {
			@lock.Unlock();
		}
		return Collections.UnmodifiableList<Ref>(all);
	}

	/*
	 * Returns refs whose names start with a given prefix excluding all refs
	 * that start with one of the given prefixes.
	 *
	 * @param include
	 *            string that names of refs should start with; may be empty.
	 * @param excludes
	 *            strings that names of refs can't start with; may be empty.
	 * @return immutable list of refs whose names start with {@code include} and
	 *         none of the strings in {@code excludes}.
	 * @throws java.io.IOException
	 *             the reference space cannot be accessed.
	 */
	public virtual List<Ref> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		if (excludes.IsEmpty()) {
			return GetRefsByPrefix(include);
		}
		List<Ref> results = new ArrayList<Ref>();
		@lock.Lock();
		try {
			Reftable table = Reader();
			Iterator<string> excludeIterator = excludes.Stream().Sorted().Collect<List<string>, object>(Collectors.ToList<string>()).Iterator();
			string currentExclusion = excludeIterator.HasNext() ? excludeIterator.Next() : null;
			using (RefCursor rc = RefDatabase.ALL.Equals(include) ? table.AllRefs() : table.SeekRefsWithPrefix(include))
			{
				while (rc.Next()) {
					Ref @ref = table.Resolve(rc.GetRef());
					if (@ref == null || @ref.GetObjectId() == null) {
						continue;
					}
					// Skip prefixes that will never see since we are already further than those
					// prefixes lexicographically.
					while (excludeIterator.HasNext() && !@ref.GetName().StartsWithOrdinal(currentExclusion) && @ref.GetName().CompareToOrdinal(currentExclusion) > 0) {
						currentExclusion = excludeIterator.Next();
					}
					if (currentExclusion != null && @ref.GetName().StartsWithOrdinal(currentExclusion)) {
						rc.SeekPastPrefix(currentExclusion);
						continue;
					}
					results.Add(@ref);
				}
			}
		}
		finally {
			@lock.Unlock();
		}
		return Collections.UnmodifiableList<Ref>(results);
	}

	/*
	 * Whether there is a fast SHA1 to ref map
	 *
	 * @return whether there is a fast SHA1 to ref map.
	 * @throws IOException
	 *             in case of I/O problems.
	 */
	public virtual bool HasFastTipsWithSha1() {
		@lock.Lock();
		try {
			return Reader().HasObjectMap();
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Returns all refs that resolve directly to the given {@link ObjectId}.
	 * Includes peeled {@link ObjectId}s.
	 *
	 * @param id
	 *            {@link ObjectId} to resolve
	 * @return a {@link Set} of {@link Ref}s whose tips point to the provided
	 *         id.
	 * @throws java.io.IOException
	 *             on I/O errors.
	 */
	public virtual Set<Ref> GetTipsWithSha1(ObjectId id) {
		@lock.Lock();
		try {
			RefCursor cursor = Reader().ByObjectId(id);
			Set<Ref> refs = new HashSet<Ref>();
			while (cursor.Next()) {
				refs.Add(cursor.GetRef());
			}
			return refs;
		}
		finally {
			@lock.Unlock();
		}
	}

	/*
	 * Drops all data that might be cached in memory.
	 */
	public virtual void ClearCache() {
		@lock.Lock();
		try {
			mergedTables = null;
		}
		finally {
			@lock.Unlock();
		}
	}
}
