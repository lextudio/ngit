/*
 * Copyright (C) 2015, Google Inc.
 *
 * This program and the accompanying materials are made available
 * under the terms of the Eclipse Distribution License v1.0 which
 * accompanies this distribution, is reproduced below, and is
 * available at http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or
 * without modification, are permitted provided that the following
 * conditions are met:
 *
 * - Redistributions of source code must retain the above copyright
 *   notice, this list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above
 *   copyright notice, this list of conditions and the following
 *   disclaimer in the documentation and/or other materials provided
 *   with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the
 *   names of its contributors may be used to endorse or promote
 *   products derived from this software without specific prior
 *   written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
 * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
 * LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
 * CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT,
 * STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Storage.Pack;

using Sharpen;
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/*
 * Statistics about {@link org.eclipse.jgit.internal.storage.pack.PackWriter}
 * pack creation.
 *
 * @since 4.1
 */
public class PackStatistics {
	/*
	 * Statistics about a single type of object (commits, tags, trees and
	 * blobs).
	 */
	public class ObjectType {
		/*
		 * POJO for accumulating the ObjectType statistics.
		 */
		public class Accumulator {
			/* Count of objects of this type. */
			public long cntObjects;

			/* Count of deltas of this type. */
			public long cntDeltas;

			/* Count of reused objects of this type. */
			public long reusedObjects;

			/* Count of reused deltas of this type. */
			public long reusedDeltas;

			/* Count of bytes for all objects of this type. */
			public long bytes;

			/* Count of delta bytes for objects of this type. */
			public long deltaBytes;
		}

		internal PackStatistics.ObjectType.Accumulator objectType;

		/*
		 * Creates a new {@link ObjectType} object from the accumulator.
		 *
		 * @param accumulator
		 *            the accumulator of the statistics
		 */
		public ObjectType(PackStatistics.ObjectType.Accumulator accumulator) {
			/*
			 * For efficiency this wraps and serves up the Accumulator object
			 * rather than making a deep clone. Normal usage of PackWriter is to
			 * create a single pack/index/bitmap and only call getStatistics()
			 * after all work is complete.
			 */
			objectType = accumulator;
		}

		/*
		 * Get total number of objects output
		 *
		 * @return total number of objects output. This total includes the value
		 *         of {@link #getDeltas()}.
		 */
		public virtual long GetObjects() {
			return objectType.cntObjects;
		}

		/*
		 * Get total number of deltas output
		 *
		 * @return total number of deltas output. This may be lower than the
		 *         actual number of deltas if a cached pack was reused.
		 */
		public virtual long GetDeltas() {
			return objectType.cntDeltas;
		}

		/*
		 * Get number of objects whose existing representation was reused in the
		 * output
		 *
		 * @return number of objects whose existing representation was reused in
		 *         the output. This count includes {@link #getReusedDeltas()}.
		 */
		public virtual long GetReusedObjects() {
			return objectType.reusedObjects;
		}

		/*
		 * Get number of deltas whose existing representation was reused in the
		 * output
		 *
		 * @return number of deltas whose existing representation was reused in
		 *         the output, as their base object was also output or was
		 *         assumed present for a thin pack. This may be lower than the
		 *         actual number of reused deltas if a cached pack was reused.
		 */
		public virtual long GetReusedDeltas() {
			return objectType.reusedDeltas;
		}

		/*
		 * Get total number of bytes written
		 *
		 * @return total number of bytes written. This size includes the object
		 *         headers as well as the compressed data. This size also
		 *         includes all of {@link #getDeltaBytes()}.
		 */
		public virtual long GetBytes() {
			return objectType.bytes;
		}

		/*
		 * Get number of delta bytes written
		 *
		 * @return number of delta bytes written. This size includes the object
		 *         headers for the delta objects.
		 */
		public virtual long GetDeltaBytes() {
			return objectType.deltaBytes;
		}
	}

	/*
	 * POJO for accumulating the statistics.
	 */
	public class Accumulator {
		/*
		 * The count of references in the ref advertisement.
		 *
		 * @since 4.11
		 */
		public long advertised;

