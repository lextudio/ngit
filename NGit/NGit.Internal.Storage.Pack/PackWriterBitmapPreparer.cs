/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AddUnseenToBitmapFilter = NGit.Internal.Revwalk.AddUnseenToBitmapFilter;
using AnyObjectId = NGit.AnyObjectId;
using BitmapIndexImpl = NGit.Internal.Storage.File.BitmapIndexImpl;
using BitmapWalker = NGit.Revwalk.BitmapWalker;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using IPackBitmapIndex = NGit.Internal.Storage.File.IPackBitmapIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;
using PackBitmapIndexRemapper = NGit.Internal.Storage.File.PackBitmapIndexRemapper;
using PackConfig = NGit.Storage.Pack.PackConfig;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// Helper class for the <see cref="PackWriter"/> to select commits for which to build
/// pack index bitmaps.
/// </summary>
internal class PackWriterBitmapPreparer {
	[Sharpen.JavaName("DAY_IN_SECONDS")] private const int DayInSeconds = 24 * 60 * 60;

	[Sharpen.JavaName("DISTANCE_THRESHOLD")] private const int DistanceThreshold = 2000;

	[Sharpen.JavaName("ORDER_BY_REVERSE_TIMESTAMP")] private static readonly Comparator<RevCommit> OrderByReverseTimestamp = new ComparatorLambda<RevCommit>((a, b) => Integer.Signum(b.CommitTime - a.CommitTime));

	private readonly ObjectReader reader;

	private readonly IProgressMonitor pm;

	private readonly Set<ObjectId> want;

	private readonly PackBitmapIndexBuilder writeBitmaps;

	private readonly BitmapIndexImpl commitBitmapIndex;

	private readonly PackBitmapIndexRemapper bitmapRemapper;

	private readonly BitmapIndexImpl bitmapIndex;

	private readonly int contiguousCommitCount;

	private readonly int recentCommitCount;

	private readonly int recentCommitSpan;

	private readonly int distantCommitSpan;

	private readonly int excessiveBranchCount;

	private readonly int excessiveBranchTipCount;

	private readonly long inactiveBranchTimestamp;

	internal PackWriterBitmapPreparer(ObjectReader reader, PackBitmapIndexBuilder writeBitmaps, IProgressMonitor pm, Set<ObjectId> want, PackConfig config) {
		this.reader = reader;
		this.writeBitmaps = writeBitmaps;
		this.pm = pm;
		this.want = want;
		this.commitBitmapIndex = new BitmapIndexImpl(writeBitmaps);
		this.bitmapRemapper = PackBitmapIndexRemapper.NewPackBitmapIndex(reader.BitmapIndex, writeBitmaps);
		this.bitmapIndex = new BitmapIndexImpl(bitmapRemapper);
		this.contiguousCommitCount = config.BitmapContiguousCommitCount;
		this.recentCommitCount = config.BitmapRecentCommitCount;
		this.recentCommitSpan = config.BitmapRecentCommitSpan;
		this.distantCommitSpan = config.BitmapDistantCommitSpan;
		this.excessiveBranchCount = config.BitmapExcessiveBranchCount;
		this.excessiveBranchTipCount = JavaMath.Max(excessiveBranchCount, config.BitmapExcessiveBranchTipCount);
		Instant now = SystemReader.GetInstance().Now();
		long ageInSeconds = (long)config.BitmapInactiveBranchAgeInDays * DayInSeconds;
		this.inactiveBranchTimestamp = now.GetEpochSecond() - ageInSeconds;
	}

