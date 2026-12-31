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

/// <summary>Format a flat list of packs and midxs into a valid list of packs.</summary>
/// <remarks>
/// <para>
/// A valid list of packs is either:
/// </para><list type="bullet">
/// <item><description>A list with midxs and uncovered packs</description></item>
/// <item><description>A list of packs (without any midx)</description></item>
/// </list>
/// </remarks>
public class MidxPackFilter {
	private MidxPackFilter() {
	}

	private static Comparator<DfsPackDescription> midxComparator = Comparator.ComparingLong<DfsPackDescription>(new ToLongFunctionLambda<DfsPackDescription>((a0_) => a0_.LastModified)).ThenComparingLong(new ToLongFunctionLambda<DfsPackDescription>((a0_) => GetTotalCoveredObjects(a0_))).Reversed();

	private static long GetTotalCoveredObjects(DfsPackDescription desc) {
		long objCount = 0;
		DfsPackDescription current = desc;
		while (current != null) {
			objCount += current.ObjectCount;
			current = current.MultiPackIndexBase;
		}
		return objCount;
	}

	/// <summary>Reorganize the flat list of packs removing the midxs</summary>
	/// <param name="packs">
	/// flat list of all packs in the repo, may include midx. Packs
	///            covered by the midx appear also on their own.
	/// </param>
	/// <returns>a list of packs without midxs</returns>
	public static List<DfsPackDescription> SkipMidxs(List<DfsPackDescription> packs) {
		// Covered packs appear also on their own in the list, so we can just
		// take the midx out.
		return packs.Stream().Filter(new PredicateLambda<DfsPackDescription>((desc) => !desc.HasFileExt(PackExt.MULTI_PACK_INDEX))).Collect<List<DfsPackDescription>, object>(Collectors.ToList<DfsPackDescription>());
	}

	/// <summary>Remove from the list any packs covered by midxs.</summary>
	/// <param name="packs">list of packs with maybe some midxs</param>
	/// <returns>
	/// midxs and uncovered packs. All the input packs if no midx. Ignore
	///         midxs with missing covered packs.
	/// </returns>
	/// <remarks>This verifies that all referenced packs by the midxs exist.</remarks>
	public static List<DfsPackDescription> UseMidx(List<DfsPackDescription> packs) {
		List<DfsPackDescription> midxs = packs.Stream().Filter(new PredicateLambda<DfsPackDescription>((desc) => desc.HasFileExt(PackExt.MULTI_PACK_INDEX))).Sorted(midxComparator).ToList();
		if (midxs.IsEmpty()) {
			return packs;
		}
		// All midx in a chain have the same source (e.g. GC, or GC_REST).
		Set<DfsPackDescription> packsSet = new HashSet<DfsPackDescription>(packs);
		Map<DfsObjDatabase.PackSource, List<DfsPackDescription>> midxsBySource = midxs.Stream().Collect<Map<DfsObjDatabase.PackSource, List<DfsPackDescription>>, object>(Collectors.GroupingBy<DfsPackDescription, DfsObjDatabase.PackSource>(new FunctionLambda<DfsPackDescription, DfsObjDatabase.PackSource>((a0_) => a0_.PackSource)));
		Set<DfsPackDescription> bestMidxs = new HashSet<DfsPackDescription>();
		Set<DfsPackDescription> coveredPacksAndMidxs = new HashSet<DfsPackDescription>();
		foreach (List<DfsPackDescription> sourceMidxs in midxsBySource.Values()) {
			Optional<DfsPackDescription> bestMidx = sourceMidxs.Stream().Filter(new PredicateLambda<DfsPackDescription>((midx) => IsValid(midx, packsSet))).FindFirst();
			if (bestMidx.IsPresent()) {
				bestMidxs.Add(bestMidx.Get());
				coveredPacksAndMidxs.AddAll(GetAllCoveredPacks(bestMidx.Get()));
			}
		}
		if (bestMidxs.IsEmpty()) {
			return SkipMidxs(packs);
		}
		// Take the packs covered by the midxs and other midxs themselves out of
		// the list
		return packs.Stream().Filter(new PredicateLambda<DfsPackDescription>((p) => !coveredPacksAndMidxs.Contains(p))).Filter(new PredicateLambda<DfsPackDescription>((p) => !p.HasFileExt(PackExt.MULTI_PACK_INDEX) || bestMidxs.Contains(p))).Collect<ArrayList<DfsPackDescription>, object>(Collectors.ToCollection<DfsPackDescription, ArrayList<DfsPackDescription>>(new SupplierLambda<ArrayList<DfsPackDescription>>(() => new ArrayList<DfsPackDescription>())));
	}

	private static bool IsValid(DfsPackDescription midx, Set<DfsPackDescription> packs) {
		DfsPackDescription tip = midx;
		while (tip != null) {
			if (tip.CoveredPacks.IsEmpty()) {
				return false;
			}
			if (!packs.ContainsAll(tip.CoveredPacks)) {
				return false;
			}
			DfsPackDescription @base = tip.MultiPackIndexBase;
			if (@base != null && !packs.Contains(@base)) {
				return false;
			}
			tip = @base;
		}
		return true;
	}

	private static Set<DfsPackDescription> GetAllCoveredPacks(DfsPackDescription midx) {
		Set<DfsPackDescription> covered = new HashSet<DfsPackDescription>();
		DfsPackDescription current = midx;
		while (current != null) {
			if (!current.CoveredPacks.IsEmpty()) {
				covered.AddAll(current.CoveredPacks);
			}
			DfsPackDescription @base = current.MultiPackIndexBase;
			if (@base != null) {
				covered.Add(@base);
			}
			current = @base;
		}
		return covered;
	}
}
