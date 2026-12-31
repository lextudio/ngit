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

/// <summary>Builder for <see cref="CommitGraph"/>.</summary>
internal class CommitGraphBuilder {
	private readonly int hashLength;

	private byte[] oidFanout;

	private byte[] oidLookup;

	private byte[] commitData;

	private byte[] extraList;

	private byte[] bloomFilterIndex;

	private byte[] bloomFilterData;

	/// <summary>Create builder</summary>
	/// <returns>A builder of <see cref="CommitGraph"/>.</returns>
	internal static CommitGraphBuilder Builder() {
		return new CommitGraphBuilder(Constants.OBJECT_ID_LENGTH);
	}

	private CommitGraphBuilder(int hashLength) {
		this.hashLength = hashLength;
	}

	internal virtual CommitGraphBuilder AddOidFanout(byte[] buffer) {
		AssertChunkNotSeenYet(oidFanout, CommitGraphConstants.CHUNK_ID_OID_FANOUT);
		oidFanout = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddOidLookUp(byte[] buffer) {
		AssertChunkNotSeenYet(oidLookup, CommitGraphConstants.CHUNK_ID_OID_LOOKUP);
		oidLookup = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddCommitData(byte[] buffer) {
		AssertChunkNotSeenYet(commitData, CommitGraphConstants.CHUNK_ID_COMMIT_DATA);
		commitData = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddExtraList(byte[] buffer) {
		AssertChunkNotSeenYet(extraList, CommitGraphConstants.CHUNK_ID_EXTRA_EDGE_LIST);
		extraList = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddBloomFilterIndex(byte[] buffer) {
		AssertChunkNotSeenYet(bloomFilterIndex, CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_INDEX);
		bloomFilterIndex = buffer;
		return this;
	}

	internal virtual CommitGraphBuilder AddBloomFilterData(byte[] buffer) {
		AssertChunkNotSeenYet(bloomFilterData, CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_DATA);
		bloomFilterData = buffer;
		return this;
	}

	internal virtual CommitGraph Build() {
		AssertChunkNotNull(oidFanout, CommitGraphConstants.CHUNK_ID_OID_FANOUT);
		AssertChunkNotNull(oidLookup, CommitGraphConstants.CHUNK_ID_OID_LOOKUP);
		AssertChunkNotNull(commitData, CommitGraphConstants.CHUNK_ID_COMMIT_DATA);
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