	/// <summary>Returns the commit objects for which bitmap indices should be built.</summary>
	/// <param name="expectedCommitCount">count of commits in the pack</param>
	/// <param name="excludeFromBitmapSelection">commits that should be excluded from bitmap selection</param>
	/// <returns>commit objects for which bitmap indices should be built</returns>
	/// <exception cref="IncorrectObjectTypeException">if any of the processed objects is not a commit</exception>
	/// <exception cref="System.IO.IOException">on errors reading pack or index files</exception>
	/// <exception cref="MissingObjectException">if an expected object is missing</exception>
	internal virtual Collection<BitmapCommit> SelectCommits<T0_>(int expectedCommitCount, Set<T0_> excludeFromBitmapSelection) where T0_ : ObjectId {
		/*
		 * Thinking of bitmap indices as a cache, if we find bitmaps at or at a
		 * close ancestor to 'old' and 'new' when calculating old..new, then all
		 * objects can be calculated with minimal graph walking. A distribution
		 * that favors creating bitmaps for the most recent commits maximizes
		 * the cache hits for clients that are close to HEAD, which is the
		 * majority of calculations performed.
		 */
		using (RevWalk rw = new RevWalk(reader))
		using (RevWalk rw2 = new RevWalk(reader))
		{
			pm.BeginTask(JGitText.Get().selectingCommits, IProgressMonitor.Unknown);
			rw.RetainBody = false;
			PackWriterBitmapPreparer.CommitSelectionHelper selectionHelper = CaptureOldAndNewCommits(rw, expectedCommitCount, excludeFromBitmapSelection);
			pm.EndTask();
			// Add reused bitmaps from the previous GC pack's bitmap indices.
			// Currently they are always fully reused, even if their spans don't
			// match this run's PackConfig values.
			int newCommits = selectionHelper.CommitCount;
			global::NGit.Util.BlockList<BitmapCommit> selections = new global::NGit.Util.BlockList<BitmapCommit>(selectionHelper.reusedCommits.Size() + newCommits / recentCommitSpan + 1);
			foreach (BitmapCommit reuse in selectionHelper.reusedCommits) {
				selections.Add(reuse);
			}
			if (newCommits == 0) {
				foreach (AnyObjectId id in selectionHelper.newWants) {
					selections.Add(new BitmapCommit(id, false, 0));
				}
				return selections;
			}
			pm.BeginTask(JGitText.Get().selectingCommits, newCommits);
			int totalWants = want.Size();
			IBitmapIndex.IBitmapBuilder seen = commitBitmapIndex.NewBitmapBuilder();
			seen.Or(selectionHelper.reusedCommitsBitmap);
			rw2.RetainBody = false;
			rw2.RevFilter = new PackWriterBitmapPreparer.NotInBitmapFilter(seen);
			int newWantsCount = selectionHelper.newWantsByNewest.Size();
			int maxBranches = JavaMath.Min(excessiveBranchTipCount, newWantsCount);
			Set<RevCommit> excessiveBranches = new HashSet<RevCommit>(selectionHelper.newWantsByNewest.SubList(maxBranches, newWantsCount));
			// For each branch, do a revwalk to enumerate its commits. Exclude
			// both reused commits and any commits seen in a previous branch.
			// Then iterate through all new commits from oldest to newest,
			// selecting well-spaced commits in this branch.
			foreach (RevCommit rc in selectionHelper.newWantsByNewest.SubList(0, maxBranches)) {
				IBitmapIndex.IBitmapBuilder tipBitmap = commitBitmapIndex.NewBitmapBuilder();
				rw2.MarkStart((RevCommit)rw2.Peel(rw2.ParseAny(rc)));
				RevCommit rc2;
				while ((rc2 = rw2.Next()) != null) {
					tipBitmap.AddObject(rc2, Constants.ObjCommit);
				}
				int cardinality = tipBitmap.Cardinality();
				seen.Or(tipBitmap);
				// Within this branch, keep ordered lists of commits
				// representing chains in its history, where each chain is a
				// "sub-branch". Ordering commits by these chains makes for
				// fewer differences between consecutive selected commits, which
				// in turn provides better compression/on the run-length
				// encoding of the XORs between them.
				List<List<BitmapCommit>> chains = new ArrayList<List<BitmapCommit>>();
				// Mark the current branch as inactive if its tip commit isn't
				// recent and there are an excessive number of branches, to
				// prevent memory bloat of computing too many bitmaps for stale
				// branches.
				bool isActiveBranch = true;
				if (totalWants > excessiveBranchCount && !IsRecentCommit(rc)) {
					isActiveBranch = false;
				}
				// Insert bitmaps at the offsets suggested by the
				// nextSelectionDistance() heuristic. Only reuse bitmaps created
				// for more distant commits.
				int index = -1;
				int nextIn = NextSpan(cardinality);
				int nextFlg = nextIn == distantCommitSpan ? IPackBitmapIndex.FlagReuse : 0;
				// For the current branch, iterate through all commits from
				// oldest to newest.
				foreach (RevCommit c in selectionHelper) {
					// Optimization: if we have found all the commits for this
					// branch, stop searching
					int distanceFromTip = cardinality - index - 1;
					if (distanceFromTip == 0) {
						break;
					}
					// Ignore commits that are not in this branch
					if (!tipBitmap.Contains(c)) {
						continue;
					}
					index++;
					nextIn--;
					pm.Update(1);
					// Always pick the items in wants, prefer merge commits.
					if (!excessiveBranches.Contains(c) && selectionHelper.newWants.Remove(c)) {
						if (nextIn > 0) {
							nextFlg = 0;
						}
					}
					else {
						bool stillInSpan = nextIn >= 0;
						bool isMergeCommit = c.ParentCount > 1;
						// Force selection if:
						// a) we have exhausted the window looking for merges
						// b) we are in the top commits of an active branch
						// c) we are at a branch tip
						bool mustPick = (nextIn <= -recentCommitSpan) || (isActiveBranch && (distanceFromTip <= contiguousCommitCount)) || (distanceFromTip == 1);
						// most recent commit
						if (!mustPick && (stillInSpan || !isMergeCommit)) {
							continue;
						}
					}
					// This commit is selected.
					// Calculate where to look for the next one.
					int flags = nextFlg;
					int currDist = distanceFromTip;
					nextIn = NextSpan(distanceFromTip);
					nextFlg = nextIn == distantCommitSpan ? IPackBitmapIndex.FlagReuse : 0;
					// Create the commit bitmap for the current commit
					IBitmapIndex.IBitmapBuilder bitmap = commitBitmapIndex.NewBitmapBuilder();
					rw.Reset();
					rw.MarkStart(c);
					rw.RevFilter = new AddUnseenToBitmapFilter(selectionHelper.reusedCommitsBitmap, bitmap);
					while (rw.Next() != null) {
						// The filter adds the reachable commits to bitmap.
					}
					// Sort the commits by independent chains in this branch's
					// history, yielding better compression when building
					// bitmaps.
					List<BitmapCommit> longestAncestorChain = null;
					foreach (List<BitmapCommit> chain in chains) {
						BitmapCommit mostRecentCommit = chain.Get(chain.Size() - 1);
						if (bitmap.Contains(mostRecentCommit)) {
							if (longestAncestorChain == null || longestAncestorChain.Size() < chain.Size()) {
								longestAncestorChain = chain;
							}
						}
					}
					if (longestAncestorChain == null) {
						longestAncestorChain = new ArrayList<BitmapCommit>();
						chains.Add(longestAncestorChain);
					}
					// The commit bc should reuse bitmap walker from its close
					// ancestor. And the bitmap of bc should only be added to
					// PackBitmapIndexBuilder when it's an old enough
					// commit,i.e. distance from tip should be greater than
					// DISTANCE_THRESHOLD, to save memory.
					BitmapCommit bc = BitmapCommit.NewBuilder(c).SetFlags(flags).SetAddToIndex(currDist >= DistanceThreshold).SetReuseWalker(!longestAncestorChain.IsEmpty()).Build();
					longestAncestorChain.Add(bc);
					writeBitmaps.AddBitmap(c, bitmap, 0);
				}
				foreach (List<BitmapCommit> chain in chains) {
					selections.AddAll(chain);
				}
			}
			// Add the remaining peeledWant
			foreach (AnyObjectId remainingWant in selectionHelper.newWants) {
				selections.Add(new BitmapCommit(remainingWant, false, 0));
			}
			writeBitmaps.ResetBitmaps(selections.Size());
			// Remove the temporary commit bitmaps.
			pm.EndTask();
			return selections;
		}
	}

