/*
 * Copyright (C) 2008-2018, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revplot;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Specialized RevWalk for visualization of a commit graph.
 */
public class PlotWalk : RevWalk {
	private Map<AnyObjectId, Set<Ref>> additionalRefMap;

	private Map<AnyObjectId, Set<Ref>> reverseRefMap;

	private Repository repository;

	public override void DoDispose() {
		base.DoDispose();
		if (reverseRefMap != null) {
			reverseRefMap.Clear();
			reverseRefMap = null;
		}
		if (additionalRefMap != null) {
			additionalRefMap.Clear();
			additionalRefMap = null;
		}
		repository = null;
	}

	/*
	 * Create a new revision walker for a given repository.
	 *
	 * @param repo
	 *            the repository the walker will obtain data from.
	 */
	public PlotWalk(Repository repo) : base(repo) {
		base.Sort(RevSort.TOPO, true);
		additionalRefMap = new HashMap<AnyObjectId, Set<Ref>>();
		repository = repo;
	}

	/*
	 * Add additional refs to the walk
	 *
	 * @param refs
	 *            additional refs
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void AddAdditionalRefs(Iterable<Ref> refs) {
		foreach (Ref @ref in refs) {
			Set<Ref> set = additionalRefMap.Get(@ref.GetObjectId());
			if (set == null) {
				set = Collections.Singleton<Ref>(@ref);
			}
			else {
				set = new HashSet<Ref>(set);
				set.Add(@ref);
			}
			additionalRefMap.Put(@ref.GetObjectId(), set);
		}
	}

	public override void Sort(RevSort s, bool use) {
		if (s == RevSort.TOPO && !use) {
			throw new System.ArgumentException(JGitText.Get().topologicalSortRequired);
		}
		base.Sort(s, use);
	}

	protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
		return new PlotCommit(id, graphPos);
	}

	public override RevCommit Next() {
		PlotCommit pc = (PlotCommit)base.Next();
		if (pc != null) {
			pc.refs = GetRefs(pc);
		}
		return pc;
	}

	private Ref[] GetRefs(AnyObjectId commitId) {
		if (reverseRefMap == null) {
			reverseRefMap = repository.GetAllRefsByPeeledObjectId();
			foreach (Map.Entry<AnyObjectId, Set<Ref>> entry in additionalRefMap.EntrySet()) {
				Set<Ref> set = reverseRefMap.Get(entry.GetKey());
				Set<Ref> additional = entry.GetValue();
				if (set != null) {
					if (additional.Size() == 1) {
						// It's an unmodifiable singleton set...
						additional = new HashSet<Ref>(additional);
					}
					additional.AddAll(set);
				}
				reverseRefMap.Put(entry.GetKey(), additional);
			}
			additionalRefMap.Clear();
			additionalRefMap = null;
		}
		Collection<Ref> list = reverseRefMap.Get(commitId);
		if (list == null) {
			return PlotCommit.NO_REFS;
		}
		Ref[] tags = list.ToArray<Ref>(new Ref[0]);
		Arrays.Sort<Ref>(tags, new PlotWalk.PlotRefComparator(this));
		return tags;
	}

	internal class PlotRefComparator : Comparator<Ref> {
		public virtual int Compare(Ref o1, Ref o2) {
			try {
				RevObject obj1 = outer_.ParseAny(o1.GetObjectId());
				RevObject obj2 = outer_.ParseAny(o2.GetObjectId());
				long t1 = Timeof(obj1);
				long t2 = Timeof(obj2);
				if (t1 > t2) {
					return -1;
				}
				if (t1 < t2) {
					return 1;
				}
			}
			catch (System.IO.IOException e) {
				// ignore
			}
			int cmp = Kind(o1) - Kind(o2);
			if (cmp == 0) {
				cmp = o1.GetName().CompareToOrdinal(o2.GetName());
			}
			return cmp;
		}

		internal virtual long Timeof(RevObject o) {
			if (o is RevCommit) {
				return ((RevCommit)o).GetCommitTime() * 1000L;
			}
			if (o is RevTag) {
				RevTag tag = (RevTag)o;
				try {
					outer_.ParseBody(tag);
				}
				catch (System.IO.IOException e) {
					return 0;
				}
				PersonIdent who = tag.GetTaggerIdent();
				return who != null ? who.GetWhenAsInstant().ToEpochMilli() : 0;
			}
			return 0;
		}

		internal virtual int Kind(Ref r) {
			if (r.GetName().StartsWithOrdinal(Constants.R_TAGS)) {
				return 0;
			}
			if (r.GetName().StartsWithOrdinal(Constants.R_HEADS)) {
				return 1;
			}
			if (r.GetName().StartsWithOrdinal(Constants.R_REMOTES)) {
				return 2;
			}
			return 3;
		}

		public PlotRefComparator(PlotWalk outer_) {
			this.outer_ = outer_;
		}

		internal readonly PlotWalk outer_;
	}
}