		/*
		 * The count of client wants.
		 *
		 * @since 4.11
		 */
		public long wants;

		/*
		 * The count of client haves.
		 *
		 * @since 4.11
		 */
		public long haves;

		/*
		 * The count of wants that were not advertised by the server.
		 *
		 * @since 5.10
		 */
		public long notAdvertisedWants;

		/*
		 * Time in ms spent in the negotiation phase. For non-bidirectional
		 * transports (e.g., HTTP), this is only for the final request that
		 * sends back the pack file.
		 *
		 * @since 4.11
		 */
		public long timeNegotiating;

		/* The set of objects to be included in the pack. */
		public Set<ObjectId> interestingObjects;

		/* The set of objects to be excluded from the pack. */
		public Set<ObjectId> uninterestingObjects;

		/* The set of shallow commits on the client. */
		public Set<ObjectId> clientShallowCommits;

		/* The collection of reused packs in the upload. */
		public List<CachedPack> reusedPacks;

		/* Commits with no parents. */
		public Set<ObjectId> rootCommits;

		/* If a shallow pack, the depth in commits. */
		public int depth;

		/*
		 * The count of objects in the pack that went through the delta search
		 * process in order to find a potential delta base.
		 */
		public int deltaSearchNonEdgeObjects;

		/*
		 * The count of objects in the pack that went through delta base search
		 * and found a suitable base. This is a subset of
		 * deltaSearchNonEdgeObjects.
		 */
		public int deltasFound;

		/* The total count of objects in the pack. */
		public long totalObjects;

		/*
		 * The count of objects that needed to be discovered through an object
		 * walk because they were not found in bitmap indices.
		 */
		public long bitmapIndexMisses;

		/* The total count of deltas output. */
		public long totalDeltas;

		/* The count of reused objects in the pack. */
		public long reusedObjects;

		/* The count of reused deltas in the pack. */
		public long reusedDeltas;

		/* The count of total bytes in the pack. */
		public long totalBytes;

		/* The size of the thin pack in bytes, if a thin pack was generated. */
		public long thinPackBytes;

		/* Time in ms spent counting the objects that will go into the pack. */
		public long timeCounting;

		/* Time in ms spent searching for objects to reuse. */
		public long timeSearchingForReuse;

		/* Time in ms spent searching for sizes of objects. */
		public long timeSearchingForSizes;

		/* Time in ms spent compressing the pack. */
		public long timeCompressing;

		/* Time in ms spent writing the pack. */
		public long timeWriting;

		/* Time in ms spent checking reachability.
		 *
		 * @since 5.10
		 */
		public long reachabilityCheckDuration;

		/* Number of trees traversed in the walk when writing the pack.
		 *
		 * @since 5.4
		 */
		public long treesTraversed;

		/*
		 * Amount of packfile uris sent to the client to download via HTTP.
		 *
		 * @since 5.6
		 */
		public long offloadedPackfiles;

		/*
		 * Total size (in bytes) offloaded to HTTP downloads.
		 *
		 * @since 5.6
		 */
		public long offloadedPackfileSize;

		/*
		 * Statistics about each object type in the pack (commits, tags, trees
		 * and blobs.)
		 */
		public PackStatistics.ObjectType.Accumulator[] objectTypes;

		public Accumulator() {
			Init_();
		}

		private void Init_() {
			{
				objectTypes = new PackStatistics.ObjectType.Accumulator[5];
				objectTypes[Constants.OBJ_COMMIT] = new PackStatistics.ObjectType.Accumulator();
				objectTypes[Constants.OBJ_TREE] = new PackStatistics.ObjectType.Accumulator();
				objectTypes[Constants.OBJ_BLOB] = new PackStatistics.ObjectType.Accumulator();
				objectTypes[Constants.OBJ_TAG] = new PackStatistics.ObjectType.Accumulator();
			}
		}
	}

	private PackStatistics.Accumulator statistics;