	private bool IsRecentCommit(RevCommit revCommit) {
		return revCommit.CommitTime > inactiveBranchTimestamp;
	}

	/// <summary>A RevFilter that excludes the commits named in a bitmap from the walk.</summary>
	/// <remarks>
	/// If a commit is in <c>bitmap</c> then that commit is not emitted by the
	/// walk and its parents are marked as SEEN so the walk can skip them.  The
	/// bitmaps passed in have the property that the parents of any commit in
	/// <c>bitmap</c> are also in <c>bitmap</c>, so marking the parents as
	/// SEEN speeds up the RevWalk by saving it from walking down blind alleys
	/// and does not change the commits emitted.
	/// </remarks>
	internal class NotInBitmapFilter : RevFilter {
		internal readonly IBitmapIndex.IBitmapBuilder bitmap;

		internal NotInBitmapFilter(IBitmapIndex.IBitmapBuilder bitmap) {
			this.bitmap = bitmap;
		}

		public sealed override bool Include(RevWalk rw, RevCommit c) {
			if (!bitmap.Contains(c)) {
				return true;
			}
			foreach (RevCommit p in c.Parents) {
				p.Add(RevFlag.Seen);
			}
			return false;
		}

		public sealed override PackWriterBitmapPreparer.NotInBitmapFilter Clone() {
			throw new System.NotSupportedException();
		}

