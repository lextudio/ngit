/*
 * Copyright (C) 2010, 2013 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using PackRefsCommand = NGit.Api.PackRefsCommand;
using ReceivePack = NGit.Transport.ReceivePack;

/// <summary>Abstraction of name to <see cref="ObjectId"/> mapping.</summary>
/// <remarks>
/// A reference database stores a mapping of reference names to
/// <see cref="ObjectId"/>. Every
/// <see cref="Repository"/> has a single reference database,
/// mapping names to the tips of the object graph contained by the
/// <see cref="ObjectDatabase"/>.
/// </remarks>
public abstract class RefDatabase {
	/// <summary>Order of prefixes to search when using non-absolute references.</summary>
	/// <remarks>
	/// <see cref="RefDatabase.FindRef"/> takes this search space into consideration when
	/// locating a reference by name. The first entry in the path is always
	/// <c>""</c>, ensuring that absolute references are resolved without
	/// further mangling.
	/// </remarks>
	[Sharpen.JavaName("SEARCH_PATH")] protected internal static readonly string[] SearchPath = new string[] { "", Constants.RRefs, Constants.RTags, Constants.RHeads, Constants.RRemotes };

	/// <summary>Maximum number of times a <see cref="SymbolicRef"/> can be traversed.</summary>
	/// <remarks>
	/// If the reference is nested deeper than this depth, the implementation
	/// should either fail, or at least claim the reference does not exist.
	/// </remarks>
	[Sharpen.JavaName("MAX_SYMBOLIC_REF_DEPTH")] public const int MaxSymbolicRefDepth = 5;

	/// <summary>
	/// Magic value for <see cref="RefDatabase.GetRefsByPrefix"/> to return all
	/// references.
	/// </summary>
	[Sharpen.JavaName("ALL")] public const string All = "";

	//$NON-NLS-1$
	/// <summary>The names of additional refs</summary>
	protected internal static readonly string[] additionalRefsNames = new string[] { Constants.MergeHead, Constants.FetchHead, Constants.OrigHead, Constants.CherryPickHead, Constants.RevertHead };

	/// <summary>Initialize a new reference database at this location.</summary>
	/// <exception cref="System.IO.IOException">the database could not be created.</exception>
	public abstract void Create();

	/// <summary>Close any resources held by this database.</summary>
	public abstract void Close();

	/// <summary>
	/// With versioning, each reference has a version number that increases on
	/// update. See <see cref="IRef.UpdateIndex"/>.
	/// </summary>
	/// <returns>true if the implementation assigns update indices to references.</returns>
	public virtual bool HasVersioning() {
		return false;
	}

	/// <summary>Determine if a proposed reference name overlaps with an existing one.</summary>
	/// <param name="name">proposed name.</param>
	/// <returns>
	/// true if the name overlaps with an existing reference; false if
	///         using this name right now would be safe.
	/// </returns>
	/// <exception cref="System.IO.IOException">the database could not be read to check for conflicts.</exception>
	/// <seealso cref="RefDatabase.GetConflictingNames"/>
	/// <remarks>
	/// <para>
	/// Reference names use '/' as a component separator, and may be stored in a
	/// hierarchical storage such as a directory on the local filesystem.
	/// </para><para>
	/// If the reference "refs/heads/foo" exists then "refs/heads/foo/bar" must
	/// not exist, as a reference cannot have a value and also be a container for
	/// other references at the same time.
	/// </para><para>
	/// If the reference "refs/heads/foo/bar" exists than the reference
	/// "refs/heads/foo" cannot exist, for the same reason.</para>
	/// </remarks>
	public abstract bool IsNameConflicting(string name);

	/// <summary>
	/// Determine if a proposed reference cannot coexist with existing ones. If
	/// the passed name already exists, it's not considered a conflict.
	/// </summary>
	/// <param name="name">proposed name to check for conflicts against</param>
	/// <returns>
	/// a collection of full names of existing refs which would conflict
	///         with the passed ref name; empty collection when there are no
	///         conflicts
	/// </returns>
	/// <exception cref="System.IO.IOException">if an error occurred</exception>
	/// <seealso cref="RefDatabase.IsNameConflicting"/>
	public virtual Collection<string> GetConflictingNames(string name) {
		Map<string, IRef> allRefs = GetRefs(All);
		// Cannot be nested within an existing reference.
		int lastSlash = name.LastIndexOfOrdinal('/');
		while (0 < lastSlash) {
			string needle = name.SubstringTo(0, lastSlash);
			if (allRefs.ContainsKey(needle)) {
				return Collections.SingletonList<string>(needle);
			}
			lastSlash = name.LastIndexOfOrdinal('/', lastSlash - 1);
		}
		List<string> conflicting = new ArrayList<string>();
		// Cannot be the container of an existing reference.
		string prefix = name + '/';
		foreach (string existing in allRefs.KeySet()) {
			if (existing.StartsWithOrdinal(prefix)) {
				conflicting.Add(existing);
			}
		}
		return Collections.UnmodifiableList<string>(conflicting);
	}

	/// <summary>Create a new update command to create, modify or delete a reference.</summary>
	/// <param name="name">the name of the reference.</param>
	/// <param name="detach">
	/// if <c>true</c> and <c>name</c> is currently a
	///            <see cref="SymbolicRef"/>, the update will
	///            replace it with an <see cref="ObjectIdRef"/>.
	///            Otherwise, the update will recursively traverse
	///            <see cref="SymbolicRef"/>s and operate on the
	///            leaf <see cref="ObjectIdRef"/>.
	/// </param>
	/// <returns>a new update for the requested name; never null.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	public abstract RefUpdate NewUpdate(string name, bool detach);

	/// <summary>Create a new update command to rename a reference.</summary>
	/// <param name="fromName">name of reference to rename from</param>
	/// <param name="toName">name of reference to rename to</param>
	/// <returns>an update command that knows how to rename a branch to another.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	public abstract RefRename NewRename(string fromName, string toName);

	/// <summary>Create a new batch update to attempt on this database.</summary>
	/// <returns>a new batch update object.</returns>
	/// <remarks>The default implementation performs a sequential update of each command.</remarks>
	public virtual BatchRefUpdate NewBatchUpdate() {
		return new BatchRefUpdate(this);
	}

	/// <summary>
	/// Whether the database is capable of performing batch updates as atomic
	/// transactions.
	/// </summary>
	/// <returns>whether transactions are atomic by default.</returns>
	/// <remarks>
	/// <para>
	/// If true, by default <see cref="BatchRefUpdate"/> instances
	/// will perform updates atomically, meaning either all updates will succeed,
	/// or all updates will fail. It is still possible to turn off this behavior
	/// on a per-batch basis by calling <c>update.setAtomic(false)</c>.
	/// </para><para>
	/// If false, <see cref="BatchRefUpdate"/> instances will
	/// never perform updates atomically, and calling
	/// <c>update.setAtomic(true)</c> will cause the entire batch to fail with
	/// <c>REJECTED_OTHER_REASON</c>.
	/// </para><para>
	/// This definition of atomicity is stronger than what is provided by
	/// <see cref="ReceivePack"/>. <c>ReceivePack</c> will
	/// attempt to reject all commands if it knows in advance some commands may
	/// fail, even if the storage layer does not support atomic transactions.
	/// Here, atomicity applies even in the case of unforeseeable errors.</para>
	/// </remarks>
	public virtual bool PerformsAtomicTransactions() {
		return false;
	}

	/// <summary>Read a single reference.</summary>
	/// <param name="name">
	/// the name of the reference. May be a short name which must be
	///            searched for using the standard <see cref="RefDatabase.SearchPath"/>.
	/// </param>
	/// <returns>the reference (if it exists); else <c>null</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// <para>
	/// Aside from taking advantage of <see cref="RefDatabase.SearchPath"/>, this method may be
	/// able to more quickly resolve a single reference name than obtaining the
	/// complete namespace by <c>getRefs(ALL).get(name)</c>.
	/// </para><para>
	/// To read a specific reference without using @{link #SEARCH_PATH}, see
	/// <see cref="RefDatabase.ExactRef"/>.</para>
	/// </remarks>
	public IRef FindRef(string name) {
		string[] names = new string[SearchPath.Length];
		for (int i = 0; i < SearchPath.Length; i++) {
			names[i] = SearchPath[i] + name;
		}
		return FirstExactRef(names);
	}

	/// <summary>Read a single reference.</summary>
	/// <param name="name">the unabbreviated name of the reference.</param>
	/// <returns>the reference (if it exists); else <c>null</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// Unlike <see cref="RefDatabase.FindRef"/>, this method expects an unshortened reference
	/// name and does not search using the standard <see cref="RefDatabase.SearchPath"/>.
	/// </remarks>
	public abstract IRef ExactRef(string name);

	/// <summary>Read the specified references.</summary>
	/// <param name="refs">the unabbreviated names of references to look up.</param>
	/// <returns>
	/// modifiable map describing any refs that exist among the ref
	///         ref names supplied. The map can be an unsorted map.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// This method expects a list of unshortened reference names and returns
	/// a map from reference names to refs.  Any named references that do not
	/// exist will not be included in the returned map.
	/// </remarks>
	public virtual Map<string, IRef> ExactRef(params string[] refs) {
		Map<string, IRef> result = new HashMap<string, IRef>(refs.Length);
		foreach (string name in refs) {
			IRef @ref = ExactRef(name);
			if (@ref != null) {
				result.Put(name, @ref);
			}
		}
		return result;
	}

	/// <summary>Find the first named reference.</summary>
	/// <param name="refs">the unabbreviated names of references to look up.</param>
	/// <returns>the first named reference that exists (if any); else <c>null</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// This method expects a list of unshortened reference names and returns
	/// the first that exists.
	/// </remarks>
	public virtual IRef FirstExactRef(params string[] refs) {
		foreach (string name in refs) {
			IRef @ref = ExactRef(name);
			if (@ref != null) {
				return @ref;
			}
		}
		return null;
	}

	/// <summary>Returns all refs.</summary>
	/// <returns>immutable list of all refs.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// <para>
	/// This includes <c>HEAD</c>, branches under <c>ref/heads/</c>, tags under
	/// <c>refs/tags/</c>, etc. It does not include pseudo-refs like
	/// <c>FETCH_HEAD</c>; for those, see <see cref="RefDatabase.GetAdditionalRefs"/>.
	/// </para><para>
	/// Symbolic references to a non-existent ref (for example, <c>HEAD</c>
	/// pointing to a branch yet to be born) are not included.
	/// </para><para>
	/// Callers interested in only a portion of the ref hierarchy can call
	/// <see cref="RefDatabase.GetRefsByPrefix"/> instead.</para>
	/// </remarks>
	public virtual List<IRef> GetRefs() {
		return GetRefsByPrefix(All);
	}

	/// <summary>Get the reflog reader</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// a <see cref="IReflogReader"/> for the supplied
	///         refname, or <c>null</c> if the named ref does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">the ref could not be accessed.</exception>
	public virtual IReflogReader GetReflogReader(string refName) {
		IRef @ref = ExactRef(refName);
		if (@ref == null) {
			return null;
		}
		return GetReflogReader(@ref);
	}

	/// <summary>Get the reflog reader.</summary>
	/// <param name="ref">a Ref</param>
	/// <returns>a <see cref="IReflogReader"/> for the supplied ref.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public abstract IReflogReader GetReflogReader(IRef @ref);

	/// <summary>Get a section of the reference namespace.</summary>
	/// <param name="prefix">
	/// prefix to search the namespace with; must end with <c>/</c>.
	///            If the empty string (<see cref="RefDatabase.All"/>), obtain a complete snapshot
	///            of all references.
	/// </param>
	/// <returns>
	/// modifiable map that is a complete snapshot of the current
	///         reference namespace, with <c>prefix</c> removed from the start
	///         of each key. The map can be an unsorted map.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>Deprecated. use <see cref="RefDatabase.GetRefsByPrefix"/> instead</remarks>
	public abstract Map<string, IRef> GetRefs(string prefix);

	/// <summary>Returns refs whose names start with a given prefix.</summary>
	/// <param name="prefix">
	/// string that names of refs should start with; may be empty (to
	///            return all refs).
	/// </param>
	/// <returns>immutable list of refs whose names start with <c>prefix</c>.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// The default implementation uses <see cref="RefDatabase.GetRefs"/>. Implementors of
	/// <see cref="RefDatabase"/> should override this method directly if a better
	/// implementation is possible.
	/// </remarks>
	public virtual List<IRef> GetRefsByPrefix(string prefix) {
		Map<string, IRef> coarseRefs;
		int lastSlash = prefix.LastIndexOfOrdinal('/');
		if (lastSlash == -1) {
			coarseRefs = GetRefs(All);
		}
		else {
			coarseRefs = GetRefs(prefix.SubstringTo(0, lastSlash + 1));
		}
		List<IRef> result;
		if (lastSlash + 1 == prefix.Length) {
			result = coarseRefs.Values().Stream().Collect<List<IRef>, object>(Collectors.ToList<IRef>());
		}
		else {
			string p = prefix.Substring(lastSlash + 1);
			result = coarseRefs.EntrySet().Stream().Filter(new PredicateLambda<Map.Entry<string, IRef>>((e) => e.GetKey().StartsWithOrdinal(p))).Map<IRef>(new FunctionLambda<Map.Entry<string, IRef>, IRef>((e) => e.GetValue())).Collect<List<IRef>, object>(Collectors.ToList<IRef>());
		}
		return Collections.UnmodifiableList<IRef>(result);
	}

	/// <summary>
	/// Returns refs whose names start with a given prefix excluding all refs
	/// that start with one of the given prefixes.
	/// </summary>
	/// <param name="include">string that names of refs should start with; may be empty.</param>
	/// <param name="excludes">strings that names of refs can't start with; may be empty.</param>
	/// <returns>
	/// immutable list of refs whose names start with <c>prefix</c> and
	///         none of the strings in <c>excludes</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// The default implementation is not efficient. Implementors of
	/// <see cref="RefDatabase"/> should override this method directly if a better
	/// implementation is possible.
	/// </remarks>
	public virtual List<IRef> GetRefsByPrefixWithExclusions(string include, Set<string> excludes) {
		Stream<IRef> refs = GetRefs(include).Values().Stream();
		foreach (string exclude in excludes) {
			refs = refs.Filter(new PredicateLambda<IRef>((r) => !r.Name.StartsWithOrdinal(exclude)));
		}
		return Collections.UnmodifiableList<IRef>(refs.Collect<List<IRef>, object>(Collectors.ToList<IRef>()));
	}

	/// <summary>Returns refs whose names start with one of the given prefixes.</summary>
	/// <param name="prefixes">strings that names of refs should start with.</param>
	/// <returns>
	/// immutable list of refs whose names start with one of
	///         <c>prefixes</c>. Refs can be unsorted and may contain duplicates
	///         if the prefixes overlap.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// The default implementation uses <see cref="RefDatabase.GetRefsByPrefix"/>.
	/// Implementors of <see cref="RefDatabase"/> should override this method directly
	/// if a better implementation is possible.
	/// </remarks>
	public virtual List<IRef> GetRefsByPrefix(params string[] prefixes) {
		List<IRef> result = new ArrayList<IRef>();
		foreach (string prefix in prefixes) {
			result.AddAll(GetRefsByPrefix(prefix));
		}
		return Collections.UnmodifiableList<IRef>(result);
	}

	/// <summary>
	/// Returns all refs that resolve directly to the given <see cref="ObjectId"/>.
	/// Includes peeled <see cref="ObjectId"/>s. This is the inverse lookup of
	/// <see cref="RefDatabase.ExactRef"/>.
	/// </summary>
	/// <param name="id"><see cref="ObjectId"/> to resolve</param>
	/// <returns>
	/// a <c>Set</c> of <see cref="IRef"/>s whose tips point to the provided
	///         id.
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// The default implementation uses a linear scan. Implementors of
	/// <see cref="RefDatabase"/> should override this method directly if a better
	/// implementation is possible.
	/// </remarks>
	public virtual Set<IRef> GetTipsWithSha1(ObjectId id) {
		return GetRefs().Stream().Filter(new PredicateLambda<IRef>((r) => id.Equals(r.ObjectId) || id.Equals(r.PeeledObjectId))).Collect<Set<IRef>, object>(Collectors.ToSet<IRef>());
	}

	/// <summary>
	/// If the ref database does not support fast inverse queries, it may be
	/// advantageous to build a complete SHA1 to ref map in advance for multiple
	/// uses. To let applications decide on this decision, this function
	/// indicates whether the inverse map is available.
	/// </summary>
	/// <returns>whether this RefDatabase supports fast inverse ref queries.</returns>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	public virtual bool HasFastTipsWithSha1() {
		return false;
	}

	/// <summary>Check if any refs exist in the ref database.</summary>
	/// <returns>true if the database has refs.</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// This uses the same definition of refs as <see cref="RefDatabase.GetRefs"/>. In
	/// particular, returns <c>false</c> in a new repository with no refs under
	/// <c>refs/</c> and <c>HEAD</c> pointing to a branch yet to be born, and
	/// returns <c>true</c> in a repository with no refs under <c>refs/</c> and
	/// a detached <c>HEAD</c> pointing to history.
	/// </remarks>
	public virtual bool HasRefs() {
		return !GetRefs().IsEmpty();
	}

	/// <summary>Get the additional reference-like entities from the repository.</summary>
	/// <returns>a list of additional refs</returns>
	/// <exception cref="System.IO.IOException">the reference space cannot be accessed.</exception>
	/// <remarks>
	/// The result list includes non-ref items such as MERGE_HEAD and
	/// FETCH_RESULT cast to be refs. The names of these refs are not returned by
	/// <c>getRefs()</c> but are accepted by <see cref="RefDatabase.FindRef"/>
	/// and <see cref="RefDatabase.ExactRef"/>.
	/// </remarks>
	public abstract List<IRef> GetAdditionalRefs();

	/// <summary>Peel a possibly unpeeled reference by traversing the annotated tags.</summary>
	/// <param name="ref">The reference to peel</param>
	/// <returns>
	/// <c>ref</c> if <c>ref.isPeeled()</c> is true; otherwise a new
	///         Ref object representing the same data as Ref, but isPeeled() will
	///         be true and getPeeledObjectId() will contain the peeled object
	///         (or <c>null</c>).
	/// </returns>
	/// <exception cref="System.IO.IOException">the reference space or object space cannot be accessed.</exception>
	/// <remarks>
	/// <para>
	/// If the reference cannot be peeled (as it does not refer to an annotated
	/// tag) the peeled id stays null, but
	/// <see cref="IRef.IsPeeled"/> will be true.
	/// </para><para>
	/// Implementors should check <see cref="IRef.IsPeeled"/>
	/// before performing any additional work effort.</para>
	/// </remarks>
	public abstract IRef Peel(IRef @ref);

	/// <summary>Triggers a refresh of all internal data structures.</summary>
	/// <remarks>
	/// <para>
	/// In case the RefDatabase implementation has internal caches this method
	/// will trigger that all these caches are cleared.
	/// </para><para>
	/// Implementors should overwrite this method if they use any kind of caches.</para>
	/// </remarks>
	public virtual void Refresh() {
		// nothing
	}

	/// <summary>Try to find the specified name in the ref map using <see cref="RefDatabase.SearchPath"/>.</summary>
	/// <param name="map">
	/// map of refs to search within. Names should be fully qualified,
	///            e.g. "refs/heads/master".
	/// </param>
	/// <param name="name">
	/// short name of ref to find, e.g. "master" to find
	///            "refs/heads/master" in map.
	/// </param>
	/// <returns>The first ref matching the name, or <c>null</c> if not found.</returns>
	public static IRef FindRef(Map<string, IRef> map, string name) {
		foreach (string prefix in SearchPath) {
			string fullname = prefix + name;
			IRef @ref = map.Get(fullname);
			if (@ref != null) {
				return @ref;
			}
		}
		return null;
	}

	/// <summary>Optimize pack ref storage.</summary>
	/// <param name="pm">a progress monitor</param>
	/// <param name="packRefs"><see cref="PackRefsCommand"/> to control ref packing behavior</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void PackRefs(IProgressMonitor pm, PackRefsCommand packRefs) {
		// nothing
	}
}
