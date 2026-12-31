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
using DfsReftableDatabase = NGit.Internal.Storage.Dfs.DfsReftableDatabase;
using IRef = NGit.IRef;
using IReflogReader = NGit.IReflogReader;
using ObjectId = NGit.ObjectId;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RefDatabase = NGit.RefDatabase;

/// <summary>
/// Operations on <see cref="MergedReftable"/> that is common to various reftable-using
/// subclasses of <see cref="RefDatabase"/>. See
/// <see cref="DfsReftableDatabase"/> for an
/// example.
/// </summary>
public abstract class ReftableDatabase {
	// Protects mergedTables.
	private readonly ReentrantLock @lock = new ReentrantLock(true);

	private Reftable mergedTables;

	/// <summary>
	/// ReftableDatabase lazily initializes its merged reftable on the first read after
	/// construction or clearCache() call. This function should always instantiate a new
	/// MergedReftable based on the list of reftables specified by the underlying storage.
	/// </summary>
	/// <returns>the ReftableStack for this instance</returns>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	public abstract MergedReftable OpenMergedReftable();

	/// <summary>Get next update index</summary>
	/// <returns>
	/// the next available logical timestamp for an additional reftable
	///         in the stack.
	/// </returns>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	public virtual long NextUpdateIndex() {
		@lock.Lock();
		try {
			return Reader().MaxUpdateIndex() + 1;
		}
		finally {
			@lock.Unlock();
		}
	}

	/// <summary>Get ReflogReader</summary>
	/// <returns>a ReflogReader for the given ref</returns>
	/// <param name="refname">the name of the ref.</param>
	/// <exception cref="System.IO.IOException">on I/O problems</exception>
	public virtual IReflogReader GetReflogReader(string refname) {
		@lock.Lock();
		try {
			return new ReftableReflogReader(@lock, Reader(), refname);
		}
		finally {
			@lock.Unlock();
		}
	}

	/// <summary>Create a ReceiveCommand for the change from oldRef to newRef</summary>
	/// <returns>a ReceiveCommand for the change from oldRef to newRef</returns>
	/// <param name="oldRef">a ref</param>
	/// <param name="newRef">a ref</param>
	public static ReceiveCommand ToCommand(IRef oldRef, IRef newRef) {
		ObjectId oldId = ToId(oldRef);
		ObjectId newId = ToId(newRef);
		string name = oldRef != null ? oldRef.Name : newRef.Name;
		if (oldRef != null && oldRef.IsSymbolic) {
			if (newRef != null) {
				if (newRef.IsSymbolic) {
					return ReceiveCommand.Link(oldRef.Target.Name, newRef.Target.Name, name);
				}
				// This should pass in oldId for compat with
				// RefDirectoryUpdate
				return ReceiveCommand.Unlink(oldRef.Target.Name, newId, name);
			}
			return ReceiveCommand.Unlink(oldRef.Target.Name, ObjectId.ZeroId(), name);
		}
		if (newRef != null && newRef.IsSymbolic) {
			if (oldRef != null) {
				if (oldRef.IsSymbolic) {
					return ReceiveCommand.Link(oldRef.Target.Name, newRef.Target.Name, name);
				}
				return ReceiveCommand.Link(oldId, newRef.Target.Name, name);
			}
			return ReceiveCommand.Link(ObjectId.ZeroId(), newRef.Target.Name, name);
		}
		return new ReceiveCommand(oldId, newId, name);
	}

	private static ObjectId ToId(IRef @ref) {
		if (@ref != null) {
			ObjectId id = @ref.ObjectId;
			if (id != null) {
				return id;
			}
		}
		return ObjectId.ZeroId();
	}

	/// <summary>Get lock</summary>
	/// <value>
	/// the lock protecting underlying ReftableReaders against concurrent
	///         reads.
	/// </value>
	public virtual ReentrantLock Lock => @lock;

	/// <summary>Get reader for merged reftable</summary>
	/// <returns>
	/// the merged reftable that is implemented by the stack of
	///         reftables. Return value must be accessed under lock.
	/// </returns>
	/// <exception cref="System.IO.IOException">on I/O problems</exception>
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

	/// <summary>Whether refName is conflicting</summary>
	/// <returns>
	/// whether the given refName would be illegal in a repository that
	///         uses loose refs.
	/// </returns>
	/// <param name="refName">the name to check</param>
	/// <param name="added">
	/// a sorted set of refs we pretend have been added to the
	///            database.
	/// </param>
	/// <param name="deleted">a set of refs we pretend have been removed from the database.</param>
	/// <exception cref="System.IO.IOException">on I/O problems</exception>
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
				if (!deleted.Contains(c.Ref.Name)) {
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

	/// <summary>Read a single reference.</summary>
	/// <param name="name">the unabbreviated name of the reference.</param>
	/// <returns>the reference (if it exists); else <c>null</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// This method expects an unshortened reference name and does not search
	/// using the standard search path.
	/// </remarks>
	public virtual IRef ExactRef(string name) {
		@lock.Lock();
		try {
			Reftable table = Reader();
			IRef @ref = table.ExactRef(name);
			if (@ref != null && @ref.IsSymbolic) {
				return table.Resolve(@ref);
			}
			return @ref;
		}
		finally {
			@lock.Unlock();
		}
	}

	/// <summary>Returns refs whose names start with a given prefix.</summary>
	/// <param name="prefix">
	/// string that names of refs should start with; may be empty (to
	///            return all refs).
	/// </param>
	/// <returns>immutable list of refs whose names start with <c>prefix</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	public virtual List<IRef> GetRefsByPrefix(string prefix) {
		List<IRef> all = new ArrayList<IRef>();
		@lock.Lock();
		try {
			Reftable table = Reader();
			using (RefCursor rc = RefDatabase.All.Equals(prefix) ? table.AllRefs() : table.SeekRefsWithPrefix(prefix))
			{
				while (rc.Next()) {
					IRef @ref = table.Resolve(rc.Ref);
					if (@ref != null && @ref.ObjectId != null) {
						all.Add(@ref);
					}
				}
			}
		}
		finally {
			@lock.Unlock();
		}
		return Collections.UnmodifiableList<IRef>(all);
	}

	/// <summary>
	/// Returns refs whose names start with a given prefix excluding all refs
	/// that start with one of the given prefixes.
	/// </summary>
	/// <param name="include">string that names of refs should start with; may be empty.</param>
	/// <param name="excludes">strings that names of refs can't start with; may be empty.</param>
	/// <returns>
	/// immutable list of refs whose names start with <c>include</c> and
	///         none of the strings in <c>excludes</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	public virtual List<IRef> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		if (excludes.IsEmpty()) {
			return GetRefsByPrefix(include);
		}
		List<IRef> results = new ArrayList<IRef>();
		@lock.Lock();
		try {
			Reftable table = Reader();
			Iterator<string> excludeIterator = excludes.Stream().Sorted().Collect<List<string>, object>(Collectors.ToList<string>()).Iterator();
			string currentExclusion = excludeIterator.HasNext() ? excludeIterator.Next() : null;
			using (RefCursor rc = RefDatabase.All.Equals(include) ? table.AllRefs() : table.SeekRefsWithPrefix(include))
			{
				while (rc.Next()) {
					IRef @ref = table.Resolve(rc.Ref);
					if (@ref == null || @ref.ObjectId == null) {
						continue;
					}
					// Skip prefixes that will never see since we are already further than those
					// prefixes lexicographically.
					while (excludeIterator.HasNext() && !@ref.Name.StartsWithOrdinal(currentExclusion) && @ref.Name.CompareToOrdinal(currentExclusion) > 0) {
						currentExclusion = excludeIterator.Next();
					}
					if (currentExclusion != null && @ref.Name.StartsWithOrdinal(currentExclusion)) {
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
		return Collections.UnmodifiableList<IRef>(results);
	}

	/// <summary>Whether there is a fast SHA1 to ref map</summary>
	/// <returns>whether there is a fast SHA1 to ref map.</returns>
	/// <exception cref="System.IO.IOException">in case of I/O problems.</exception>
	public virtual bool HasFastTipsWithSha1() {
		@lock.Lock();
		try {
			return Reader().HasObjectMap();
		}
		finally {
			@lock.Unlock();
		}
	}

	/// <summary>
	/// Returns all refs that resolve directly to the given <see cref="ObjectId"/>.
	/// Includes peeled <see cref="ObjectId"/>s.
	/// </summary>
	/// <param name="id"><see cref="ObjectId"/> to resolve</param>
	/// <returns>
	/// a <c>Set</c> of <see cref="IRef"/>s whose tips point to the provided
	///         id.
	/// </returns>
	/// <exception cref="System.IO.IOException">on I/O errors.</exception>
	public virtual Set<IRef> GetTipsWithSha1(ObjectId id) {
		@lock.Lock();
		try {
			RefCursor cursor = Reader().ByObjectId(id);
			Set<IRef> refs = new HashSet<IRef>();
			while (cursor.Next()) {
				refs.Add(cursor.Ref);
			}
			return refs;
		}
		finally {
			@lock.Unlock();
		}
	}

	/// <summary>Drops all data that might be cached in memory.</summary>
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