		public sealed override bool RequiresCommitBody() {
			return false;
		}
	}

	/// <summary>
	/// Records which of the <c>wants</c> can be found in the previous GC pack's
	/// bitmap indices and which are new.
	/// </summary>
	/// <param name="rw">a <see cref="RevWalk"/> to find reachable objects in this repository</param>
	/// <param name="expectedCommitCount">
	/// expected count of commits. The actual count may be less due to
	///            unreachable garbage.
	/// </param>
	/// <param name="excludeFromBitmapSelection">commits that should be excluded from bitmap selection</param>
	/// <returns>
	/// a <c>CommitSelectionHelper</c> capturing which commits are
	///         covered by a previous pack's bitmaps and which new commits need
	///         bitmap coverage
	/// </returns>
	/// <exception cref="IncorrectObjectTypeException">if any of the processed objects is not a commit</exception>
	/// <exception cref="System.IO.IOException">on errors reading pack or index files</exception>
	/// <exception cref="MissingObjectException">if an expected object is missing</exception>
	private PackWriterBitmapPreparer.CommitSelectionHelper CaptureOldAndNewCommits<T0_>(RevWalk rw, int expectedCommitCount, Set<T0_> excludeFromBitmapSelection) where T0_ : ObjectId {
		// Track bitmaps and commits from the previous GC pack bitmap indices.
		IBitmapIndex.IBitmapBuilder reuse = commitBitmapIndex.NewBitmapBuilder();
		List<BitmapCommit> reuseCommits = new ArrayList<BitmapCommit>();
		foreach (PackBitmapIndexRemapper.Entry entry in bitmapRemapper) {
			// More recent commits did not have the reuse flag set, so skip them
			if ((entry.Flags & IPackBitmapIndex.FlagReuse) != IPackBitmapIndex.FlagReuse) {
				continue;
			}
			RevObject ro = rw.Peel(rw.ParseAny(entry));
			if (!(ro is RevCommit)) {
				continue;
			}
			RevCommit rc = (RevCommit)ro;
			reuseCommits.Add(new BitmapCommit(rc, false, entry.Flags));
			if (!reuse.Contains(rc)) {
				EWAHCompressedBitmap bitmap = bitmapRemapper.OfObjectType(bitmapRemapper.GetBitmap(rc), Constants.ObjCommit);
				reuse.Or(new BitmapIndexImpl.CompressedBitmap(bitmap, commitBitmapIndex));
			}
		}
		// Add branch tips that are not represented in a previous pack's bitmap
		// indices. Set up a RevWalk to find new commits not in the old packs.
		List<RevCommit> newWantsByNewest = new ArrayList<RevCommit>(want.Size());
		Set<RevCommit> newWants = new HashSet<RevCommit>(want.Size());
		foreach (AnyObjectId objectId in want) {
			if (excludeFromBitmapSelection.Contains(objectId)) {
				continue;
			}
			RevObject ro = rw.Peel(rw.ParseAny(objectId));
			if (!(ro is RevCommit) || reuse.Contains(ro) || excludeFromBitmapSelection.Contains(ro)) {
				continue;
			}
			RevCommit rc = (RevCommit)ro;
			rw.MarkStart(rc);
			newWants.Add(rc);
			newWantsByNewest.Add(rc);
		}
		// Create a list of commits in reverse order (older to newer) that are
		// not in the previous bitmap indices and are reachable.
		rw.RevFilter = new PackWriterBitmapPreparer.NotInBitmapFilter(reuse);
		RevCommit[] commits = new RevCommit[expectedCommitCount];
		int pos = commits.Length;
		RevCommit rc_1;
		while ((rc_1 = rw.Next()) != null && pos > 0) {
			commits[--pos] = rc_1;
			pm.Update(1);
		}
		// Sort the new wants by reverse commit time.
		Collections.Sort<RevCommit>(newWantsByNewest, OrderByReverseTimestamp);
		return new PackWriterBitmapPreparer.CommitSelectionHelper(Collections.SetOf<ObjectId>(newWants), commits, pos, newWantsByNewest, reuse, reuseCommits);
	}

