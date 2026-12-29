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
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ProgressMonitor = NGit.ProgressMonitor;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * The commits which are used by the commit-graph writer to:
 * <ul>
 * <li>List commits in SHA1 order.</li>
 * <li>Get the position of a specific SHA1 in the list.</li>
 * </ul>
 *
 * @since 6.5
 */
public class GraphCommits : Iterable<RevCommit> {
	/*
	 * Prepare and create the commits for
	 * {@link org.eclipse.jgit.internal.storage.commitgraph.CommitGraphWriter}
	 * from the RevWalk.
	 *
	 * @param pm
	 *            progress monitor.
	 * @param wants
	 *            the list of wanted objects, writer walks commits starting at
	 *            these. Must not be {@code null}.
	 * @param walk
	 *            the RevWalk to use. Must not be {@code null}.
	 * @return the commits' collection which are used by the commit-graph
	 *         writer. Never null.
	 * @throws IOException
	 *             if an error occurred
	 */
	public static GraphCommits FromWalk<T0_>(ProgressMonitor pm, Set<T0_> wants, RevWalk walk) where T0_ : ObjectId {
		walk.Reset();
		walk.Sort(RevSort.NONE);
		walk.SetRetainBody(false);
		foreach (ObjectId id in wants) {
			RevObject o = walk.ParseAny(id);
			if (o is RevCommit) {
				walk.MarkStart((RevCommit)o);
			}
		}
		List<RevCommit> commits = new global::NGit.Util.BlockList<RevCommit>();
		RevCommit c;
		pm.BeginTask(JGitText.Get().findingCommitsForCommitGraph, ProgressMonitor.UNKNOWN);
		while ((c = walk.Next()) != null) {
			pm.Update(1);
			commits.Add(c);
		}
		pm.EndTask();
		return new GraphCommits(commits, walk.GetObjectReader());
	}

	private readonly List<RevCommit> sortedCommits;

	private readonly global::NGit.ObjectIdOwnerMap<GraphCommits.CommitWithPosition> commitPosMap;

	private readonly int extraEdgeCnt;

	private readonly ObjectReader objectReader;

	/*
	 * Initialize the GraphCommits.
	 *
	 * @param commits
	 *            list of commits with their headers already parsed.
	 * @param objectReader
	 *            object reader
	 */
	private GraphCommits(List<RevCommit> commits, ObjectReader objectReader) {
		Collections.Sort<RevCommit>(commits);
		// sorted by name
		sortedCommits = commits;
		commitPosMap = new global::NGit.ObjectIdOwnerMap<GraphCommits.CommitWithPosition>();
		int cnt = 0;
		for (int i = 0; i < commits.Size(); i++) {
			RevCommit c = sortedCommits.Get(i);
			if (c.GetParentCount() > 2) {
				cnt += c.GetParentCount() - 1;
			}
			commitPosMap.Add<GraphCommits.CommitWithPosition>(new GraphCommits.CommitWithPosition(c, i));
		}
		this.extraEdgeCnt = cnt;
		this.objectReader = objectReader;
	}

	internal virtual int GetOidPosition(RevCommit c) {
		GraphCommits.CommitWithPosition commitWithPosition = commitPosMap.Get(c);
		if (commitWithPosition == null) {
			throw new MissingObjectException(c, Constants.OBJ_COMMIT);
		}
		return commitWithPosition.position;
	}

	internal virtual int GetExtraEdgeCnt() {
		return extraEdgeCnt;
	}

	internal virtual int Size() {
		return sortedCommits.Size();
	}

	internal virtual ObjectReader GetObjectReader() {
		return objectReader;
	}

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
