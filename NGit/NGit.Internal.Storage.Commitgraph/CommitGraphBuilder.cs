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
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/// <summary>Builder for <see cref="ICommitGraph"/>.</summary>
internal class CommitGraphBuilder {
	private readonly int hashLength;

	private byte[] oidFanout;

	private byte[] oidLookup;

	private byte[] commitData;

	private byte[] extraList;

	private byte[] bloomFilterIndex;

	private byte[] bloomFilterData;

	/// <summary>Create builder</summary>
	/// <returns>A builder of <see cref="ICommitGraph"/>.</returns>
	internal static CommitGraphBuilder Builder() {
		return new CommitGraphBuilder(Constants.ObjectIdLength);
	}

	private CommitGraphBuilder(int hashLength) {
		this.hashLength = hashLength;
	}

	internal virtual CommitGraphBuilder AddOidFanout(byte[] buffer) {
		AssertChunkNotSeenYet(oidFanout, CommitGraphConstants.ChunkIdOidFanout);
		oidFanout = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddOidLookUp(byte[] buffer) {
		AssertChunkNotSeenYet(oidLookup, CommitGraphConstants.ChunkIdOidLookup);
		oidLookup = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddCommitData(byte[] buffer) {
		AssertChunkNotSeenYet(commitData, CommitGraphConstants.ChunkIdCommitData);
		commitData = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddExtraList(byte[] buffer) {
		AssertChunkNotSeenYet(extraList, CommitGraphConstants.ChunkIdExtraEdgeList);
		extraList = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddBloomFilterIndex(byte[] buffer) {
		AssertChunkNotSeenYet(bloomFilterIndex, CommitGraphConstants.ChunkIdBloomFilterIndex);
		bloomFilterIndex = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddBloomFilterData(byte[] buffer) {
		AssertChunkNotSeenYet(bloomFilterData, CommitGraphConstants.ChunkIdBloomFilterData);
		bloomFilterData = buffer;
		return this;
	}

	internal virtual ICommitGraph Build() {
		AssertChunkNotNull(oidFanout, CommitGraphConstants.ChunkIdOidFanout);
		AssertChunkNotNull(oidLookup, CommitGraphConstants.ChunkIdOidLookup);
		AssertChunkNotNull(commitData, CommitGraphConstants.ChunkIdCommitData);
		GraphObjectIndex index = new GraphObjectIndex(hashLength, oidFanout, oidLookup);
		GraphCommitData commitDataChunk = new GraphCommitData(hashLength, commitData, extraList);
		GraphChangedPathFilterData cpfData = new GraphChangedPathFilterData(bloomFilterIndex, bloomFilterData);
		return new CommitGraphV1(index, commitDataChunk, cpfData);
	}

	private void AssertChunkNotNull(object @object, int chunkId) {
		if (@object == null) {
			throw new CommitGraphFormatException(MessageFormat.Format(JGitText.Get().commitGraphChunkNeeded, Integer.ToHexString(chunkId)));
		}
	}

	private void AssertChunkNotSeenYet(object @object, int chunkId) {
		if (@object != null) {
			throw new CommitGraphFormatException(MessageFormat.Format(JGitText.Get().commitGraphChunkRepeated, Integer.ToHexString(chunkId)));
		}
	}
}