	/*-
	 * Returns the desired distance to the next bitmap based on the distance
	 * from the tip commit. Only differentiates recent from distant spans,
	 * selectCommits() handles the contiguous commits at the tip for active
	 * or inactive branches.
	 *
	 * A graph of this function looks like this, where
	 * the X axis is the distance from the tip commit and the Y axis is the
	 * bitmap selection distance.
	 *
	 * 5000                ____...
	 *                    /
	 *                  /
	 *                /
	 *              /
	 *  100  _____/
	 *       0  20100  25000
	 *
	 * Linear scaling between 20100 and 25000 prevents spans >100 for distances
	 * <20000 (otherwise, a span of 5000 would be returned for a distance of
	 * 21000, and the range 16000-20000 would have no selections).
	 */
	internal virtual int NextSpan(int distanceFromTip) {
		if (distanceFromTip < 0) {
			throw new System.ArgumentException();
		}
		// Commits more toward the start will have more bitmaps.
		if (distanceFromTip <= recentCommitCount) {
			return recentCommitSpan;
		}
		int next = JavaMath.Min(distanceFromTip - recentCommitCount, distantCommitSpan);
		return JavaMath.Max(next, recentCommitSpan);
	}

	internal virtual BitmapWalker NewBitmapWalker() {
		return new BitmapWalker(new ObjectWalk(reader), bitmapIndex, null);
	}

	/// <summary>
	/// Container for state used in the first phase of selecting commits, which
	/// walks all of the reachable commits via the branch tips that are not
	/// covered by a previous pack's bitmaps (<c>newWants</c>) and stores them
	/// in <c>newCommitsByOldest</c>. <c>newCommitsByOldest</c> is initialized
	/// with an expected size of all commits, but may be smaller if some commits
	/// are unreachable and/or some commits are covered by a previous pack's
	/// bitmaps. <c>commitStartPos</c> will contain a positive offset to either
	/// the root commit or the oldest commit not covered by previous bitmaps.
	/// </summary>
	internal sealed class CommitSelectionHelper : Iterable<RevCommit> {
		internal readonly Set<ObjectId> newWants;

		internal readonly List<RevCommit> newWantsByNewest;

		internal readonly IBitmapIndex.IBitmapBuilder reusedCommitsBitmap;

		internal readonly List<BitmapCommit> reusedCommits;

		internal readonly RevCommit[] newCommitsByOldest;

		internal readonly int newCommitStartPos;

		internal CommitSelectionHelper(Set<ObjectId> newWants, RevCommit[] commitsByOldest, int commitStartPos, List<RevCommit> newWantsByNewest, IBitmapIndex.IBitmapBuilder reusedCommitsBitmap, List<BitmapCommit> reuse) {
			this.newWants = newWants;
			this.newCommitsByOldest = commitsByOldest;
			this.newCommitStartPos = commitStartPos;
			this.newWantsByNewest = newWantsByNewest;
			this.reusedCommitsBitmap = reusedCommitsBitmap;
			this.reusedCommits = reuse;
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<RevCommit> {
			internal Iterator_1(PackWriterBitmapPreparer.CommitSelectionHelper outer_) {
				this.outer_ = outer_;
				Init_();
			}

			internal int pos;

			public bool HasNext() {
				return pos < outer_.newCommitsByOldest.Length;
			}

			public RevCommit Next() {
				return outer_.newCommitsByOldest[pos++];
			}

			public void Remove() {
				throw new System.NotSupportedException();
			}

			private void Init_() {
				pos = outer_.newCommitStartPos;
			}

			internal readonly PackWriterBitmapPreparer.CommitSelectionHelper outer_;
		}

		public global::Sharpen.Iterator<RevCommit> Iterator() {
			// Member variables referenced by this iterator will have synthetic
			// accessors generated for them if they are made private.
			return new Iterator_1(this);
		}

		internal int CommitCount => newCommitsByOldest.Length - newCommitStartPos;
	}
}
