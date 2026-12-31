/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/// <summary>Helper class to manipulate a list of packs with (maybe) midxs.</summary>
public sealed class MidxPackList {
	[Sharpen.JavaName("PACK_NAME_COMPARATOR")] private static readonly Comparator<DfsPackFile> PackNameComparator = Comparator.Comparing<DfsPackFile, string>(new FunctionLambda<DfsPackFile, string>((pack) => pack.PackDescription.PackName));

	/// <summary>Wrap the packs list into a MidxPackList</summary>
	/// <param name="packs">list of packs (regular or tip midxs)</param>
	/// <returns>a MidxPackList instance</returns>
	/// <remarks>The input list is well-formed, doesn't have duplicated packs/midxs.</remarks>
	public static MidxPackList Create(params DfsPackFile[] packs) {
		return new MidxPackList(Arrays.AsList<DfsPackFile>(packs));
	}

	private readonly List<DfsPackFile> packs;

	private MidxPackList(List<DfsPackFile> packs) {
		this.packs = packs;
	}

	/// <summary>Get all plain packs in the list, either top-level or inside midxs</summary>
	/// <value>
	/// a list of all "real" packs in this pack list, either top level or
	///         inside midxs.
	/// </value>
	/// <remarks>
	/// Inside midx, the packs are in reverse lookup order. This code restores
	/// their original order. i.e. the list with packs [INSERT, midx(COMPACT-2,
	/// COMPACT-3), midx(GC, COMPACT-1)] becomes [INSERT, COMPACT-3, COMPACT-2,
	/// COMPACT-1, GC].
	/// </remarks>
	public List<DfsPackFile> AllPlainPacks {
		get {
			List<DfsPackFile> plainPacks = new ArrayList<DfsPackFile>();
			Queue<DfsPackFile> pending = new ArrayDeque<DfsPackFile>(packs);
			while (!pending.IsEmpty()) {
				DfsPackFile pack = pending.Poll();
				if (pack is DfsPackFileMidx midxPack) {
					// Midx order is the reverse of object lookup order
					ArrayList<DfsPackFile> coveredPacks = new ArrayList<DfsPackFile>(midxPack.CoveredPacks);
					Collections.Reverse(coveredPacks);
					plainPacks.AddAll(coveredPacks);
					if (midxPack.MultipackIndexBase != null) {
						pending.Add(midxPack.MultipackIndexBase);
					}
				}
				else {
					plainPacks.Add(pack);
				}
			}
			return plainPacks;
		}
	}

