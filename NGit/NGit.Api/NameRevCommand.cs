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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Command to find human-readable names of revisions.
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-name-rev.html"
 *      >Git documentation about name-rev</a>
 * @since 3.0
 */
public class NameRevCommand : GitCommand<Map<ObjectId, string>> {
	/* Amount of slop to allow walking past the earliest requested commit. */
	private const int COMMIT_TIME_SLOP = 60 * 60 * 24;

	/* Cost of traversing a merge commit compared to a linear history. */
	private const int MERGE_COST = 65535;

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

	private List<Ref> refs;

	private int mergeCost;

	/*
	 * Create a new name-rev command.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal NameRevCommand(Repository repo) : base(repo) {
		mergeCost = MERGE_COST;
		prefixes = new ArrayList<string>(2);
		revs = new ArrayList<ObjectId>(2);
		walk = new RevWalk_1(this, repo);
	}

	public override Map<ObjectId, string> Call() {
		try {
			Map<ObjectId, string> nonCommits = new HashMap<ObjectId, string>();
			FIFORevQueue pending = new FIFORevQueue();
			if (refs != null) {
				foreach (Ref @ref in refs) {
					AddRef(@ref, nonCommits, pending);
				}
			}
			AddPrefixes(nonCommits, pending);
			int cutoff = MinCommitTime() - COMMIT_TIME_SLOP;
			while (true) {
				NameRevCommand.NameRevCommit c = (NameRevCommand.NameRevCommit)pending.Next();
				if (c == null) {
					break;
				}
				if (c.GetCommitTime() < cutoff) {
					continue;
				}
				for (int i = 0; i < c.GetParentCount(); i++) {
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

	/*
	 * Add an object to search for.
	 *
	 * @param id
	 *            object ID to add.
	 * @return {@code this}
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object supplied is not available from the object
	 *             database.
	 * @throws org.eclipse.jgit.api.errors.JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}.
	 */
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

	/*
	 * Add multiple objects to search for.
	 *
	 * @param ids
	 *            object IDs to add.
	 * @return {@code this}
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object supplied is not available from the object
	 *             database.
	 * @throws org.eclipse.jgit.api.errors.JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}.
	 */
	public virtual NameRevCommand Add(Iterable<ObjectId> ids) {
		foreach (ObjectId id in ids) {
			Add(id);
		}
		return this;
	}

	/*
	 * Add a ref prefix to the set that results must match.
	 * <p>
	 * If an object matches multiple refs equally well, the first matching ref
	 * added with {@link #addRef(Ref)} is preferred, or else the first matching
	 * prefix added by {@link #addPrefix(String)}.
	 *
	 * @param prefix
	 *            prefix to add; the prefix must end with a slash
	 * @return {@code this}
	 */
	public virtual NameRevCommand AddPrefix(string prefix) {
		CheckCallable();
		prefixes.Add(prefix);
		return this;
	}

	/*
	 * Add all annotated tags under {@code refs/tags/} to the set that all
	 * results must match.
	 * <p>
	 * Calls {@link #addRef(Ref)}; see that method for a note on matching
	 * priority.
	 *
	 * @return {@code this}
	 * @throws JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}.
	 */
	public virtual NameRevCommand AddAnnotatedTags() {
		CheckCallable();
		if (refs == null) {
			refs = new ArrayList<Ref>();
		}
		try {
			foreach (Ref @ref in repo.GetRefDatabase().GetRefsByPrefix(Constants.R_TAGS)) {
				ObjectId id = @ref.GetObjectId();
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

	/*
	 * Add a ref to the set that all results must match.
	 * <p>
	 * If an object matches multiple refs equally well, the first matching ref
	 * added with {@link #addRef(Ref)} is preferred, or else the first matching
	 * prefix added by {@link #addPrefix(String)}.
	 *
	 * @param ref
	 *            ref to add.
	 * @return {@code this}
	 */
	public virtual NameRevCommand AddRef(Ref @ref) {
		CheckCallable();
		if (refs == null) {
			refs = new ArrayList<Ref>();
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
			AddPrefix(Constants.R_REFS, nonCommits, pending);
		}
	}

	private void AddPrefix(string prefix, Map<ObjectId, string> nonCommits, FIFORevQueue pending) {
		foreach (Ref @ref in repo.GetRefDatabase().GetRefsByPrefix(prefix)) {
			AddRef(@ref, nonCommits, pending);
		}
	}

	private void AddRef(Ref @ref, Map<ObjectId, string> nonCommits, FIFORevQueue pending) {
		if (@ref.GetObjectId() == null) {
			return;
		}
		RevObject o = walk.ParseAny(@ref.GetObjectId());
		while (o is RevTag) {
			RevTag t = (RevTag)o;
			nonCommits.Put(o, @ref.GetName());
			o = t.GetObject();
			walk.ParseHeaders(o);
		}
		if (o is NameRevCommand.NameRevCommit) {
			NameRevCommand.NameRevCommit c = (NameRevCommand.NameRevCommit)o;
			if (c.tip == null) {
				c.tip = @ref.GetName();
			}
			pending.Add(c);
		}
		else if (!nonCommits.ContainsKey(o)) {
			nonCommits.Put(o, @ref.GetName());
		}
	}

	private int MinCommitTime() {
		int min = Integer.MAX_VALUE;
		foreach (ObjectId id in revs) {
			RevObject o = walk.ParseAny(id);
			while (o is RevTag) {
				o = ((RevTag)o).GetObject();
				walk.ParseHeaders(o);
			}
			if (o is RevCommit) {
				RevCommit c = (RevCommit)o;
				if (c.GetCommitTime() < min) {
					min = c.GetCommitTime();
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
		if (refName.StartsWithOrdinal(Constants.R_HEADS)) {
			return refName.Substring(Constants.R_HEADS.Length);
		}
		if (refName.StartsWithOrdinal(Constants.R_TAGS)) {
			return refName.Substring(Constants.R_TAGS.Length);
		}
		if (refName.StartsWithOrdinal(Constants.R_REFS)) {
			return refName.Substring(Constants.R_REFS.Length);
		}
		return refName;
	}

	internal sealed class RevWalk_1 : RevWalk {
		internal RevWalk_1(NameRevCommand outer_, Repository base0_) : base(base0_) {
			this.outer_ = outer_;
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new NameRevCommand.NameRevCommit(id, graphPos);
		}

		internal readonly NameRevCommand outer_;
	}
}
