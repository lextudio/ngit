/*
 * Copyright (C) 2013, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using FIFORevQueue = NGit.Revwalk.FIFORevQueue;
using IRef = NGit.IRef;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Command to find human-readable names of revisions.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-name-rev.html"/>
public class NameRevCommand : GitCommand<Map<ObjectId, string>> {
	/// <summary>Amount of slop to allow walking past the earliest requested commit.</summary>
	[Sharpen.JavaName("COMMIT_TIME_SLOP")] private const int CommitTimeSlop = 60 * 60 * 24;

	/// <summary>Cost of traversing a merge commit compared to a linear history.</summary>
	[Sharpen.JavaName("MERGE_COST")] private const int MergeCost = 65535;

	internal class NameRevCommit : RevCommit {
		internal string tip;

		internal int distance;

		internal long cost;

		internal NameRevCommit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
		}

		internal StringBuilder Format() {
			StringBuilder sb = new StringBuilder(tip);
			if (distance > 0) {
				sb.Append('~').Append(distance);
			}
			return sb;
		}

		public override string ToString() {
			StringBuilder sb = (new StringBuilder(((object)this).GetType().GetSimpleName())).Append('[');
			if (tip != null) {
				sb.Append(Format());
			}
			else {
				sb.Append((object)(null));
			}
			sb.Append(',').Append(cost).Append(']').Append(' ').Append(base.ToString());
			return sb.ToString();
		}
	}

	private readonly RevWalk walk;

	private readonly List<string> prefixes;

	private readonly List<ObjectId> revs;

	private List<IRef> refs;

	private int mergeCost;

	/// <summary>Create a new name-rev command.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal NameRevCommand(global::NGit.Repository repo) : base(repo) {
		mergeCost = MergeCost;
		prefixes = new ArrayList<string>(2);
		revs = new ArrayList<ObjectId>(2);
		walk = new RevWalk_1(this, repo);
	}

	public override Map<ObjectId, string> Call() {
		try {
			Map<ObjectId, string> nonCommits = new HashMap<ObjectId, string>();
			FIFORevQueue pending = new FIFORevQueue();
			if (refs != null) {
				foreach (IRef @ref in refs) {
					AddRef(@ref, nonCommits, pending);
				}
			}
			AddPrefixes(nonCommits, pending);
			int cutoff = MinCommitTime() - CommitTimeSlop;
			while (true) {
				NameRevCommand.NameRevCommit c = (NameRevCommand.NameRevCommit)pending.Next();
				if (c == null) {
					break;
				}
				if (c.CommitTime < cutoff) {
					continue;
				}
				for (int i = 0; i < c.ParentCount; i++) {
					NameRevCommand.NameRevCommit p = (NameRevCommand.NameRevCommit)walk.ParseCommit(c.GetParent(i));
					long cost = c.cost + (i > 0 ? mergeCost : 1);
					if (p.tip == null || Compare(c.tip, cost, p.tip, p.cost) < 0) {
						if (i > 0) {
							p.tip = c.Format().Append('^').Append(i + 1).ToString();
							p.distance = 0;
						}
						else {
							p.tip = c.tip;
							p.distance = c.distance + 1;
						}
						p.cost = cost;
						pending.Add(p);
					}
				}
			}
			Map<ObjectId, string> result = new LinkedHashMap<ObjectId, string>(revs.Size());
			foreach (ObjectId id in revs) {
				RevObject o = walk.ParseAny(id);
				if (o is NameRevCommand.NameRevCommit) {
					NameRevCommand.NameRevCommit c = (NameRevCommand.NameRevCommit)o;
					if (c.tip != null) {
						result.Put(id, Simplify(c.Format().ToString()));
					}
				}
				else {
					string name = nonCommits.Get(id);
					if (name != null) {
						result.Put(id, Simplify(name));
					}
				}
			}
			SetCallable(false);
			return result;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		finally {
			walk.Close();
		}
	}

	/// <summary>Add an object to search for.</summary>
	/// <param name="id">object ID to add.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">
	/// the object supplied is not available from the object
	///             database.
	/// </exception>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>.
	/// </exception>
	public virtual NameRevCommand Add(ObjectId id) {
		CheckCallable();
		try {
			walk.ParseAny(id);
		}
		catch (MissingObjectException e) {
			throw e;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		revs.Add(id.Copy());
		return this;
	}

	/// <summary>Add multiple objects to search for.</summary>
	/// <param name="ids">object IDs to add.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">
	/// the object supplied is not available from the object
	///             database.
	/// </exception>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>.
	/// </exception>
	public virtual NameRevCommand Add(Iterable<ObjectId> ids) {
		foreach (ObjectId id in ids) {
			Add(id);
		}
		return this;
	}

	/// <summary>Add a ref prefix to the set that results must match.</summary>
	/// <param name="prefix">prefix to add; the prefix must end with a slash</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If an object matches multiple refs equally well, the first matching ref
	/// added with <see cref="NameRevCommand.AddRef"/> is preferred, or else the first matching
	/// prefix added by <see cref="NameRevCommand.AddPrefix"/>.
	/// </remarks>
	public virtual NameRevCommand AddPrefix(string prefix) {
		CheckCallable();
		prefixes.Add(prefix);
		return this;
	}

	/// <summary>
	/// Add all annotated tags under <c>refs/tags/</c> to the set that all
	/// results must match.
	/// </summary>
	/// <returns><c>this</c></returns>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>.
	/// </exception>
	/// <remarks>
	/// Calls <see cref="NameRevCommand.AddRef"/>; see that method for a note on matching
	/// priority.
	/// </remarks>
	public virtual NameRevCommand AddAnnotatedTags() {
		CheckCallable();
		if (refs == null) {
			refs = new ArrayList<IRef>();
		}
		try {
			foreach (IRef @ref in repo.RefDatabase.GetRefsByPrefix(Constants.RTags)) {
				ObjectId id = @ref.ObjectId;
				if (id != null && (walk.ParseAny(id) is RevTag)) {
					AddRef(@ref);
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		return this;
	}

	/// <summary>Add a ref to the set that all results must match.</summary>
	/// <param name="ref">ref to add.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If an object matches multiple refs equally well, the first matching ref
	/// added with <see cref="NameRevCommand.AddRef"/> is preferred, or else the first matching
	/// prefix added by <see cref="NameRevCommand.AddPrefix"/>.
	/// </remarks>
	public virtual NameRevCommand AddRef(IRef @ref) {
		CheckCallable();
		if (refs == null) {
			refs = new ArrayList<IRef>();
		}
		refs.Add(@ref);
		return this;
	}

	internal virtual NameRevCommand SetMergeCost(int cost) {
		mergeCost = cost;
		return this;
	}

	private void AddPrefixes(Map<ObjectId, string> nonCommits, FIFORevQueue pending) {
		if (!prefixes.IsEmpty()) {
			foreach (string prefix in prefixes) {
				AddPrefix(prefix, nonCommits, pending);
			}
		}
		else if (refs == null) {
			AddPrefix(Constants.RRefs, nonCommits, pending);
		}
	}

	private void AddPrefix(string prefix, Map<ObjectId, string> nonCommits, FIFORevQueue pending) {
		foreach (IRef @ref in repo.RefDatabase.GetRefsByPrefix(prefix)) {
			AddRef(@ref, nonCommits, pending);
		}
	}

	private void AddRef(IRef @ref, Map<ObjectId, string> nonCommits, FIFORevQueue pending) {
		if (@ref.ObjectId == null) {
			return;
		}
		RevObject o = walk.ParseAny(@ref.ObjectId);
		while (o is RevTag) {
			RevTag t = (RevTag)o;
			nonCommits.Put(o, @ref.Name);
			o = t.Object;
			walk.ParseHeaders(o);
		}
		if (o is NameRevCommand.NameRevCommit) {
			NameRevCommand.NameRevCommit c = (NameRevCommand.NameRevCommit)o;
			if (c.tip == null) {
				c.tip = @ref.Name;
			}
			pending.Add(c);
		}
		else if (!nonCommits.ContainsKey(o)) {
			nonCommits.Put(o, @ref.Name);
		}
	}

	private int MinCommitTime() {
		int min = Integer.MAX_VALUE;
		foreach (ObjectId id in revs) {
			RevObject o = walk.ParseAny(id);
			while (o is RevTag) {
				o = ((RevTag)o).Object;
				walk.ParseHeaders(o);
			}
			if (o is RevCommit) {
				RevCommit c = (RevCommit)o;
				if (c.CommitTime < min) {
					min = c.CommitTime;
				}
			}
		}
		return min;
	}

	private long Compare(string leftTip, long leftCost, string rightTip, long rightCost) {
		long c = leftCost - rightCost;
		if (c != 0 || prefixes.IsEmpty()) {
			return c;
		}
		int li = -1;
		int ri = -1;
		for (int i = 0; i < prefixes.Size(); i++) {
			string prefix = prefixes.Get(i);
			if (li < 0 && leftTip.StartsWithOrdinal(prefix)) {
				li = i;
			}
			if (ri < 0 && rightTip.StartsWithOrdinal(prefix)) {
				ri = i;
			}
		}
		// Don't tiebreak if prefixes are the same, in order to prefer first-parent
		// paths.
		return (long)li - ri;
	}

	private static string Simplify(string refName) {
		if (refName.StartsWithOrdinal(Constants.RHeads)) {
			return refName.Substring(Constants.RHeads.Length);
		}
		if (refName.StartsWithOrdinal(Constants.RTags)) {
			return refName.Substring(Constants.RTags.Length);
		}
		if (refName.StartsWithOrdinal(Constants.RRefs)) {
			return refName.Substring(Constants.RRefs.Length);
		}
		return refName;
	}

	internal sealed class RevWalk_1 : RevWalk {
		internal RevWalk_1(NameRevCommand outer_, global::NGit.Repository base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new NameRevCommand.NameRevCommit(id, graphPos);
		}

		internal readonly NameRevCommand outer_;
	}
}
