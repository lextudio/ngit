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
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;
using SystemReader = NGit.Util.SystemReader;

/// <summary>The loader returns the representation of the commit-graph file content.</summary>
public class CommitGraphLoader {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(CommitGraphLoader));

	/// <summary>Open an existing commit-graph file for reading.</summary>
	/// <param name="graphFile">existing commit-graph to read.</param>
	/// <returns>a copy of the commit-graph file in memory</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="CommitGraphFormatException">commit-graph file's format is different from we expected.</exception>
	/// <exception cref="System.IO.IOException">
	/// the file exists but could not be read due to security errors
	///             or unexpected data corruption.
	/// </exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static CommitGraph Open(File graphFile) {
		using (SilentFileInputStream fd = new SilentFileInputStream(graphFile))
		{
			try {
				return Read(fd);
			}
			catch (CommitGraphFormatException fe) {
				throw fe;
			}
			catch (System.IO.IOException ioe) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadableCommitGraph, graphFile.GetAbsolutePath()), ioe);
			}
		}
	}

	/// <summary>Read an existing commit-graph file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the commit-graph file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <returns>a copy of the commit-graph file in memory</returns>
	/// <exception cref="CommitGraphFormatException">the commit-graph file's format is different from we expected.</exception>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static CommitGraph Read(InputStream fd) {
		int changedPathsVersion;
		try {
			Config config = SystemReader.GetInstance().JGitConfig;
			int? version = config.GetInt(ConfigConstants.CONFIG_COMMIT_GRAPH_SECTION, ConfigConstants.CONFIG_KEY_CHANGED_PATHS_VERSION);
			if (version != null) {
				changedPathsVersion = version.IntValue();
			}
			else {
				changedPathsVersion = config.GetBoolean(ConfigConstants.CONFIG_COMMIT_GRAPH_SECTION, ConfigConstants.CONFIG_KEY_READ_CHANGED_PATHS, false) ? -1 : 0;
			}
		}
		catch (ConfigInvalidException e) {
			// Use the default value if, for some reason, the config couldn't be
			// read.
			changedPathsVersion = 0;
		}
		catch (System.ArgumentException e) {
			// Use the default value if, for some reason, the config couldn't be
			// read.
			changedPathsVersion = 0;
		}
		return Read(fd, changedPathsVersion);
	}

	/// <summary>Read an existing commit-graph file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the commit-graph file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <param name="changedPathsVersion">
	/// the version of changed path bloom filters to read (-1 for any
	///            supported version, 0 to disable reading, 1 for v1, etc.).
	/// </param>
	/// <returns>a copy of the commit-graph file in memory</returns>
	/// <exception cref="CommitGraphFormatException">the commit-graph file's format is different from we expected.</exception>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static CommitGraph Read(InputStream fd, int changedPathsVersion) {
		byte[] hdr = new byte[8];
		IO.ReadFully(fd, hdr, 0, hdr.Length);
		int magic = NB.DecodeInt32(hdr, 0);
		if (magic != CommitGraphConstants.COMMIT_GRAPH_MAGIC) {
			throw new CommitGraphFormatException(JGitText.Get().notACommitGraph);
		}
		// Read the hash version (1 byte)
		// 1 => SHA-1
		// 2 => SHA-256 nonsupport now
		int hashVersion = (sbyte)hdr[5];
		if (hashVersion != 1) {
			throw new CommitGraphFormatException(JGitText.Get().incorrectOBJECT_ID_LENGTH);
		}
		// Check commit-graph version
		int v = (sbyte)hdr[4];
		if (v != 1) {
			throw new CommitGraphFormatException(MessageFormat.Format(JGitText.Get().unsupportedCommitGraphVersion, Integer.ValueOf(v)));
		}
		// Read the number of "chunkOffsets" (1 byte)
		int numberOfChunks = (sbyte)hdr[6];
		// hdr[7] is the number of base commit-graphs, which is not supported in
		// current version
		byte[] lookupBuffer = new byte[CommitGraphConstants.CHUNK_LOOKUP_WIDTH * (numberOfChunks + 1)];
		IO.ReadFully(fd, lookupBuffer, 0, lookupBuffer.Length);
		List<CommitGraphLoader.ChunkSegment> chunks = new ArrayList<CommitGraphLoader.ChunkSegment>(numberOfChunks + 1);
		for (int i = 0; i <= numberOfChunks; i++) {
			// chunks[numberOfChunks] is just a marker, in order to record the
			// length of the last chunk.
			int id = NB.DecodeInt32(lookupBuffer, i * 12);
			long offset = NB.DecodeInt64(lookupBuffer, i * 12 + 4);
			chunks.Add(new CommitGraphLoader.ChunkSegment(id, offset));
		}
		CommitGraphBuilder builder = CommitGraphBuilder.Builder();
		byte[] bloomFilterIndex = null;
		byte[] bloomFilterData = null;
		for (int i = 0; i < numberOfChunks; i++) {
			long chunkOffset = chunks.Get(i).offset;
			int chunkId = chunks.Get(i).id;
			long len = chunks.Get(i + 1).offset - chunkOffset;
			if (len > Integer.MAX_VALUE - 8) {
				// http://stackoverflow.com/a/8381338
				throw new CommitGraphFormatException(JGitText.Get().commitGraphFileIsTooLargeForJgit);
			}
			byte[] buffer = new byte[(int)len];
			IO.ReadFully(fd, buffer, 0, buffer.Length);
			switch (chunkId) {
			case CommitGraphConstants.CHUNK_ID_OID_FANOUT:
				builder.AddOidFanout(buffer);
				break;
			case CommitGraphConstants.CHUNK_ID_OID_LOOKUP:
				builder.AddOidLookUp(buffer);
				break;
			case CommitGraphConstants.CHUNK_ID_COMMIT_DATA:
				builder.AddCommitData(buffer);
				break;
			case CommitGraphConstants.CHUNK_ID_EXTRA_EDGE_LIST:
				builder.AddExtraList(buffer);
				break;
			case CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_INDEX:
				if (bloomFilterIndex != null) {
					throw new CommitGraphFormatException(MessageFormat.Format(JGitText.Get().commitGraphChunkRepeated, Integer.ToHexString(chunkId)));
				}
				bloomFilterIndex = buffer;
				break;
			case CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_DATA:
				if (bloomFilterData != null) {
					throw new CommitGraphFormatException(MessageFormat.Format(JGitText.Get().commitGraphChunkRepeated, Integer.ToHexString(chunkId)));
				}
				bloomFilterData = buffer;
				break;
			default:
				LOG.Warn(MessageFormat.Format(JGitText.Get().commitGraphChunkUnknown, Integer.ToHexString(chunkId)));
				break;
			}
		}
		// A file with v1 could be v1 or v2 depending who created it (cgit or
		// jgit). On top of that, JGit doesn't understand v1.
		// If caller explicitly wants v1, act like there are no bloom filters.
		if (changedPathsVersion == 0 || changedPathsVersion == 1) {
			return builder.Build();
		}
		if (bloomFilterIndex != null && bloomFilterData != null) {
			if (bloomFilterData.Length >= 4) {
				int fileBloomVersion = (int)NB.DecodeUInt32(bloomFilterData, 0);
				if (changedPathsVersion == -1 || changedPathsVersion == fileBloomVersion) {
					builder.AddBloomFilterIndex(bloomFilterIndex);
					builder.AddBloomFilterData(bloomFilterData);
				}
			}
		}
		return builder.Build();
	}

	internal class ChunkSegment {
		internal readonly int id;

		internal readonly long offset;

		internal ChunkSegment(int id, long offset) {
			this.id = id;
			this.offset = offset;
		}
	}
}
