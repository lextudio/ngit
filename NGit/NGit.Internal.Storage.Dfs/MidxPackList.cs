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

/*
 * Helper class to manipulate a list of packs with (maybe) midxs.
 **/
public sealed class MidxPackList {
	private static readonly Comparator<DfsPackFile> PACK_NAME_COMPARATOR = Comparator.Comparing<DfsPackFile, string>(new FunctionLambda<DfsPackFile, string>((pack) => pack.GetPackDescription().GetPackName()));

	/*
	 * Wrap the packs list into a MidxPackList
	 * <p>
	 * The input list is well-formed, doesn't have duplicated packs/midxs.
	 *
	 * @param packs
	 *            list of packs (regular or tip midxs)
	 * @return a MidxPackList instance
	 */
	public static MidxPackList Create(params DfsPackFile[] packs) {
		return new MidxPackList(Arrays.AsList<DfsPackFile>(packs));
	}

	private readonly List<DfsPackFile> packs;

	private MidxPackList(List<DfsPackFile> packs) {
		this.packs = packs;
	}

	/*
	 * Get all plain packs in the list, either top-level or inside midxs
	 * <p>
	 * Inside midx, the packs are in reverse lookup order. This code restores
	 * their original order. i.e. the list with packs [INSERT, midx(COMPACT-2,
	 * COMPACT-3), midx(GC, COMPACT-1)] becomes [INSERT, COMPACT-3, COMPACT-2,
	 * COMPACT-1, GC].
	 *
	 * @return a list of all "real" packs in this pack list, either top level or
	 *         inside midxs.
	 **/
	public List<DfsPackFile> GetAllPlainPacks() {
		List<DfsPackFile> plainPacks = new ArrayList<DfsPackFile>();
		Queue<DfsPackFile> pending = new ArrayDeque<DfsPackFile>(packs);
		while (!pending.IsEmpty()) {
			DfsPackFile pack = pending.Poll();
			if (pack is DfsPackFileMidx midxPack) {
				// Midx order is the reverse of object lookup order
				ArrayList<DfsPackFile> coveredPacks = new ArrayList<DfsPackFile>(midxPack.GetCoveredPacks());
				Collections.Reverse(coveredPacks);
				plainPacks.AddAll(coveredPacks);
				if (midxPack.GetMultipackIndexBase() != null) {
					pending.Add(midxPack.GetMultipackIndexBase());
				}
			}
			else {
				plainPacks.Add(pack);
			}
		}
		return plainPacks;
	}

