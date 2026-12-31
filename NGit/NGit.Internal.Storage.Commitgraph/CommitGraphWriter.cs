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
using CancellableDigestOutputStream = NGit.Internal.Storage.Io.CancellableDigestOutputStream;
using Constants = NGit.Constants;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ProgressMonitor = NGit.ProgressMonitor;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Writes a commit-graph formatted file.</summary>
public class CommitGraphWriter {
	private const int COMMIT_GRAPH_VERSION_GENERATED = 1;

	private const int OID_HASH_VERSION = 1;

	private const int GRAPH_FANOUT_SIZE = 4 * 256;

	private const int GENERATION_NUMBER_MAX = 0x3FFFFFFF;

	private const int MAX_CHANGED_PATHS = 512;

	private static readonly CommitGraphWriter.PathDiffCalculator PATH_DIFF_CALCULATOR = new CommitGraphWriter.PathDiffCalculator();

	private readonly int hashsz;

	private readonly GraphCommits graphCommits;

	private readonly bool generateChangedPathFilters;

	/// <summary>Create commit-graph writer for these commits.</summary>
	/// <param name="graphCommits">the commits which will be writen to the commit-graph.</param>
	public CommitGraphWriter(GraphCommits graphCommits) : this(graphCommits, false) {
	}

	/// <summary>Create commit-graph writer for these commits.</summary>
	/// <param name="graphCommits">the commits which will be writen to the commit-graph.</param>
	/// <param name="generateChangedPathFilters">whether changed path filters are generated</param>
	public CommitGraphWriter(GraphCommits graphCommits, bool generateChangedPathFilters) {
		this.graphCommits = graphCommits;
		this.hashsz = Constants.OBJECT_ID_LENGTH;
		this.generateChangedPathFilters = generateChangedPathFilters;
	}

	/// <summary>Write commit-graph to the supplied stream.</summary>
	/// <param name="monitor">progress monitor to report the number of items written.</param>
	/// <param name="commitGraphStream">
	/// output stream of commit-graph data. The stream should be
	///            buffered by the caller. The caller is responsible for closing
	///            the stream.
	/// </param>
	/// <returns>statistics gathered during the run</returns>
	/// <exception cref="System.IO.IOException">if an error occurred</exception>
	public virtual CommitGraphWriter.Stats Write(ProgressMonitor monitor, OutputStream commitGraphStream) {
		if (graphCommits.Size() == 0) {
			return CommitGraphWriter.Stats.EMPTY;
		}
		CommitGraphWriter.BloomFilterChunks bloomFilterChunks = generateChangedPathFilters ? ComputeBloomFilterChunks(monitor) : null;
		List<CommitGraphWriter.ChunkHeader> chunks = new ArrayList<CommitGraphWriter.ChunkHeader>();
		chunks.AddAll(CreateCoreChunks(hashsz, graphCommits));
		chunks.AddAll(CreateBloomFilterChunkHeaders(bloomFilterChunks));
		chunks = Collections.UnmodifiableList<CommitGraphWriter.ChunkHeader>(chunks);
		long expectedSize = CalculateExpectedSize(chunks);
		try {
			CancellableDigestOutputStream @out = new CancellableDigestOutputStream(monitor, commitGraphStream);
			WriteHeader(@out, chunks.Size());
			WriteChunkLookup(@out, chunks);
			WriteChunks(@out, chunks);
			WriteCheckSum(@out);
			if (expectedSize != @out.Length()) {
				throw new System.InvalidOperationException(Strings.Format(JGitText.Get().commitGraphUnexpectedSize, Long.ValueOf(expectedSize), Long.ValueOf(@out.Length())));
			}
		}
		catch (InterruptedIOException e) {
			throw new System.IO.IOException(JGitText.Get().commitGraphWritingCancelled, e);
		}
		return CommitGraphWriter.Stats.From(bloomFilterChunks);
	}