	/*
	 * Creates a new {@link org.eclipse.jgit.storage.pack.PackStatistics} object
	 * from the accumulator.
	 *
	 * @param accumulator
	 *            the accumulator of the statistics
	 */
	public PackStatistics(PackStatistics.Accumulator accumulator) {
		/*
		 * For efficiency this wraps and serves up the Accumulator object rather
		 * than making a deep clone. Normal usage of PackWriter is to create a
		 * single pack/index/bitmap and only call getStatistics() after all work
		 * is complete.
		 */
		statistics = accumulator;
	}

	/*
	 * Get the count of references in the ref advertisement.
	 *
	 * @return count of refs in the ref advertisement.
	 * @since 4.11
	 */
	public virtual long GetAdvertised() {
		return statistics.advertised;
	}

	/*
	 * Get the count of client wants.
	 *
	 * @return count of client wants.
	 * @since 4.11
	 */
	public virtual long GetWants() {
		return statistics.wants;
	}

	/*
	 * Get the count of client haves.
	 *
	 * @return count of client haves.
	 * @since 4.11
	 */
	public virtual long GetHaves() {
		return statistics.haves;
	}

	/*
	 * Get the count of client wants that were not advertised by the server.
	 *
	 * @return count of client wants that were not advertised by the server.
	 * @since 5.10
	 */
	public virtual long GetNotAdvertisedWants() {
		return statistics.notAdvertisedWants;
	}

	/*
	 * Time in ms spent in the negotiation phase. For non-bidirectional
	 * transports (e.g., HTTP), this is only for the final request that sends
	 * back the pack file.
	 *
	 * @return time for ref advertisement in ms.
	 * @since 4.11
	 */
	public virtual long GetTimeNegotiating() {
		return statistics.timeNegotiating;
	}

	/*
	 * Get unmodifiable collection of objects to be included in the pack.
	 *
	 * @return unmodifiable collection of objects to be included in the pack.
	 *         May be {@code null} if the pack was hand-crafted in a unit test.
	 */
	public virtual Set<ObjectId> GetInterestingObjects() {
		return statistics.interestingObjects;
	}

	/*
	 * Get unmodifiable collection of objects that should be excluded from the
	 * pack
	 *
	 * @return unmodifiable collection of objects that should be excluded from
	 *         the pack, as the peer that will receive the pack already has
	 *         these objects.
	 */
	public virtual Set<ObjectId> GetUninterestingObjects() {
		return statistics.uninterestingObjects;
	}

	/*
	 * Get unmodifiable collection of objects that were shallow commits on the
	 * client.
	 *
	 * @return unmodifiable collection of objects that were shallow commits on
	 *         the client.
	 */
	public virtual Set<ObjectId> GetClientShallowCommits() {
		return statistics.clientShallowCommits;
	}

	/*
	 * Get unmodifiable list of the cached packs that were reused in the output
	 *
	 * @return unmodifiable list of the cached packs that were reused in the
	 *         output, if any were selected for reuse.
	 */
	public virtual List<CachedPack> GetReusedPacks() {
		return statistics.reusedPacks;
	}

	/*
	 * Get unmodifiable collection of the root commits of the history.
	 *
	 * @return unmodifiable collection of the root commits of the history.
	 */
	public virtual Set<ObjectId> GetRootCommits() {
		return statistics.rootCommits;
	}

	/*
	 * Get number of objects in the output pack that went through the delta
	 * search process in order to find a potential delta base.
	 *
	 * @return number of objects in the output pack that went through the delta
	 *         search process in order to find a potential delta base.
	 */
	public virtual int GetDeltaSearchNonEdgeObjects() {
		return statistics.deltaSearchNonEdgeObjects;
	}

	/*
	 * Get number of objects in the output pack that went through delta base
	 * search and found a suitable base.
	 *
	 * @return number of objects in the output pack that went through delta base
	 *         search and found a suitable base. This is a subset of
	 *         {@link #getDeltaSearchNonEdgeObjects()}.
	 */
	public virtual int GetDeltasFound() {
		return statistics.deltasFound;
	}

