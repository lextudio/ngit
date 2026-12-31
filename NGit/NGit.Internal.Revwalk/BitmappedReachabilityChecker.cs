/*
 * Copyright (C) 2019, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using IReachabilityChecker = NGit.Revwalk.IReachabilityChecker;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Checks the reachability using bitmaps.</summary>
public class BitmappedReachabilityChecker : IReachabilityChecker {
	private readonly RevWalk walk;

	/// <param name="walk">
	/// walk on the repository to get or create the bitmaps for the
	///            commits. It must have bitmaps.
	/// </param>
	/// <exception cref="System.IO.IOException">if the index or the object reader cannot be opened.</exception>
	/// <remarks>
	/// Throws <c>AssertionError</c> runtime exception if walk is over a repository without
	///             bitmaps
	/// </remarks>
	public BitmappedReachabilityChecker(RevWalk walk) {
		this.walk = walk;
		if (walk.ObjectReader.BitmapIndex == null) {
			throw new AssertionError("Trying to use bitmapped reachability check " + "on a repository without bitmaps");
			//$NON-NLS-1$
		}
	}

	/// <summary>Check all targets are reachable from the starters.</summary>
	/// <remarks>
	/// In this implementation, it is recommended to put the most popular
	/// starters (e.g. refs/heads tips) at the beginning.
	/// </remarks>
	public virtual Optional<RevCommit> AreAllReachable(Collection<RevCommit> targets, Stream<RevCommit> starters) {
		List<RevCommit> remainingTargets = new ArrayList<RevCommit>(targets);
		walk.Reset();
		walk.Sort(RevSort.Topo);
		// Filter emits only commits that are unreachable from previously
		// visited commits. Internally it keeps a bitmap of everything
		// reachable so far, which we use to discard reachable targets.
		IBitmapIndex repoBitmaps = walk.ObjectReader.BitmapIndex;
		BitmappedReachabilityChecker.ReachedFilter reachedFilter = new BitmappedReachabilityChecker.ReachedFilter(repoBitmaps);
		walk.RevFilter = reachedFilter;
		Iterator<RevCommit> startersIter = starters.Iterator();
		while (startersIter.HasNext()) {
			walk.MarkStart(startersIter.Next());
			while (walk.Next() != null) {
				remainingTargets.RemoveIf(new PredicateLambda<RevCommit>((arg0) => reachedFilter.IsReachable(arg0)));
				if (remainingTargets.IsEmpty()) {
					return Optional.Empty<RevCommit>();
				}
			}
			walk.Reset();
		}
		return Optional.Of<RevCommit>(remainingTargets.Get(0));
	}

	/// <summary>
	/// This filter emits commits that were not bitmap-reachable from anything
	/// visited before. Or in other words, commits that add something (themselves
	/// or their bitmap) to the "reached" bitmap.
	///
	/// Current progress can be queried via <c>isReachable(RevCommit)</c>.
	/// </summary>
	internal class ReachedFilter : RevFilter {
		internal readonly IBitmapIndex repoBitmaps;

		internal readonly IBitmapIndex.IBitmapBuilder reached;

		/// <summary>Create a filter that emits only previously unreachable commits.</summary>
		/// <param name="repoBitmaps">bitmap index of the repo</param>
		public ReachedFilter(IBitmapIndex repoBitmaps) {
			this.repoBitmaps = repoBitmaps;
			this.reached = repoBitmaps.NewBitmapBuilder();
		}

		public sealed override bool Include(RevWalk walker, RevCommit cmit) {
			IBitmapIndex.IBitmap commitBitmap;
			if (reached.Contains(cmit)) {
				// already seen or included
				DontFollow(cmit);
				return false;
			}
			if ((commitBitmap = repoBitmaps.GetBitmap(cmit)) != null) {
				reached.Or(commitBitmap);
				// Emit the commit because there are new contents in the bitmap
				// but don't follow parents (they are already in the bitmap)
				DontFollow(cmit);
				return true;
			}
			// No bitmaps, keep going
			reached.AddObject(cmit, Constants.ObjCommit);
			return true;
		}

		internal static void DontFollow(RevCommit cmit) {
			foreach (RevCommit p in cmit.Parents) {
				p.Add(RevFlag.Seen);
			}
		}

		public sealed override RevFilter Clone() {
			throw new System.NotSupportedException();
		}

		public sealed override bool RequiresCommitBody() {
			return false;
		}

		internal virtual bool IsReachable(RevCommit commit) {
			return reached.Contains(commit);
		}
	}
}
