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
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;

/// <summary>
/// Statistics about <see cref="PackWriter"/>
/// pack creation.
/// </summary>
public class PackStatistics {
	/// <summary>
	/// Statistics about a single type of object (commits, tags, trees and
	/// blobs).
	/// </summary>
	public class ObjectType {
		/// <summary>POJO for accumulating the ObjectType statistics.</summary>
		public class Accumulator {
			/// <summary>Count of objects of this type.</summary>
			public long cntObjects;

			/// <summary>Count of deltas of this type.</summary>
			public long cntDeltas;

			/// <summary>Count of reused objects of this type.</summary>
			public long reusedObjects;

			/// <summary>Count of reused deltas of this type.</summary>
			public long reusedDeltas;

			/// <summary>Count of bytes for all objects of this type.</summary>
			public long bytes;

			/// <summary>Count of delta bytes for objects of this type.</summary>
			public long deltaBytes;
		}

		internal PackStatistics.ObjectType.Accumulator objectType;

		/// <summary>Creates a new <see cref="PackStatistics.ObjectType"/> object from the accumulator.</summary>
		/// <param name="accumulator">the accumulator of the statistics</param>
		public ObjectType(PackStatistics.ObjectType.Accumulator accumulator) {
			/*
			 * For efficiency this wraps and serves up the Accumulator object
			 * rather than making a deep clone. Normal usage of PackWriter is to
			 * create a single pack/index/bitmap and only call getStatistics()
			 * after all work is complete.
			 */
			objectType = accumulator;
		}

		/// <summary>Get total number of objects output</summary>
		/// <value>
		/// total number of objects output. This total includes the value
		///         of <see cref="PackStatistics.ObjectType.Deltas"/>.
		/// </value>
		public virtual long Objects => objectType.cntObjects;

		/// <summary>Get total number of deltas output</summary>
		/// <value>
		/// total number of deltas output. This may be lower than the
		///         actual number of deltas if a cached pack was reused.
		/// </value>
		public virtual long Deltas => objectType.cntDeltas;

		/// <summary>
		/// Get number of objects whose existing representation was reused in the
		/// output
		/// </summary>
		/// <value>
		/// number of objects whose existing representation was reused in
		///         the output. This count includes <see cref="PackStatistics.ObjectType.ReusedDeltas"/>.
		/// </value>
		public virtual long ReusedObjects => objectType.reusedObjects;

		/// <summary>
		/// Get number of deltas whose existing representation was reused in the
		/// output
		/// </summary>
		/// <value>
		/// number of deltas whose existing representation was reused in
		///         the output, as their base object was also output or was
		///         assumed present for a thin pack. This may be lower than the
		///         actual number of reused deltas if a cached pack was reused.
		/// </value>
		public virtual long ReusedDeltas => objectType.reusedDeltas;

		/// <summary>Get total number of bytes written</summary>
		/// <value>
		/// total number of bytes written. This size includes the object
		///         headers as well as the compressed data. This size also
		///         includes all of <see cref="PackStatistics.ObjectType.DeltaBytes"/>.
		/// </value>
		public virtual long Bytes => objectType.bytes;

		/// <summary>Get number of delta bytes written</summary>
		/// <value>
		/// number of delta bytes written. This size includes the object
		///         headers for the delta objects.
		/// </value>
		public virtual long DeltaBytes => objectType.deltaBytes;
	}

	/// <summary>POJO for accumulating the statistics.</summary>
	public class Accumulator {
		/// <summary>The count of references in the ref advertisement.</summary>
		public long advertised;

		/// <summary>The count of client wants.</summary>
		public long wants;

		/// <summary>The count of client haves.</summary>
		public long haves;

		/// <summary>The count of wants that were not advertised by the server.</summary>
		public long notAdvertisedWants;

		/// <summary>
		/// Time in ms spent in the negotiation phase. For non-bidirectional
		/// transports (e.g., HTTP), this is only for the final request that
		/// sends back the pack file.
		/// </summary>
		public long timeNegotiating;

		/// <summary>The set of objects to be included in the pack.</summary>
		public Set<ObjectId> interestingObjects;

		/// <summary>The set of objects to be excluded from the pack.</summary>
		public Set<ObjectId> uninterestingObjects;

		/// <summary>The set of shallow commits on the client.</summary>
		public Set<ObjectId> clientShallowCommits;

		/// <summary>The collection of reused packs in the upload.</summary>
		public List<CachedPack> reusedPacks;

		/// <summary>Commits with no parents.</summary>
		public Set<ObjectId> rootCommits;

		/// <summary>If a shallow pack, the depth in commits.</summary>
		public int depth;

