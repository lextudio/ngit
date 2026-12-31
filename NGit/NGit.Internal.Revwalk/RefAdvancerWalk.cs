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

/// <summary>Walk from some commits and find where to they enter a pack</summary>
public class RefAdvancerWalk {
	private readonly Repository db;

	private readonly RefAdvancerWalk.IInPackPredicate includeP;

	/// <summary>True when the commit is in the target set</summary>
	[Sharpen.JavaName("InPackPredicate")]
	public interface IInPackPredicate {
		/// <summary>Check if the commit belongs to the "pack" (target set of objects)</summary>
		/// <param name="c">a commit</param>
		/// <returns>true if the commit is in the set</returns>
		/// <exception cref="System.IO.IOException">an error reading data</exception>
		bool Test(RevCommit c);
	}

	public sealed class InPackPredicateLambda(System.Func<RevCommit, bool> body) : IInPackPredicate {
		public bool Test(RevCommit a0) {
			return body(a0);
		}
	}

	/// <summary>Constructor</summary>
	/// <param name="db">a repository</param>
	/// <param name="include">predicate telling if a commit in the target set</param>
	public RefAdvancerWalk(Repository db, RefAdvancerWalk.IInPackPredicate include) {
		this.db = db;
		this.includeP = include;
	}

	private RevWalk CreateRevWalk() {
		RevWalk rw = new RevWalk(db);
		rw.Sort(RevSort.CommitTimeDesc);
		rw.RevFilter = new RefAdvancerWalk.FirstInPack(includeP);
		return rw;
	}

	/// <summary>Advance the tips to their first commit inside the pack</summary>
	/// <param name="allTips">tips of interesting refs</param>
	/// <returns>
	/// first commit(s) where the tips enter the pack. A tips may
	///         translate into 0 commits (it doesn't enter the pack in its
	///         history), 1 commit (a linear history) or n commits (merges lead
	///         to multiple histories into the pack). A tip already inside the
	///         pack is returned as it is.
	/// </returns>
	/// <exception cref="System.IO.IOException">error browsing history</exception>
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
		internal readonly RefAdvancerWalk.IInPackPredicate isInPack;

		internal FirstInPack(RefAdvancerWalk.IInPackPredicate isInPack) {
			this.isInPack = isInPack;
		}

		public override bool Include(RevWalk walker, RevCommit cmit) {
			if (!isInPack.Test(cmit)) {
				return false;
			}
			foreach (RevCommit p in cmit.Parents) {
				walker.MarkUninteresting(p);
			}
			return true;
		}

		public override RevFilter Clone() {
			return this;
		}
	}
}