	/*
	 * Get total number of objects output.
	 *
	 * @return total number of objects output. This total includes the value of
	 *         {@link #getTotalDeltas()}.
	 */
	public virtual long GetTotalObjects() {
		return statistics.totalObjects;
	}

	/*
	 * Get the count of objects that needed to be discovered through an object
	 * walk because they were not found in bitmap indices.
	 *
	 * @return the count of objects that needed to be discovered through an
	 *         object walk because they were not found in bitmap indices.
	 *         Returns -1 if no bitmap indices were found.
	 */
	public virtual long GetBitmapIndexMisses() {
		return statistics.bitmapIndexMisses;
	}

	/*
	 * Get total number of deltas output.
	 *
	 * @return total number of deltas output. This may be lower than the actual
	 *         number of deltas if a cached pack was reused.
	 */
	public virtual long GetTotalDeltas() {
		return statistics.totalDeltas;
	}

	/*
	 * Get number of objects whose existing representation was reused in the
	 * output.
	 *
	 * @return number of objects whose existing representation was reused in the
	 *         output. This count includes {@link #getReusedDeltas()}.
	 */
	public virtual long GetReusedObjects() {
		return statistics.reusedObjects;
	}

	/*
	 * Get number of deltas whose existing representation was reused in the
	 * output.
	 *
	 * @return number of deltas whose existing representation was reused in the
	 *         output, as their base object was also output or was assumed
	 *         present for a thin pack. This may be lower than the actual number
	 *         of reused deltas if a cached pack was reused.
	 */
	public virtual long GetReusedDeltas() {
		return statistics.reusedDeltas;
	}

	/*
	 * Get total number of bytes written.
	 *
	 * @return total number of bytes written. This size includes the pack
	 *         header, trailer, thin pack, and reused cached pack(s).
	 */
	public virtual long GetTotalBytes() {
		return statistics.totalBytes;
	}

	/*
	 * Get size of the thin pack in bytes.
	 *
	 * @return size of the thin pack in bytes, if a thin pack was generated. A
	 *         thin pack is created when the client already has objects and some
	 *         deltas are created against those objects, or if a cached pack is
	 *         being used and some deltas will reference objects in the cached
	 *         pack. This size does not include the pack header or trailer.
	 */
	public virtual long GetThinPackBytes() {
		return statistics.thinPackBytes;
	}

	/*
	 * Get information about this type of object in the pack.
	 *
	 * @param typeCode
	 *            object type code, e.g. OBJ_COMMIT or OBJ_TREE.
	 * @return information about this type of object in the pack.
	 */
	public virtual PackStatistics.ObjectType ByObjectType(int typeCode) {
		return new PackStatistics.ObjectType(statistics.objectTypes[typeCode]);
	}

	/*
	 * Whether the resulting pack file was a shallow pack.
	 *
	 * @return {@code true} if the resulting pack file was a shallow pack.
	 */
	public virtual bool IsShallow() {
		return statistics.depth > 0;
	}

	/*
	 * Get depth (in commits) the pack includes if shallow.
	 *
	 * @return depth (in commits) the pack includes if shallow.
	 */
	public virtual int GetDepth() {
		return statistics.depth;
	}

	/*
	 * Get time in milliseconds spent enumerating the objects that need to be
	 * included in the output.
	 *
	 * @return time in milliseconds spent enumerating the objects that need to
	 *         be included in the output. This time includes any restarts that
	 *         occur when a cached pack is selected for reuse.
	 */
	public virtual long GetTimeCounting() {
		return statistics.timeCounting;
	}

	/*
	 * Get time in milliseconds spent matching existing representations against
	 * objects that will be transmitted.
	 *
	 * @return time in milliseconds spent matching existing representations
	 *         against objects that will be transmitted, or that the client can
	 *         be assumed to already have.
	 */
	public virtual long GetTimeSearchingForReuse() {
		return statistics.timeSearchingForReuse;
	}