		/// <summary>
		/// The count of objects in the pack that went through the delta search
		/// process in order to find a potential delta base.
		/// </summary>
		public int deltaSearchNonEdgeObjects;

		/// <summary>
		/// The count of objects in the pack that went through delta base search
		/// and found a suitable base. This is a subset of
		/// deltaSearchNonEdgeObjects.
		/// </summary>
		public int deltasFound;

		/// <summary>The total count of objects in the pack.</summary>
		public long totalObjects;

		/// <summary>
		/// The count of objects that needed to be discovered through an object
		/// walk because they were not found in bitmap indices.
		/// </summary>
		public long bitmapIndexMisses;

		/// <summary>The total count of deltas output.</summary>
		public long totalDeltas;

		/// <summary>The count of reused objects in the pack.</summary>
		public long reusedObjects;

		/// <summary>The count of reused deltas in the pack.</summary>
		public long reusedDeltas;

		/// <summary>The count of total bytes in the pack.</summary>
		public long totalBytes;

		/// <summary>The size of the thin pack in bytes, if a thin pack was generated.</summary>
		public long thinPackBytes;

		/// <summary>Time in ms spent counting the objects that will go into the pack.</summary>
		public long timeCounting;

		/// <summary>Time in ms spent searching for objects to reuse.</summary>
		public long timeSearchingForReuse;

		/// <summary>Time in ms spent searching for sizes of objects.</summary>
		public long timeSearchingForSizes;

		/// <summary>Time in ms spent compressing the pack.</summary>
		public long timeCompressing;

		/// <summary>Time in ms spent writing the pack.</summary>
		public long timeWriting;

		/// <summary>Time in ms spent checking reachability.</summary>
		public long reachabilityCheckDuration;

		/// <summary>Number of trees traversed in the walk when writing the pack.</summary>
		public long treesTraversed;

		/// <summary>Amount of packfile uris sent to the client to download via HTTP.</summary>
		public long offloadedPackfiles;

		/// <summary>Total size (in bytes) offloaded to HTTP downloads.</summary>
		public long offloadedPackfileSize;

		/// <summary>
		/// Statistics about each object type in the pack (commits, tags, trees
		/// and blobs.)
		/// </summary>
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

	/// <summary>
	/// Creates a new <see cref="PackStatistics"/> object
	/// from the accumulator.
	/// </summary>
	/// <param name="accumulator">the accumulator of the statistics</param>
	public PackStatistics(PackStatistics.Accumulator accumulator) {
		/*
		 * For efficiency this wraps and serves up the Accumulator object rather
		 * than making a deep clone. Normal usage of PackWriter is to create a
		 * single pack/index/bitmap and only call getStatistics() after all work
		 * is complete.
		 */
		statistics = accumulator;
	}

	/// <summary>Get the count of references in the ref advertisement.</summary>
	/// <value>count of refs in the ref advertisement.</value>
	public virtual long Advertised => statistics.advertised;

	/// <summary>Get the count of client wants.</summary>
	/// <value>count of client wants.</value>
	public virtual long Wants => statistics.wants;

	/// <summary>Get the count of client haves.</summary>
	/// <value>count of client haves.</value>
	public virtual long Haves => statistics.haves;

	/// <summary>Get the count of client wants that were not advertised by the server.</summary>
	/// <value>count of client wants that were not advertised by the server.</value>
	public virtual long NotAdvertisedWants => statistics.notAdvertisedWants;

	/// <summary>
	/// Time in ms spent in the negotiation phase. For non-bidirectional
	/// transports (e.g., HTTP), this is only for the final request that sends
	/// back the pack file.
	/// </summary>
	/// <value>time for ref advertisement in ms.</value>
	public virtual long TimeNegotiating => statistics.timeNegotiating;

	/// <summary>Get unmodifiable collection of objects to be included in the pack.</summary>
	/// <value>
	/// unmodifiable collection of objects to be included in the pack.
	///         May be <c>null</c> if the pack was hand-crafted in a unit test.
	/// </value>
	public virtual Set<ObjectId> InterestingObjects => statistics.interestingObjects;

	/// <summary>
	/// Get unmodifiable collection of objects that should be excluded from the
	/// pack
	/// </summary>
	/// <value>
	/// unmodifiable collection of objects that should be excluded from
	///         the pack, as the peer that will receive the pack already has
	///         these objects.
	/// </value>
	public virtual Set<ObjectId> UninterestingObjects => statistics.uninterestingObjects;

	/// <summary>
	/// Get unmodifiable collection of objects that were shallow commits on the
	/// client.
	/// </summary>
	/// <value>
	/// unmodifiable collection of objects that were shallow commits on
	///         the client.
	/// </value>
	public virtual Set<ObjectId> ClientShallowCommits => statistics.clientShallowCommits;