	private static List<CommitGraphWriter.ChunkHeader> CreateCoreChunks(int hashsz, GraphCommits graphCommits) {
		List<CommitGraphWriter.ChunkHeader> chunks = new ArrayList<CommitGraphWriter.ChunkHeader>();
		chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_OID_FANOUT, GRAPH_FANOUT_SIZE));
		chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_OID_LOOKUP, hashsz * graphCommits.Size()));
		chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_COMMIT_DATA, (hashsz + 16) * graphCommits.Size()));
		if (graphCommits.ExtraEdgeCnt > 0) {
			chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_EXTRA_EDGE_LIST, graphCommits.ExtraEdgeCnt * 4));
		}
		return Collections.UnmodifiableList<CommitGraphWriter.ChunkHeader>(chunks);
	}

	private static List<CommitGraphWriter.ChunkHeader> CreateBloomFilterChunkHeaders(CommitGraphWriter.BloomFilterChunks bloomFilterChunks) {
		List<CommitGraphWriter.ChunkHeader> chunks = new ArrayList<CommitGraphWriter.ChunkHeader>();
		if (bloomFilterChunks != null) {
			chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_INDEX, bloomFilterChunks.index));
			chunks.Add(new CommitGraphWriter.ChunkHeader(CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_DATA, bloomFilterChunks.data));
		}
		return Collections.UnmodifiableList<CommitGraphWriter.ChunkHeader>(chunks);
	}

	private static long CalculateExpectedSize(List<CommitGraphWriter.ChunkHeader> chunks) {
		int chunkLookup = (chunks.Size() + 1) * CommitGraphConstants.CHUNK_LOOKUP_WIDTH;
		long chunkContent = chunks.Stream().MapToLong(new ToLongFunctionLambda<CommitGraphWriter.ChunkHeader>((c) => c.size)).Sum();
		return 8 + chunkLookup + chunkContent + 20;
	}

	private void WriteHeader(CancellableDigestOutputStream @out, int numChunks) {
		byte[] headerBuffer = new byte[8];
		NB.EncodeInt32(headerBuffer, 0, CommitGraphConstants.COMMIT_GRAPH_MAGIC);
		byte[] buff = new byte[] { unchecked((byte)COMMIT_GRAPH_VERSION_GENERATED), unchecked((byte)OID_HASH_VERSION), (byte)numChunks, unchecked((byte)(0)) };
		JavaSystem.Arraycopy(buff, 0, headerBuffer, 4, 4);
		@out.Write(headerBuffer, 0, 8);
		@out.Flush();
	}

	private void WriteChunkLookup(CancellableDigestOutputStream @out, List<CommitGraphWriter.ChunkHeader> chunks) {
		int numChunks = chunks.Size();
		long chunkOffset = 8 + (numChunks + 1L) * CommitGraphConstants.CHUNK_LOOKUP_WIDTH;
		byte[] buffer = new byte[CommitGraphConstants.CHUNK_LOOKUP_WIDTH];
		foreach (CommitGraphWriter.ChunkHeader chunk in chunks) {
			NB.EncodeInt32(buffer, 0, chunk.id);
			NB.EncodeInt64(buffer, 4, chunkOffset);
			@out.Write(buffer);
			chunkOffset += chunk.size;
		}
		NB.EncodeInt32(buffer, 0, 0);
		NB.EncodeInt64(buffer, 4, chunkOffset);
		@out.Write(buffer);
	}

	private void WriteChunks(CancellableDigestOutputStream @out, List<CommitGraphWriter.ChunkHeader> chunks) {
		foreach (CommitGraphWriter.ChunkHeader chunk in chunks) {
			int chunkId = chunk.id;
			switch (chunkId) {
			case CommitGraphConstants.CHUNK_ID_OID_FANOUT:
				WriteFanoutTable(@out);
				break;
			case CommitGraphConstants.CHUNK_ID_OID_LOOKUP:
				WriteOidLookUp(@out);
				break;
			case CommitGraphConstants.CHUNK_ID_COMMIT_DATA:
				WriteCommitData(@out);
				break;
			case CommitGraphConstants.CHUNK_ID_EXTRA_EDGE_LIST:
				WriteExtraEdges(@out);
				break;
			case CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_INDEX:
			case CommitGraphConstants.CHUNK_ID_BLOOM_FILTER_DATA:
				if (!chunk.data.IsPresent()) {
					throw new System.InvalidOperationException("data for this chunk must be precomputed");
					//$NON-NLS-1$
				}
				chunk.data.Get().WriteTo(@out);
				break;
			default:
				throw new System.InvalidOperationException("Don't know how to write chunk " + chunkId);
				//$NON-NLS-1$
			}
		}
	}

	private void WriteCheckSum(CancellableDigestOutputStream @out) {
		@out.Write(@out.Digest);
		@out.Flush();
	}

	private void WriteFanoutTable(CancellableDigestOutputStream @out) {
		byte[] tmp = new byte[4];
		int[] fanout = new int[256];
		foreach (RevCommit c in graphCommits) {
			fanout[c.FirstByte & 0xff]++;
		}
		for (int i = 1; i < fanout.Length; i++) {
			fanout[i] += fanout[i - 1];
		}
		foreach (int n in fanout) {
			NB.EncodeInt32(tmp, 0, n);
			@out.Write(tmp, 0, 4);
		}
	}

	private void WriteOidLookUp(CancellableDigestOutputStream @out) {
		byte[] tmp = new byte[4 + hashsz];
		foreach (RevCommit c in graphCommits) {
			c.CopyRawTo(tmp, 0);
			@out.Write(tmp, 0, hashsz);
		}
	}

	private void WriteCommitData(CancellableDigestOutputStream @out) {
		ProgressMonitor monitor = @out.WriteMonitor;
		int[] generations = ComputeGenerationNumbers(monitor);
		monitor.BeginTask(JGitText.Get().writingOutCommitGraph, graphCommits.Size());
		int num = 0;
		byte[] tmp = new byte[hashsz + CommitGraphConstants.COMMIT_DATA_WIDTH];
		int i = 0;
		foreach (RevCommit commit in graphCommits) {
			int edgeValue;
			int[] packedDate = new int[2];
			ObjectId treeId = commit.Tree;
			treeId.CopyRawTo(tmp, 0);
			RevCommit[] parents = commit.Parents;
			if (parents.Length == 0) {
				edgeValue = CommitGraphConstants.GRAPH_NO_PARENT;
			}
			else {
				RevCommit parent = parents[0];
				edgeValue = graphCommits.GetOidPosition(parent);
			}
			NB.EncodeInt32(tmp, hashsz, edgeValue);
			if (parents.Length == 1) {
				edgeValue = CommitGraphConstants.GRAPH_NO_PARENT;
			}
			else if (parents.Length == 2) {
				RevCommit parent = parents[1];
				edgeValue = graphCommits.GetOidPosition(parent);
			}
			else if (parents.Length > 2) {
				edgeValue = CommitGraphConstants.GRAPH_EXTRA_EDGES_NEEDED | num;
				num += parents.Length - 1;
			}
			NB.EncodeInt32(tmp, hashsz + 4, edgeValue);
			packedDate[0] = 0;
			// commitTime is an int in JGit now
			packedDate[0] |= generations[i] << 2;
			packedDate[1] = commit.CommitTime;
			NB.EncodeInt32(tmp, hashsz + 8, packedDate[0]);
			NB.EncodeInt32(tmp, hashsz + 12, packedDate[1]);
			@out.Write(tmp);
			monitor.Update(1);
			i++;
		}
		monitor.EndTask();
	}

	private int[] ComputeGenerationNumbers(ProgressMonitor monitor) {
		int[] generations = new int[graphCommits.Size()];
		monitor.BeginTask(JGitText.Get().computingCommitGeneration, graphCommits.Size());
		foreach (RevCommit cmit in graphCommits) {
			monitor.Update(1);
			int generation = generations[graphCommits.GetOidPosition(cmit)];
			if (generation != Constants.COMMIT_GENERATION_NOT_COMPUTED && generation != Constants.COMMIT_GENERATION_UNKNOWN) {
				continue;
			}
			ArrayDeque<RevCommit> commitStack = new ArrayDeque<RevCommit>();
			commitStack.Push(cmit);
			while (!commitStack.IsEmpty()) {
				int maxGeneration = 0;
				bool allParentComputed = true;
				RevCommit current = commitStack.Peek();
				RevCommit parent;
				for (int i = 0; i < current.ParentCount; i++) {
					parent = current.GetParent(i);
					generation = generations[graphCommits.GetOidPosition(parent)];
					if (generation == Constants.COMMIT_GENERATION_NOT_COMPUTED || generation == Constants.COMMIT_GENERATION_UNKNOWN) {
						allParentComputed = false;
						commitStack.Push(parent);
						break;
					}
					else if (generation > maxGeneration) {
						maxGeneration = generation;
					}
				}
				if (allParentComputed) {
					RevCommit commit = commitStack.Pop();
					generation = maxGeneration + 1;
					if (generation > GENERATION_NUMBER_MAX) {
						generation = GENERATION_NUMBER_MAX;
					}
					generations[graphCommits.GetOidPosition(commit)] = generation;
				}
			}
		}
		monitor.EndTask();
		return generations;
	}

	private CommitGraphWriter.BloomFilterChunks ComputeBloomFilterChunks(ProgressMonitor monitor) {
		ByteArrayOutputStream index = new ByteArrayOutputStream();
		ByteArrayOutputStream data = new ByteArrayOutputStream();
		long filtersReused = 0;
		long filtersComputed = 0;
		// Allocate scratch buffer for converting integers into
		// big-endian bytes.
		byte[] scratch = new byte[4];
		NB.EncodeInt32(scratch, 0, ChangedPathFilter.BLOOM_FILTER_VERSION);
		data.Write(scratch);
		NB.EncodeInt32(scratch, 0, ChangedPathFilter.PATH_HASH_COUNT);
		data.Write(scratch);
		NB.EncodeInt32(scratch, 0, ChangedPathFilter.BITS_PER_ENTRY);
		data.Write(scratch);
		int dataHeaderSize = data.Size();
		using (RevWalk rw = new RevWalk(graphCommits.ObjectReader))
		{
			monitor.BeginTask(JGitText.Get().computingPathBloomFilters, graphCommits.Size());
			foreach (RevCommit cmit in graphCommits) {
				ChangedPathFilter cpf = cmit.GetChangedPathFilter(rw);
				if (cpf != null) {
					filtersReused++;
				}
				else {
					filtersComputed++;
					Optional<HashSet<ByteBuffer>> paths = PATH_DIFF_CALCULATOR.ChangedPaths(graphCommits.ObjectReader, cmit);
					if (paths.IsEmpty()) {
						cpf = ChangedPathFilter.FULL;
					}
					else {
						cpf = ChangedPathFilter.FromPaths(paths.Get());
					}
				}
				cpf.WriteTo(data);
				NB.EncodeInt32(scratch, 0, data.Size() - dataHeaderSize);
				index.Write(scratch);
				monitor.Update(1);
			}
			monitor.EndTask();
			return new CommitGraphWriter.BloomFilterChunks(index, data, filtersReused, filtersComputed);
		}
	}

	private void WriteExtraEdges(CancellableDigestOutputStream @out) {
		byte[] tmp = new byte[4];
		foreach (RevCommit commit in graphCommits) {
			RevCommit[] parents = commit.Parents;
			if (parents.Length > 2) {
				int edgeValue;
				for (int n = 1; n < parents.Length; n++) {
					RevCommit parent = parents[n];
					edgeValue = graphCommits.GetOidPosition(parent);
					if (n == parents.Length - 1) {
						edgeValue |= CommitGraphConstants.GRAPH_LAST_EDGE;
					}
					NB.EncodeInt32(tmp, 0, edgeValue);
					@out.Write(tmp);
				}
			}
		}
	}

	// Visible for testing
	internal class PathDiffCalculator {
		// Walk steps in the last invocation of changedPaths
		internal int stepCounter;

		internal virtual Optional<HashSet<ByteBuffer>> ChangedPaths(ObjectReader or, RevCommit cmit) {
			stepCounter = 0;
			HashSet<ByteBuffer> paths = new HashSet<ByteBuffer>();
			using (TreeWalk walk = new TreeWalk(null, or))
			{
				walk.IsRecursive = true;
				walk.Filter = TreeFilter.ANY_DIFF;
				if (cmit.ParentCount == 0) {
					walk.AddTree(new EmptyTreeIterator());
				}
				else {
					walk.AddTree(cmit.GetParent(0).Tree);
				}
				walk.AddTree(cmit.Tree);
				while (walk.Next()) {
					stepCounter += 1;
					byte[] rawPath = walk.RawPath;
					paths.Add(ByteBuffer.Wrap(rawPath));
					for (int i = 0; i < rawPath.Length; i++) {
						if (rawPath[i] == '/') {
							paths.Add(ByteBuffer.Wrap(rawPath, 0, i));
						}
						if (paths.Size() > MAX_CHANGED_PATHS) {
							return Optional.Empty<HashSet<ByteBuffer>>();
						}
					}
				}
			}
			return Optional.Of<HashSet<ByteBuffer>>(paths);
		}
	}

	internal class ChunkHeader {
		internal readonly int id;

		internal readonly long size;

		internal readonly Optional<ByteArrayOutputStream> data;

		public ChunkHeader(int id, long size) {
			this.id = id;
			this.size = size;
			this.data = Optional.Empty<ByteArrayOutputStream>();
		}

		internal ChunkHeader(int id, ByteArrayOutputStream data) {
			this.id = id;
			this.size = data.Size();
			this.data = Optional.Of<ByteArrayOutputStream>(data);
		}
	}

	internal class BloomFilterChunks {
		internal readonly ByteArrayOutputStream index;

		internal readonly ByteArrayOutputStream data;

		internal readonly long filtersReused;

		internal readonly long filtersComputed;

		internal BloomFilterChunks(ByteArrayOutputStream index, ByteArrayOutputStream data, long filtersReused, long filtersComputed) {
			this.index = index;
			this.data = data;
			this.filtersReused = filtersReused;
			this.filtersComputed = filtersComputed;
		}
	}

	/// <summary>Statistics collected during a single commit graph write.</summary>
	public class Stats {
		internal static readonly CommitGraphWriter.Stats EMPTY = new CommitGraphWriter.Stats();

		internal static CommitGraphWriter.Stats From(CommitGraphWriter.BloomFilterChunks bloomFilterChunks) {
			CommitGraphWriter.Stats stats = new CommitGraphWriter.Stats();
			if (bloomFilterChunks != null) {
				stats.changedPathFiltersComputed = bloomFilterChunks.filtersComputed;
				stats.changedPathFiltersReused = bloomFilterChunks.filtersReused;
			}
			return stats;
		}

		internal Stats() {
		}

		internal long changedPathFiltersReused = 0;

		internal long changedPathFiltersComputed = 0;

		/// <summary>
		/// Returns the number of existing changed path filters that were reused
		/// when writing, for statistical purposes.
		/// </summary>
		/// <value>count of changed path filters</value>
		public virtual long ChangedPathFiltersReused => changedPathFiltersReused;

		/// <summary>
		/// Returns the number of changed path filters that were computed from
		/// scratch, for statistical purposes.
		/// </summary>
		/// <value>count of changed path filters</value>
		public virtual long ChangedPathFiltersComputed => changedPathFiltersComputed;
	}
}
