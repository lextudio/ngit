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

/// <summary>Helper class for calculations over a list of pack descriptions</summary>
public class MidxDescList {
	/// <summary>Wrap the list of pack descriptions into a MidxDescList</summary>
	/// <param name="descs">list of pack descriptions</param>
	/// <returns>amidxDescList instance</returns>
	/// <remarks>The input list is well-formed, doesn't have duplicated packs/midxs.</remarks>
	public static MidxDescList Create(DfsPackDescription[] descs) {
		return new MidxDescList(Arrays.AsList<DfsPackDescription>(descs));
	}

	/// <summary>Wrap the packs list into amidxDescList</summary>
	/// <param name="descs">list of pack descriptions</param>
	/// <returns>amidxDescList instance</returns>
	/// <remarks>The input list is well-formed, doesn't have duplicated packs/midxs.</remarks>
	public static MidxDescList Create(List<DfsPackDescription> descs) {
		return new MidxDescList(descs);
	}

	private readonly List<DfsPackDescription> descs;

	private MidxDescList(List<DfsPackDescription> descs) {
		this.descs = descs;
	}

	/// <summary>Wrapper over <see cref="MidxDescList.FindAllCoveringMidxs"/> for the tests</summary>
	/// <param name="pack">a single pack</param>
	/// <returns>midxs containing the pack</returns>
	public virtual Set<DfsPackDescription> FindAllCoveringMidxs(DfsPackDescription pack) {
		return FindAllCoveringMidxs(List.Of<DfsPackDescription>(pack));
	}

	/// <summary>
	/// Return the union of midxs that cover the query packs (directly or
	/// indirectly).
	/// </summary>
	/// <param name="queryPacks">packs to be modified</param>
	/// <returns>midxs covering any of the query packs</returns>
	/// <remarks>An midx covers itself and its bases.</remarks>
	public virtual Set<DfsPackDescription> FindAllCoveringMidxs(Collection<DfsPackDescription> queryPacks) {
		if (queryPacks.IsEmpty()) {
			return Collections.EmptySet<DfsPackDescription>();
		}
		List<DfsPackDescription> knownMidxs = descs.Stream().Filter(new PredicateLambda<DfsPackDescription>((dsc) => dsc.HasFileExt(PackExt.MULTI_PACK_INDEX))).ToList();
		if (knownMidxs.IsEmpty()) {
			return Collections.EmptySet<DfsPackDescription>();
		}
		// TODO(ifrade): Delete from queryPacks as we find them and stop if we
		// are done
		Set<DfsPackDescription> impactedMidxs = new HashSet<DfsPackDescription>();
		foreach (DfsPackDescription midx in knownMidxs) {
			List<DfsPackDescription> visitedMidxs = new ArrayList<DfsPackDescription>();
			DfsPackDescription current = midx;
			while (current != null) {
				visitedMidxs.Add(current);
				if (queryPacks.Contains(current) || ContainsAny(current.CoveredPacks, queryPacks)) {
					// Anything above in the chain is also covering this pack
					impactedMidxs.AddAll(visitedMidxs);
					// Reset the list and keep going, maybe something
					// deeper in the chain is also affected
					visitedMidxs.Clear();
				}
				current = current.MultiPackIndexBase;
			}
			visitedMidxs.Clear();
		}
		return impactedMidxs;
	}

	private static bool ContainsAny(List<DfsPackDescription> inMidx, Collection<DfsPackDescription> queryPacks) {
		Set<DfsPackDescription> inMidxSet = new HashSet<DfsPackDescription>(inMidx);
		return queryPacks.Stream().AnyMatch(new PredicateLambda<DfsPackDescription>((arg0) => inMidxSet.Contains(arg0)));
	}
}