	/// <summary>Get unmodifiable list of the cached packs that were reused in the output</summary>
	/// <value>
	/// unmodifiable list of the cached packs that were reused in the
	///         output, if any were selected for reuse.
	/// </value>
	public virtual List<CachedPack> ReusedPacks => statistics.reusedPacks;

	/// <summary>Get unmodifiable collection of the root commits of the history.</summary>
	/// <value>unmodifiable collection of the root commits of the history.</value>
	public virtual Set<ObjectId> RootCommits => statistics.rootCommits;

	/// <summary>
	/// Get number of objects in the output pack that went through the delta
	/// search process in order to find a potential delta base.
	/// </summary>
	/// <value>
	/// number of objects in the output pack that went through the delta
	///         search process in order to find a potential delta base.
	/// </value>
	public virtual int DeltaSearchNonEdgeObjects => statistics.deltaSearchNonEdgeObjects;

	/// <summary>
	/// Get number of objects in the output pack that went through delta base
	/// search and found a suitable base.
	/// </summary>
	/// <value>
	/// number of objects in the output pack that went through delta base
	///         search and found a suitable base. This is a subset of
	///         <see cref="PackStatistics.DeltaSearchNonEdgeObjects"/>.
	/// </value>
	public virtual int DeltasFound => statistics.deltasFound;

	/// <summary>Get total number of objects output.</summary>
	/// <value>
	/// total number of objects output. This total includes the value of
	///         <see cref="PackStatistics.TotalDeltas"/>.
	/// </value>
	public virtual long TotalObjects => statistics.totalObjects;

	/// <summary>
	/// Get the count of objects that needed to be discovered through an object
	/// walk because they were not found in bitmap indices.
	/// </summary>
	/// <value>
	/// the count of objects that needed to be discovered through an
	///         object walk because they were not found in bitmap indices.
	///         Returns -1 if no bitmap indices were found.
	/// </value>
	public virtual long BitmapIndexMisses => statistics.bitmapIndexMisses;

	/// <summary>Get total number of deltas output.</summary>
	/// <value>
	/// total number of deltas output. This may be lower than the actual
	///         number of deltas if a cached pack was reused.
	/// </value>
	public virtual long TotalDeltas => statistics.totalDeltas;

	/// <summary>
	/// Get number of objects whose existing representation was reused in the
	/// output.
	/// </summary>
	/// <value>
	/// number of objects whose existing representation was reused in the
	///         output. This count includes <see cref="PackStatistics.ReusedDeltas"/>.
	/// </value>
	public virtual long ReusedObjects => statistics.reusedObjects;

	/// <summary>
	/// Get number of deltas whose existing representation was reused in the
	/// output.
	/// </summary>
	/// <value>
	/// number of deltas whose existing representation was reused in the
	///         output, as their base object was also output or was assumed
	///         present for a thin pack. This may be lower than the actual number
	///         of reused deltas if a cached pack was reused.
	/// </value>
	public virtual long ReusedDeltas => statistics.reusedDeltas;

	/// <summary>Get total number of bytes written.</summary>
	/// <value>
	/// total number of bytes written. This size includes the pack
	///         header, trailer, thin pack, and reused cached pack(s).
	/// </value>
	public virtual long TotalBytes => statistics.totalBytes;

	/// <summary>Get size of the thin pack in bytes.</summary>
	/// <value>
	/// size of the thin pack in bytes, if a thin pack was generated. A
	///         thin pack is created when the client already has objects and some
	///         deltas are created against those objects, or if a cached pack is
	///         being used and some deltas will reference objects in the cached
	///         pack. This size does not include the pack header or trailer.
	/// </value>
	public virtual long ThinPackBytes => statistics.thinPackBytes;

	/// <summary>Get information about this type of object in the pack.</summary>
	/// <param name="typeCode">object type code, e.g. OBJ_COMMIT or OBJ_TREE.</param>
	/// <returns>information about this type of object in the pack.</returns>
	public virtual PackStatistics.ObjectType ByObjectType(int typeCode) {
		return new PackStatistics.ObjectType(statistics.objectTypes[typeCode]);
	}

	/// <summary>Whether the resulting pack file was a shallow pack.</summary>
	/// <value><c>true</c> if the resulting pack file was a shallow pack.</value>
	public virtual bool IsShallow => statistics.depth > 0;

	/// <summary>Get depth (in commits) the pack includes if shallow.</summary>
	/// <value>depth (in commits) the pack includes if shallow.</value>
	public virtual int Depth => statistics.depth;

