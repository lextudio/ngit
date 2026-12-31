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
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using PersonIdent = NGit.PersonIdent;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Specialized RevWalk for visualization of a commit graph.</summary>
public class PlotWalk : RevWalk {
	private Map<AnyObjectId, Set<IRef>> additionalRefMap;

	private Map<AnyObjectId, Set<IRef>> reverseRefMap;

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

	/// <summary>Create a new revision walker for a given repository.</summary>
	/// <param name="repo">the repository the walker will obtain data from.</param>
	public PlotWalk(Repository repo) : base(repo) {
		base.Sort(global::NGit.Revwalk.RevSort.Topo, true);
		additionalRefMap = new HashMap<AnyObjectId, Set<IRef>>();
		repository = repo;
	}

	/// <summary>Add additional refs to the walk</summary>
	/// <param name="refs">additional refs</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void AddAdditionalRefs(Iterable<IRef> refs) {
		foreach (IRef @ref in refs) {
			Set<IRef> set = additionalRefMap.Get(@ref.ObjectId);
			if (set == null) {
				set = Collections.Singleton<IRef>(@ref);
			}
			else {
				set = new HashSet<IRef>(set);
				set.Add(@ref);
			}
			additionalRefMap.Put(@ref.ObjectId, set);
		}
	}

	public override void Sort(global::NGit.Revwalk.RevSort s, bool use) {
		if (s == global::NGit.Revwalk.RevSort.Topo && !use) {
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

	private IRef[] GetRefs(AnyObjectId commitId) {
		if (reverseRefMap == null) {
			reverseRefMap = repository.AllRefsByPeeledObjectId;
			foreach (Map.Entry<AnyObjectId, Set<IRef>> entry in additionalRefMap.EntrySet()) {
				Set<IRef> set = reverseRefMap.Get(entry.GetKey());
				Set<IRef> additional = entry.GetValue();
				if (set != null) {
					if (additional.Size() == 1) {
						// It's an unmodifiable singleton set...
						additional = new HashSet<IRef>(additional);
					}
					additional.AddAll(set);
				}
				reverseRefMap.Put(entry.GetKey(), additional);
			}
			additionalRefMap.Clear();
			additionalRefMap = null;
		}
		Collection<IRef> list = reverseRefMap.Get(commitId);
		if (list == null) {
			return PlotCommit.NoRefs;
		}
		IRef[] tags = list.ToArray<IRef>(new IRef[0]);
		Arrays.Sort<IRef>(tags, new PlotWalk.PlotRefComparator(this));
		return tags;
	}

	internal class PlotRefComparator : Comparator<IRef> {
		public virtual int Compare(IRef o1, IRef o2) {
			try {
				RevObject obj1 = outer_.ParseAny(o1.ObjectId);
				RevObject obj2 = outer_.ParseAny(o2.ObjectId);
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
				cmp = o1.Name.CompareToOrdinal(o2.Name);
			}
			return cmp;
		}

		internal virtual long Timeof(RevObject o) {
			if (o is RevCommit) {
				return ((RevCommit)o).CommitTime * 1000L;
			}
			if (o is RevTag) {
				RevTag tag = (RevTag)o;
				try {
					outer_.ParseBody(tag);
				}
				catch (System.IO.IOException e) {
					return 0;
				}
				PersonIdent who = tag.TaggerIdent;
				return who != null ? who.WhenAsInstant.ToEpochMilli() : 0;
			}
			return 0;
		}

		internal virtual int Kind(IRef r) {
			if (r.Name.StartsWithOrdinal(Constants.RTags)) {
				return 0;
			}
			if (r.Name.StartsWithOrdinal(Constants.RHeads)) {
				return 1;
			}
			if (r.Name.StartsWithOrdinal(Constants.RRemotes)) {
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