	/*
	 * Get time in milliseconds spent finding the sizes of all objects that will
	 * enter the delta compression search window.
	 *
	 * @return time in milliseconds spent finding the sizes of all objects that
	 *         will enter the delta compression search window. The sizes need to
	 *         be known to better match similar objects together and improve
	 *         delta compression ratios.
	 */
	public virtual long GetTimeSearchingForSizes() {
		return statistics.timeSearchingForSizes;
	}

	/*
	 * Get time in milliseconds spent on delta compression.
	 *
	 * @return time in milliseconds spent on delta compression. This is observed
	 *         wall-clock time and does not accurately track CPU time used when
	 *         multiple threads were used to perform the delta compression.
	 */
	public virtual long GetTimeCompressing() {
		return statistics.timeCompressing;
	}

	/*
	 * Get time in milliseconds spent writing the pack output, from start of
	 * header until end of trailer.
	 *
	 * @return time in milliseconds spent writing the pack output, from start of
	 *         header until end of trailer. The transfer speed can be
	 *         approximated by dividing {@link #getTotalBytes()} by this value.
	 */
	public virtual long GetTimeWriting() {
		return statistics.timeWriting;
	}

	/*
	 * Get time in milliseconds spent checking if the client has access to the
	 * commits they are requesting.
	 *
	 * @return time in milliseconds spent checking if the client has access to the
	 * commits they are requesting.
	 * @since 5.10
	 */
	public virtual long GetReachabilityCheckDuration() {
		return statistics.reachabilityCheckDuration;
	}

	/*
	 * Get number of trees traversed
	 *
	 * @return number of trees traversed in the walk when writing the pack.
	 * @since 5.4
	 */
	public virtual long GetTreesTraversed() {
		return statistics.treesTraversed;
	}

	/*
	 * Get amount of packfiles offloaded
	 *
	 * @return amount of packfiles offloaded (sent as "packfile-uri")/
	 * @since 5.6
	 */
	public virtual long GetOffloadedPackfiles() {
		return statistics.offloadedPackfiles;
	}

	/*
	 * Get total size (in bytes) offloaded
	 *
	 * @return total size (in bytes) offloaded to HTTP downloads.
	 * @since 5.6
	 */
	public virtual long GetOffloadedPackfilesSize() {
		return statistics.offloadedPackfileSize;
	}

	/*
	 * Get total time spent processing this pack.
	 *
	 * @return total time spent processing this pack.
	 */
	public virtual long GetTimeTotal() {
		return statistics.timeNegotiating + statistics.timeCounting + statistics.timeSearchingForReuse + statistics.timeSearchingForSizes + statistics.timeCompressing + statistics.timeWriting;
	}

	/*
	 * Get the average output speed in terms of bytes-per-second.
	 *
	 * @return the average output speed in terms of bytes-per-second.
	 *         {@code getTotalBytes() / (getTimeWriting() / 1000.0)}.
	 */
	public virtual double GetTransferRate() {
		return GetTotalBytes() / (GetTimeWriting() / 1000.0);
	}

	/*
	 * Get formatted message string for display to clients.
	 *
	 * @return formatted message string for display to clients.
	 */
	public virtual string GetMessage() {
		return MessageFormat.Format(JGitText.Get().packWriterStatistics, Long.ValueOf(statistics.totalObjects), Long.ValueOf(statistics.totalDeltas), Long.ValueOf(statistics.reusedObjects), Long.ValueOf(statistics.reusedDeltas));
	}

	/*
	 * Get a map containing ObjectType statistics.
	 *
	 * @return a map containing ObjectType statistics.
	 */
	public virtual Map<int?, PackStatistics.ObjectType> GetObjectTypes() {
		HashMap<int?, PackStatistics.ObjectType> map = new HashMap<int?, PackStatistics.ObjectType>();
		map.Put(Integer.ValueOf(Constants.OBJ_BLOB), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_BLOB]));
		map.Put(Integer.ValueOf(Constants.OBJ_COMMIT), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_COMMIT]));
		map.Put(Integer.ValueOf(Constants.OBJ_TAG), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_TAG]));
		map.Put(Integer.ValueOf(Constants.OBJ_TREE), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_TREE]));
		return map;
	}
}