	/// <summary>
	/// Get time in milliseconds spent enumerating the objects that need to be
	/// included in the output.
	/// </summary>
	/// <value>
	/// time in milliseconds spent enumerating the objects that need to
	///         be included in the output. This time includes any restarts that
	///         occur when a cached pack is selected for reuse.
	/// </value>
	public virtual long TimeCounting => statistics.timeCounting;

	/// <summary>
	/// Get time in milliseconds spent matching existing representations against
	/// objects that will be transmitted.
	/// </summary>
	/// <value>
	/// time in milliseconds spent matching existing representations
	///         against objects that will be transmitted, or that the client can
	///         be assumed to already have.
	/// </value>
	public virtual long TimeSearchingForReuse => statistics.timeSearchingForReuse;

	/// <summary>
	/// Get time in milliseconds spent finding the sizes of all objects that will
	/// enter the delta compression search window.
	/// </summary>
	/// <value>
	/// time in milliseconds spent finding the sizes of all objects that
	///         will enter the delta compression search window. The sizes need to
	///         be known to better match similar objects together and improve
	///         delta compression ratios.
	/// </value>
	public virtual long TimeSearchingForSizes => statistics.timeSearchingForSizes;

	/// <summary>Get time in milliseconds spent on delta compression.</summary>
	/// <value>
	/// time in milliseconds spent on delta compression. This is observed
	///         wall-clock time and does not accurately track CPU time used when
	///         multiple threads were used to perform the delta compression.
	/// </value>
	public virtual long TimeCompressing => statistics.timeCompressing;

	/// <summary>
	/// Get time in milliseconds spent writing the pack output, from start of
	/// header until end of trailer.
	/// </summary>
	/// <value>
	/// time in milliseconds spent writing the pack output, from start of
	///         header until end of trailer. The transfer speed can be
	///         approximated by dividing <see cref="PackStatistics.TotalBytes"/> by this value.
	/// </value>
	public virtual long TimeWriting => statistics.timeWriting;

	/// <summary>
	/// Get time in milliseconds spent checking if the client has access to the
	/// commits they are requesting.
	/// </summary>
	/// <value>
	/// time in milliseconds spent checking if the client has access to the
	/// commits they are requesting.
	/// </value>
	public virtual long ReachabilityCheckDuration => statistics.reachabilityCheckDuration;

	/// <summary>Get number of trees traversed</summary>
	/// <value>number of trees traversed in the walk when writing the pack.</value>
	public virtual long TreesTraversed => statistics.treesTraversed;

	/// <summary>Get amount of packfiles offloaded</summary>
	/// <value>amount of packfiles offloaded (sent as "packfile-uri")/</value>
	public virtual long OffloadedPackfiles => statistics.offloadedPackfiles;

	/// <summary>Get total size (in bytes) offloaded</summary>
	/// <value>total size (in bytes) offloaded to HTTP downloads.</value>
	public virtual long OffloadedPackfilesSize => statistics.offloadedPackfileSize;

	/// <summary>Get total time spent processing this pack.</summary>
	/// <value>total time spent processing this pack.</value>
	public virtual long TimeTotal => statistics.timeNegotiating + statistics.timeCounting + statistics.timeSearchingForReuse + statistics.timeSearchingForSizes + statistics.timeCompressing + statistics.timeWriting;

	/// <summary>Get the average output speed in terms of bytes-per-second.</summary>
	/// <value>
	/// the average output speed in terms of bytes-per-second.
	///         <c>getTotalBytes() / (getTimeWriting() / 1000.0)</c>.
	/// </value>
	public virtual double TransferRate => TotalBytes / (TimeWriting / 1000.0);

	/// <summary>Get formatted message string for display to clients.</summary>
	/// <value>formatted message string for display to clients.</value>
	public virtual string Message => MessageFormat.Format(JGitText.Get().packWriterStatistics, Long.ValueOf(statistics.totalObjects), Long.ValueOf(statistics.totalDeltas), Long.ValueOf(statistics.reusedObjects), Long.ValueOf(statistics.reusedDeltas));

	/// <summary>Get a map containing ObjectType statistics.</summary>
	/// <value>a map containing ObjectType statistics.</value>
	public virtual Map<int?, PackStatistics.ObjectType> ObjectTypes {
		get {
			HashMap<int?, PackStatistics.ObjectType> map = new HashMap<int?, PackStatistics.ObjectType>();
			map.Put(Integer.ValueOf(Constants.OBJ_BLOB), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_BLOB]));
			map.Put(Integer.ValueOf(Constants.OBJ_COMMIT), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_COMMIT]));
			map.Put(Integer.ValueOf(Constants.OBJ_TAG), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_TAG]));
			map.Put(Integer.ValueOf(Constants.OBJ_TREE), new PackStatistics.ObjectType(statistics.objectTypes[Constants.OBJ_TREE]));
			return map;
		}
	}
}
