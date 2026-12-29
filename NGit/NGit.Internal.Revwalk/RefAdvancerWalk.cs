/*
 * Copyright (C) 2026, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Walk from some commits and find where to they enter a pack
 */
public class RefAdvancerWalk {
	private readonly Repository db;

	private readonly RefAdvancerWalk.InPackPredicate includeP;

	/*
	 * True when the commit is in the target set
	 */
	public interface InPackPredicate {
		/*
		 * Check if the commit belongs to the "pack" (target set of objects)
		 *
		 * @param c
		 *            a commit
		 * @return true if the commit is in the set
		 * @throws IOException
		 *             an error reading data
		 */
		bool Test(RevCommit c);
	}

	public sealed class InPackPredicateLambda(System.Func<RevCommit, bool> body) : InPackPredicate {
		public bool Test(RevCommit a0) {
			return body(a0);
		}
	}

	/*
	 * Constructor
	 *
	 * @param db
	 *            a repository
	 * @param include
	 *            predicate telling if a commit in the target set
	 */
	public RefAdvancerWalk(Repository db, RefAdvancerWalk.InPackPredicate include) {
		this.db = db;
		this.includeP = include;
	}

	private RevWalk CreateRevWalk() {
		RevWalk rw = new RevWalk(db);
		rw.Sort(RevSort.COMMIT_TIME_DESC);
		rw.SetRevFilter(new RefAdvancerWalk.FirstInPack(includeP));
		return rw;
	}

	/*
	 * Advance the tips to their first commit inside the pack
	 *
	 * @param allTips
	 *            tips of interesting refs
	 * @return first commit(s) where the tips enter the pack. A tips may
	 *         translate into 0 commits (it doesn't enter the pack in its
	 *         history), 1 commit (a linear history) or n commits (merges lead
	 *         to multiple histories into the pack). A tip already inside the
	 *         pack is returned as it is.
	 * @throws IOException
	 *             error browsing history
	 */
	public virtual Set<RevCommit> Advance(List<ObjectId> allTips) {
		Set<RevCommit> tipsInMidx = new HashSet<RevCommit>(allTips.Size());
		using (RevWalk rw = CreateRevWalk())
		{
			foreach (ObjectId tip in allTips) {
				RevObject tipObject = rw.ParseAny(tip);
				if (!(tipObject is RevCommit tipCommit)) {
					continue;
				}
				rw.MarkStart(tipCommit);
				RevCommit inPack;
				while ((inPack = rw.Next()) != null) {
					tipsInMidx.Add(inPack);
				}
			}
		}
		return tipsInMidx;
	}

	internal class FirstInPack : RevFilter {
		internal readonly RefAdvancerWalk.InPackPredicate isInPack;

		internal FirstInPack(RefAdvancerWalk.InPackPredicate isInPack) {
			this.isInPack = isInPack;
		}

		public override bool Include(RevWalk walker, RevCommit cmit) {
			if (!isInPack.Test(cmit)) {
				return false;
			}
			foreach (RevCommit p in cmit.GetParents()) {
				walker.MarkUninteresting(p);
			}
			return true;
		}

		public override RevFilter Clone() {
			return this;
		}
	}
}
