/*
 * Copyright (C) 2022, Tencent.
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
using ObjectId = NGit.ObjectId;

/// <summary>Support for the commit-graph v1 format.</summary>
/// <seealso cref="ICommitGraph"/>
internal class CommitGraphV1 : ICommitGraph {
	private readonly GraphObjectIndex idx;

	private readonly GraphCommitData commitData;

	private readonly GraphChangedPathFilterData cpfData;

	internal CommitGraphV1(GraphObjectIndex index, GraphCommitData commitData, GraphChangedPathFilterData cpfData) {
		this.idx = index;
		this.commitData = commitData;
		this.cpfData = cpfData;
	}

	public virtual int FindGraphPosition(AnyObjectId commit) {
		return idx.FindGraphPosition(commit);
	}

	public virtual ICommitGraph.ICommitData GetCommitData(int graphPos) {
		if (graphPos < 0 || graphPos >= CommitCnt) {
			return null;
		}
		return commitData.GetCommitData(graphPos);
	}

	public virtual ObjectId GetObjectId(int graphPos) {
		return idx.GetObjectId(graphPos);
	}

	public virtual ChangedPathFilter GetChangedPathFilter(int graphPos) {
		return cpfData.GetChangedPathFilter(graphPos);
	}

	public virtual long CommitCnt => idx.CommitCnt;
}
