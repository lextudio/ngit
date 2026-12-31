/*
 * Copyright (C) 2021, Tencent.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Commitgraph;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>The commits which are used by the commit-graph writer to:</summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>List commits in SHA1 order.</description></item>
/// <item><description>Get the position of a specific SHA1 in the list.</description></item>
/// </list>
/// </remarks>
public class GraphCommits : Iterable<RevCommit> {
	/// <summary>
	/// Prepare and create the commits for
	/// <see cref="CommitGraphWriter"/>
	/// from the RevWalk.
	/// </summary>
	/// <param name="pm">progress monitor.</param>
	/// <param name="wants">
	/// the list of wanted objects, writer walks commits starting at
	///            these. Must not be <c>null</c>.
	/// </param>
	/// <param name="walk">the RevWalk to use. Must not be <c>null</c>.</param>
	/// <returns>
	/// the commits' collection which are used by the commit-graph
	///         writer. Never null.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an error occurred</exception>
	public static GraphCommits FromWalk<T0_>(IProgressMonitor pm, Set<T0_> wants, RevWalk walk) where T0_ : ObjectId {
		walk.Reset();
		walk.Sort(RevSort.None);
		walk.RetainBody = false;
		foreach (ObjectId id in wants) {
			RevObject o = walk.ParseAny(id);
			if (o is RevCommit) {
				walk.MarkStart((RevCommit)o);
			}
		}
		List<RevCommit> commits = new global::NGit.Util.BlockList<RevCommit>();
		RevCommit c;
		pm.BeginTask(JGitText.Get().findingCommitsForCommitGraph, IProgressMonitor.Unknown);
		while ((c = walk.Next()) != null) {
			pm.Update(1);
			commits.Add(c);
		}
		pm.EndTask();
		return new GraphCommits(commits, walk.ObjectReader);
	}

	private readonly List<RevCommit> sortedCommits;

	private readonly global::NGit.ObjectIdOwnerMap<GraphCommits.CommitWithPosition> commitPosMap;

	private readonly int extraEdgeCnt;

	private readonly global::NGit.ObjectReader objectReader;

	/// <summary>Initialize the GraphCommits.</summary>
	/// <param name="commits">list of commits with their headers already parsed.</param>
	/// <param name="objectReader">object reader</param>
	private GraphCommits(List<RevCommit> commits, global::NGit.ObjectReader objectReader) {
		Collections.Sort<RevCommit>(commits);
		// sorted by name
		sortedCommits = commits;
		commitPosMap = new global::NGit.ObjectIdOwnerMap<GraphCommits.CommitWithPosition>();
		int cnt = 0;
		for (int i = 0; i < commits.Size(); i++) {
			RevCommit c = sortedCommits.Get(i);
			if (c.ParentCount > 2) {
				cnt += c.ParentCount - 1;
			}
			commitPosMap.Add<GraphCommits.CommitWithPosition>(new GraphCommits.CommitWithPosition(c, i));
		}
		this.extraEdgeCnt = cnt;
		this.objectReader = objectReader;
	}

	internal virtual int GetOidPosition(RevCommit c) {
		GraphCommits.CommitWithPosition commitWithPosition = commitPosMap.Get(c);
		if (commitWithPosition == null) {
			throw new MissingObjectException(c, Constants.ObjCommit);
		}
		return commitWithPosition.position;
	}

	internal virtual int ExtraEdgeCnt => extraEdgeCnt;

	internal virtual int Size() {
		return sortedCommits.Size();
	}

	internal virtual global::NGit.ObjectReader ObjectReader => objectReader;

	public virtual global::Sharpen.Iterator<RevCommit> Iterator() {
		return sortedCommits.Iterator();
	}

	internal class CommitWithPosition : global::NGit.ObjectIdOwnerMap.Entry {
		internal readonly int position;

		internal CommitWithPosition(AnyObjectId id, int position) : base(id) {
			this.position = position;
		}
	}
}