	/*
	 * Get all midx in the list, either top-level or inside other midxs
	 *
	 * @return a list of all midxs in thist list, either top level or nested
	 *         inside other midxs.
	 **/
	public List<DfsPackFileMidx> GetAllMidxPacks() {
		List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.GetPackDescription().HasFileExt(PackExt.MULTI_PACK_INDEX))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
		List<DfsPackFileMidx> midxPacks = new ArrayList<DfsPackFileMidx>();
		Queue<DfsPackFileMidx> pending = new ArrayDeque<DfsPackFileMidx>(topLevelMidxs);
		while (!pending.IsEmpty()) {
			DfsPackFileMidx midx = pending.Poll();
			midxPacks.Add(midx);
			if (midx.GetMultipackIndexBase() != null) {
				pending.Add(midx.GetMultipackIndexBase());
			}
		}
		return midxPacks;
	}

	/*
	 * Alias for {@link #findAllCoveringMidxs(List)}, as convenience for tests
	 *
	 * @param pack
	 *            a single pack
	 * @return all the midxs that include (directly or indirectly) the pack
	 */
	internal Set<DfsPackFileMidx> FindAllCoveringMidxs(params DfsPackFile[] pack) {
		return FindAllCoveringMidxs(Arrays.AsList<DfsPackFile>(pack));
	}

	/*
	 * Return all the midxs that cover (directoy or indirectly) a set of packs
	 * <p>
	 * In a chain like midx3(p6, p5) -> midx2(p4, p3) -> midx1(p2, p1), if we
	 * check for p3, midx3 and midx2 are covering it and midx1 is not.
	 *
	 * @param queryPacks
	 *            subset of packs we are checking for coverage
	 * @return set of midxs from the packlist that should also be removed
	 */
	public Set<DfsPackFileMidx> FindAllCoveringMidxs(List<DfsPackFile> queryPacks) {
		if (queryPacks.IsEmpty()) {
			return Collections.EmptySet<DfsPackFileMidx>();
		}
		List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.GetPackDescription().HasFileExt(PackExt.MULTI_PACK_INDEX))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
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
				if (ContainsAny(current.GetCoveredPacks(), queryPacks)) {
					// Anything above in the chain is also covering this pack
					impactedMidxs.AddAll(visitedMidxs);
					// Reset the list and keep going, maybe something
					// deeper in the chain is also affected
					visitedMidxs.Clear();
				}
				current = current.GetMultipackIndexBase();
			}
			visitedMidxs.Clear();
		}
		return impactedMidxs;
	}

	/*
	 * Return the top midx of the chain in the repo
	 *
	 * <p>
	 * In the unlikely case of multiple unconnected midxs, take the most recent.
	 *
	 * @return top midx
	 */
	public DfsPackFileMidx GetTopMidxPack() {
		List<DfsPackFileMidx> topLevelMidxs = packs.Stream().Filter(new PredicateLambda<DfsPackFile>((p) => p.GetPackDescription().HasFileExt(PackExt.MULTI_PACK_INDEX))).Map<DfsPackFileMidx>(new FunctionLambda<DfsPackFile, DfsPackFileMidx>((p) => (DfsPackFileMidx)p)).ToList();
		if (topLevelMidxs.IsEmpty()) {
			return null;
		}
		if (topLevelMidxs.Size() == 1) {
			return topLevelMidxs.Get(0);
		}
		Optional<DfsPackFileMidx> newest = topLevelMidxs.Stream().Max(Comparator.ComparingLong<DfsPackFileMidx>(new ToLongFunctionLambda<DfsPackFileMidx>((p) => p.GetPackDescription().GetLastModified())));
		return newest.OrElse(null);
	}

	/*
	 * Return all the plain packs not covered by this midx or its parents.
	 *
	 * @param midx
	 *            a multipack index. Null midx returns all packs in db.
	 * @return all the packs in the db that are not covered by this midx or its
	 *         parents.
	 */
	public List<DfsPackFile> GetPlainPacksNotCoveredBy(DfsPackFileMidx midx) {
		if (midx == null) {
			return GetAllPlainPacks();
		}
		TreeSet<DfsPackFile> covered = AsSet<DfsPackFile>(midx.GetAllCoveredPacks());
		// We cannot just take "all packs that are not midx" from the list
		// because this midx could be the middle in a chain.
		return GetAllPlainPacks().Stream().Filter(new PredicateLambda<DfsPackFile>((p) => !covered.Contains(p))).ToList();
	}

	/*
	 * Get a builder to add/remove packs from the list
	 *
	 * @return the builder
	 */
	public MidxPackList.Builder Edit() {
		return new MidxPackList.Builder(packs);
	}

	/*
	 * Builder to mutate the list of packs.
	 *
	 * It removes midxs from the list as packs are removed, to maintain a valid
	 * view of the packlist
	 */
	public sealed class Builder {
		internal readonly List<DfsPackFile> packList;

		internal Builder(List<DfsPackFile> packs) {
			this.packList = new ArrayList<DfsPackFile>(packs);
		}

		/*
		 * Add pack to the packlist
		 *
		 * @param toAdd
		 *            pack to add
		 * @return this builder
		 */
		public MidxPackList.Builder Add(DfsPackFile toAdd) {
			packList.Add(toAdd);
			return this;
		}

		/*
		 * Delete the pack from the pack list
		 *
		 * Including any midx covering it directly or indirectly
		 *
		 * @param toDelete
		 *            a pack to remove from the list
		 * @return this builder
		 */
		public MidxPackList.Builder Delete(DfsPackFile toDelete) {
			// Check first top-level packs. In compact these are the most
			// common packages being replaced.
			DfsPackDescription toDeleteDesc = toDelete.GetPackDescription();
			for (int i = 0; i < packList.Size(); i++) {
				if (packList.Get(i).GetPackDescription().Equals(toDeleteDesc)) {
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
				if (!packList.Get(i).GetPackDescription().HasFileExt(PackExt.MULTI_PACK_INDEX)) {
					continue;
				}
				DfsPackFileMidx midx = (DfsPackFileMidx)packList.Get(i);
				if (!MidxPackList.ContainsAny(midx.GetAllCoveredPacks(), List.Of<DfsPackFile>(toDelete))) {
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

		/*
		 * Return the list of packs that replace a midx if we remove a pack
		 *
		 * When the pack is removed, any midx covering it (and above in the
		 * chain) is invalid. Each invalid midx is replaced with its covered
		 * packs (excluding the deleted pack)
		 *
		 * @param midx
		 *            the midx
		 * @param toDelete
		 *            the pack to remove
		 * @return the resulting list of packs after removing the pack. It can
		 *         be null (nothing to change), empty (replace with nothing,
		 *         i.e. delete the midx) or a list of packs
		 */
		internal List<DfsPackFile> GetPacksToReplaceMidx(DfsPackFileMidx midx, DfsPackFile toDelete) {
			List<DfsPackFile> result = new ArrayList<DfsPackFile>();
			DfsPackFileMidx current = midx;
			while (current != null) {
				if (MidxPackList.ContainsAny(current.GetCoveredPacks(), List.Of<DfsPackFile>(toDelete))) {
					List<DfsPackFile> otherCovered = current.GetCoveredPacks().Stream().Filter(new PredicateLambda<DfsPackFile>((coveredPack) => !coveredPack.GetPackDescription().Equals(toDelete.GetPackDescription()))).Collect<ArrayList<DfsPackFile>, object>(Collectors.ToCollection<DfsPackFile, ArrayList<DfsPackFile>>(new SupplierLambda<ArrayList<DfsPackFile>>(() => new ArrayList<DfsPackFile>())));
					Collections.Reverse(otherCovered);
					result.AddAll(otherCovered);
					if (current.GetMultipackIndexBase() != null) {
						result.Add(current.GetMultipackIndexBase());
					}
					return result;
				}
				// The deleted pack must be in the base of this midx, and it
				// wil invalidate this one. Add all its covered packs to the
				// result.
				List<DfsPackFile> tmp = new ArrayList<DfsPackFile>(current.GetCoveredPacks());
				Collections.Reverse(tmp);
				result.AddAll(tmp);
				current = current.GetMultipackIndexBase();
			}
			// We didn't find the pack to delete in this midx chain
			return null;
		}

		/*
		 * Create a new pack list with the modifications
		 *
		 * @return a new packlist with the changes applied
		 */
		public MidxPackList Build() {
			return new MidxPackList(packList);
		}
	}

	private static bool ContainsAny(List<DfsPackFile> inMidx, List<DfsPackFile> queryPacks) {
		Set<DfsPackFile> inMidxSet = AsSet<DfsPackFile>(inMidx);
		return queryPacks.Stream().AnyMatch(new PredicateLambda<DfsPackFile>((arg0) => inMidxSet.Contains(arg0)));
	}

	private static TreeSet<T> AsSet<T>(List<T> initialValues) where T : DfsPackFile {
		TreeSet<T> theSet = new TreeSet<T>(PACK_NAME_COMPARATOR);
		theSet.AddAll(initialValues);
		return theSet;
	}
}
