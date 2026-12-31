/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;
using CacheRegion = NGit.Blame.Cache.CacheRegion;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Translates an unblamed region into one or more blamed regions, using the
/// fully blamed data from cache.
/// </summary>
/// <remarks>
/// Blamed and unblamed regions are not symmetrical: An unblamed region is just a
/// range of lines over the file. A blamed region is a Candidate (with the commit
/// info) with a region inside (the range blamed).
/// </remarks>
internal class BlameRegionMerger {
	private readonly Repository repo;

	private readonly List<CacheRegion> cachedRegions;

	private readonly RevWalk rw;

	private readonly Set<ObjectId> ignoreIds;

	internal BlameRegionMerger(Repository repo, RevWalk rw, List<CacheRegion> cachedRegions) : this(repo, rw, cachedRegions, Collections.EmptySet<ObjectId>()) {
	}

	internal BlameRegionMerger(Repository repo, RevWalk rw, List<CacheRegion> cachedRegions, Set<ObjectId> ignoreIds) {
		this.repo = repo;
		List<CacheRegion> sorted = new ArrayList<CacheRegion>(cachedRegions);
		Collections.Sort<CacheRegion>(sorted);
		this.cachedRegions = sorted;
		this.rw = rw;
		this.ignoreIds = ignoreIds != null ? ignoreIds : Collections.EmptySet<ObjectId>();
	}

	/// <summary>
	/// Return one or more candidates blaming the regions of the "unblamed"
	/// incoming candidate that are not in <c>ignoreIds</c>, updating
	/// <c>candidate.regionList</c> to hold only any remaining regions whose
	/// cached source commits are in <c>ignoreIds</c>.
	/// </summary>
	/// <param name="candidate">a candidate with a list of unblamed regions</param>
	/// <returns>
	/// A linked list of Candidates with their blamed regions, null if
	///         there was any error or no regions could be resolved from cache.
	/// </returns>
	internal virtual Candidate MergeCandidate(Candidate candidate) {
		List<Candidate> newCandidates = new ArrayList<Candidate>();
		Region remainingHead = null;
		Region remainingTail = null;
		Region r = candidate.regionList;
		while (r != null) {
			List<Region> unblamed = new ArrayList<Region>();
			try {
				newCandidates.AddAll(MergeOneRegion(r, unblamed));
			}
			catch (System.IO.IOException e) {
				return null;
			}
			foreach (Region u in unblamed) {
				if (remainingTail == null) {
					remainingHead = u;
				}
				else {
					remainingTail.next = u;
				}
				remainingTail = u;
			}
			r = r.next;
		}
		if (newCandidates.IsEmpty()) {
			return null;
		}
		candidate.regionList = remainingHead;
		return AsLinkedCandidate(newCandidates);
	}

	// Visible for testing
	internal virtual List<Candidate> MergeOneRegion(Region region) {
		return MergeOneRegion(region, new ArrayList<Region>());
	}

	private List<Candidate> MergeOneRegion(Region region, List<Region> unblamedOut) {
		List<CacheRegion> overlaps = FindOverlaps(region);
		if (overlaps.IsEmpty()) {
			throw new System.IO.IOException(JGitText.Get().blameRegionCoverAllLines);
		}
		/*
		 * Cached regions cover the whole file. We find first which ones overlap
		 * with our unblamed region. Then we take the overlapping portions with
		 * the corresponding blame.
		 */
		List<Candidate> candidates = new ArrayList<Candidate>();
		foreach (CacheRegion overlap in overlaps) {
			Region blamedRegions = IntersectRegions(region, overlap);
			if (ignoreIds.Contains(overlap.SourceCommit)) {
				unblamedOut.Add(blamedRegions);
				continue;
			}
			Candidate c = new Candidate(repo, Parse(overlap.SourceCommit), PathFilter.Create(overlap.SourcePath));
			c.regionList = blamedRegions;
			candidates.Add(c);
		}
		return candidates;
	}

	// Visible for testing
	internal virtual List<CacheRegion> FindOverlaps(Region unblamed) {
		int unblamedStart = unblamed.sourceStart;
		int unblamedEnd = unblamedStart + unblamed.length;
		List<CacheRegion> overlapping = new ArrayList<CacheRegion>();
		foreach (CacheRegion blamed in cachedRegions) {
			// End is not included
			if (blamed.End <= unblamedStart) {
				// Blamed region is completely before
				continue;
			}
			if (blamed.Start >= unblamedEnd) {
				// Blamed region is completely after
				// Blamed regions are sorted by start position, nothing will
				// match anymore
				break;
			}
			overlapping.Add(blamed);
		}
		return overlapping;
	}

	// Visible for testing
	/// <summary>
	/// Calculate the intersection between a Region and a CacheRegion, adjusting
	/// the start if needed.
	/// </summary>
	/// <param name="unblamed">a region from the blame generator</param>
	/// <param name="cached">a cached region</param>
	/// <returns>a new region with the intersection.</returns>
	/// <remarks>
	/// This should be called only if there is an overlap (filtering the cached
	/// regions with <c>findOverlaps(Region)</c>), otherwise the result is
	/// meaningless.
	/// </remarks>
	internal static Region IntersectRegions(Region unblamed, CacheRegion cached) {
		int blamedStart = JavaMath.Max(cached.Start, unblamed.sourceStart);
		int blamedEnd = JavaMath.Min(cached.End, unblamed.sourceStart + unblamed.length);
		int length = blamedEnd - blamedStart;
		// result start and source start should move together
		int blameStartDelta = blamedStart - unblamed.sourceStart;
		return new Region(unblamed.resultStart + blameStartDelta, blamedStart, length);
	}

	// Tests can override this, so they don't need a real repo, commit and walk
	protected internal virtual RevCommit Parse(ObjectId oid) {
		return rw.ParseCommit(oid);
	}

	private static Candidate AsLinkedCandidate(List<Candidate> c) {
		Candidate head = c.Get(0);
		Candidate tail = head;
		for (int i = 1; i < c.Size(); i++) {
			tail.queueNext = c.Get(i);
			tail = tail.queueNext;
		}
		return head;
	}
}