	/// <summary>Get all midx in the list, either top-level or inside other midxs</summary>
	/// <value>
	/// a list of all midxs in thist list, either top level or nested
	///         inside other midxs.
	/// </value>
	public List<DfsPackFileMidx> AllMidxPacks {
		get {
			List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.PackDescription.HasFileExt(PackExt.MultiPackIndex))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
			List<DfsPackFileMidx> midxPacks = new ArrayList<DfsPackFileMidx>();
			Queue<DfsPackFileMidx> pending = new ArrayDeque<DfsPackFileMidx>(topLevelMidxs);
			while (!pending.IsEmpty()) {
				DfsPackFileMidx midx = pending.Poll();
				midxPacks.Add(midx);
				if (midx.MultipackIndexBase != null) {
					pending.Add(midx.MultipackIndexBase);
				}
			}
			return midxPacks;
		}
	}

	/// <summary>Alias for <see cref="MidxPackList.FindAllCoveringMidxs"/>, as convenience for tests</summary>
	/// <param name="pack">a single pack</param>
	/// <returns>all the midxs that include (directly or indirectly) the pack</returns>
	internal Set<DfsPackFileMidx> FindAllCoveringMidxs(params DfsPackFile[] pack) {
		return FindAllCoveringMidxs(Arrays.AsList<DfsPackFile>(pack));
	}

	/// <summary>Return all the midxs that cover (directoy or indirectly) a set of packs</summary>
	/// <param name="queryPacks">subset of packs we are checking for coverage</param>
	/// <returns>set of midxs from the packlist that should also be removed</returns>
	/// <remarks>
	/// In a chain like midx3(p6, p5) -&gt; midx2(p4, p3) -&gt; midx1(p2, p1), if we
	/// check for p3, midx3 and midx2 are covering it and midx1 is not.
	/// </remarks>
	public Set<DfsPackFileMidx> FindAllCoveringMidxs(List<DfsPackFile> queryPacks) {
		if (queryPacks.IsEmpty()) {
			return Collections.EmptySet<DfsPackFileMidx>();
		}
		List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.PackDescription.HasFileExt(PackExt.MultiPackIndex))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
		if (topLevelMidxs.IsEmpty()) {
			return Collections.EmptySet<DfsPackFileMidx>();
		}
		// TODO(ifrade): Delete from queryPacks as we find them and stop if we
		// are done
		Set<DfsPackFileMidx> impactedMidxs = AsSet<DfsPackFileMidx>(List.Of<DfsPackFileMidx>());
		foreach (DfsPackFileMidx midx in topLevelMidxs) {
			List<DfsPackFileMidx> visitedMidxs = new ArrayList<DfsPackFileMidx>();
			DfsPackFileMidx current = midx;
			while (current != null) {
				visitedMidxs.Add(current);
				if (ContainsAny(current.CoveredPacks, queryPacks)) {
					// Anything above in the chain is also covering this pack
					impactedMidxs.AddAll(visitedMidxs);
					// Reset the list and keep going, maybe something
					// deeper in the chain is also affected
					visitedMidxs.Clear();
				}
				current = current.MultipackIndexBase;
			}
			visitedMidxs.Clear();
		}
		return impactedMidxs;
	}

	/// <summary>Return the top midx of the chain in the repo</summary>
	/// <value>top midx</value>
	/// <remarks>In the unlikely case of multiple unconnected midxs, take the most recent.</remarks>
	public DfsPackFileMidx TopMidxPack {
		get {
			List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.PackDescription.HasFileExt(PackExt.MultiPackIndex))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
			if (topLevelMidxs.IsEmpty()) {
				return null;
			}
			if (topLevelMidxs.Size() == 1) {
				return topLevelMidxs.Get(0);
			}
			Optional<DfsPackFileMidx> newest = topLevelMidxs.Stream().Max(Comparator.ComparingLong<DfsPackFileMidx>(new ToLongFunctionLambda<DfsPackFileMidx>((p) => p.PackDescription.LastModified)));
			return newest.OrElse(null);
		}
	}

	/// <summary>Return all the plain packs not covered by this midx or its parents.</summary>
	/// <param name="midx">a multipack index. Null midx returns all packs in db.</param>
	/// <returns>
	/// all the packs in the db that are not covered by this midx or its
	///         parents.
	/// </returns>
	public List<DfsPackFile> GetPlainPacksNotCoveredBy(DfsPackFileMidx midx) {
		if (midx == null) {
			return AllPlainPacks;
		}
		TreeSet<DfsPackFile> covered = AsSet<DfsPackFile>(midx.AllCoveredPacks);
		// We cannot just take "all packs that are not midx" from the list
		// because this midx could be the middle in a chain.
		return AllPlainPacks.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => !covered.Contains(p))).ToList();
	}

	/// <summary>Get a builder to add/remove packs from the list</summary>
	/// <returns>the builder</returns>
	public MidxPackList.Builder Edit() {
		return new MidxPackList.Builder(packs);
	}

	/// <summary>
	/// Builder to mutate the list of packs.
	///
	/// It removes midxs from the list as packs are removed, to maintain a valid
	/// view of the packlist
	/// </summary>
	public sealed class Builder {
		internal readonly List<DfsPackFile> packList;

		internal Builder(List<DfsPackFile> packs) {
			this.packList = new ArrayList<DfsPackFile>(packs);
		}

		/// <summary>Add pack to the packlist</summary>
		/// <param name="toAdd">pack to add</param>
		/// <returns>this builder</returns>
		public MidxPackList.Builder Add(DfsPackFile toAdd) {
			packList.Add(toAdd);
			return this;
		}

		/// <summary>
		/// Delete the pack from the pack list
		///
		/// Including any midx covering it directly or indirectly
		/// </summary>
		/// <param name="toDelete">a pack to remove from the list</param>
		/// <returns>this builder</returns>
		public MidxPackList.Builder Delete(DfsPackFile toDelete) {
			// Check first top-level packs. In compact these are the most
			// common packages being replaced.
			DfsPackDescription toDeleteDesc = toDelete.PackDescription;
			for (int i = 0; i < packList.Size(); i++) {
				if (packList.Get(i).PackDescription.Equals(toDeleteDesc)) {
					packList.Remove(i);
					return this;
				}
			}
			// If the pack is not "top-level", it may be covered by midx.
			// We need to remove the pack, its covering midxs, but keep the
			// other covered packs in their place.
			// e.g. in the chain midx3(E, F) -> midx2 (C, D), -> midx(A, B),
			// deleting C from midx3 produces: [F, E, D, midx(A, B)]
			for (int i = packList.Size() - 1; i >= 0; i--) {
				if (!packList.Get(i).PackDescription.HasFileExt(PackExt.MultiPackIndex)) {
					continue;
				}
				DfsPackFileMidx midx = (DfsPackFileMidx)packList.Get(i);
				if (!MidxPackList.ContainsAny(midx.AllCoveredPacks, List.Of<DfsPackFile>(toDelete))) {
					continue;
				}
				List<DfsPackFile> replacement = GetPacksToReplaceMidx(midx, toDelete);
				if (replacement != null) {
					packList.Remove(i);
					if (!replacement.IsEmpty()) {
						packList.AddAll(i, replacement);
					}
				}
			}
			return this;
		}

		/// <summary>
		/// Return the list of packs that replace a midx if we remove a pack
		///
		/// When the pack is removed, any midx covering it (and above in the
		/// chain) is invalid. Each invalid midx is replaced with its covered
		/// packs (excluding the deleted pack)
		/// </summary>
		/// <param name="midx">the midx</param>
		/// <param name="toDelete">the pack to remove</param>
		/// <returns>
		/// the resulting list of packs after removing the pack. It can
		///         be null (nothing to change), empty (replace with nothing,
		///         i.e. delete the midx) or a list of packs
		/// </returns>
		internal List<DfsPackFile> GetPacksToReplaceMidx(DfsPackFileMidx midx, DfsPackFile toDelete) {
			List<DfsPackFile> result = new ArrayList<DfsPackFile>();
			DfsPackFileMidx current = midx;
			while (current != null) {
				if (MidxPackList.ContainsAny(current.CoveredPacks, List.Of<DfsPackFile>(toDelete))) {
					List<DfsPackFile> otherCovered = current.CoveredPacks.Stream().Filter(new PredicateLambda<DfsPackFile>((coveredPack) => !coveredPack.PackDescription.Equals(toDelete.PackDescription))).Collect<ArrayList<DfsPackFile>, object>(Collectors.ToCollection<DfsPackFile, ArrayList<DfsPackFile>>(new SupplierLambda<ArrayList<DfsPackFile>>(() => new ArrayList<DfsPackFile>())));
					Collections.Reverse(otherCovered);
					result.AddAll(otherCovered);
					if (current.MultipackIndexBase != null) {
						result.Add(current.MultipackIndexBase);
					}
					return result;
				}
				// The deleted pack must be in the base of this midx, and it
				// wil invalidate this one. Add all its covered packs to the
				// result.
				List<DfsPackFile> tmp = new ArrayList<DfsPackFile>(current.CoveredPacks);
				Collections.Reverse(tmp);
				result.AddAll(tmp);
				current = current.MultipackIndexBase;
			}
			// We didn't find the pack to delete in this midx chain
			return null;
		}

		/// <summary>Create a new pack list with the modifications</summary>
		/// <returns>a new packlist with the changes applied</returns>
		public MidxPackList Build() {
			return new MidxPackList(packList);
		}
	}

	private static bool ContainsAny(List<DfsPackFile> inMidx, List<DfsPackFile> queryPacks) {
		Set<DfsPackFile> inMidxSet = AsSet<DfsPackFile>(inMidx);
		return queryPacks.Stream().AnyMatch(new PredicateLambda<DfsPackFile>((arg0) => inMidxSet.Contains(arg0)));
	}

	private static TreeSet<T> AsSet<T>(List<T> initialValues) where T : DfsPackFile {
		TreeSet<T> theSet = new TreeSet<T>(PackNameComparator);
		theSet.AddAll(initialValues);
		return theSet;
	}
}
