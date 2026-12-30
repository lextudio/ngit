/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using Base64 = NGit.Util.Base64;
using Constants = NGit.Constants;
using MultiPackIndexWriter = NGit.Internal.Storage.Midx.MultiPackIndexWriter;
using ObjectId = NGit.ObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackBitmapCalculator = NGit.Internal.Storage.Pack.PackBitmapCalculator;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;
using PackBitmapIndexWriter = NGit.Internal.Storage.Pack.PackBitmapIndexWriter;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndexMerger = NGit.Internal.Storage.Midx.PackIndexMerger;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefAdvancerWalk = NGit.Internal.Revwalk.RefAdvancerWalk;
using RevCommit = NGit.Revwalk.RevCommit;

/*
 * Create a pack with a multipack index, setting the required fields in the
 * description.
 */
public class DfsMidxWriter {
	private DfsMidxWriter() {
	}

	/*
	 * Timing statistics collected during a single multipack index write.
	 *
	 * @param timeWritingMidx
	 *            time spent writing the multipack index file, in milliseconds
	 * @param timePreparingBitmaps
	 *            time spent preparing bitmap inputs, in milliseconds
	 * @param timeBuildingBitmaps
	 *            time spent calculating bitmaps, in milliseconds
	 * @param timeWritingBitmaps
	 *            time spent writing the bitmap index file, in milliseconds
	 */
	public sealed class Stats {
		internal readonly long timeWritingMidx;

		internal readonly long timePreparingBitmaps;

		internal readonly long timeBuildingBitmaps;

		internal readonly long timeWritingBitmaps;

		public Stats(long timeWritingMidx, long timePreparingBitmaps, long timeBuildingBitmaps, long timeWritingBitmaps) {
			this.timeWritingMidx = timeWritingMidx;
			this.timePreparingBitmaps = timePreparingBitmaps;
			this.timeBuildingBitmaps = timeBuildingBitmaps;
			this.timeWritingBitmaps = timeWritingBitmaps;
		}

		/* @return timeWritingMidx */
		public long TimeWritingMidx() {
			return timeWritingMidx;
		}

		/* @return timePreparingBitmaps */
		public long TimePreparingBitmaps() {
			return timePreparingBitmaps;
		}

		/* @return timeBuildingBitmaps */
		public long TimeBuildingBitmaps() {
			return timeBuildingBitmaps;
		}

		/* @return timeWritingBitmaps */
		public long TimeWritingBitmaps() {
			return timeWritingBitmaps;
		}

		public override bool Equals(object o) {
			if (!(o is DfsMidxWriter.Stats)) {
				return false;
			}
			DfsMidxWriter.Stats other = (DfsMidxWriter.Stats)o;
			return true && Objects.Equals(timeWritingMidx, other.timeWritingMidx) && Objects.Equals(timePreparingBitmaps, other.timePreparingBitmaps) && Objects.Equals(timeBuildingBitmaps, other.timeBuildingBitmaps) && Objects.Equals(timeWritingBitmaps, other.timeWritingBitmaps);
		}

		public override int GetHashCode() {
			return Objects.Hash(timeWritingMidx, timePreparingBitmaps, timeBuildingBitmaps, timeWritingBitmaps);
		}

		public override string ToString() {
			return "Stats[" + "timeWritingMidx=" + timeWritingMidx + ", timePreparingBitmaps=" + timePreparingBitmaps + ", timeBuildingBitmaps=" + timeBuildingBitmaps + ", timeWritingBitmaps=" + timeWritingBitmaps + "]";
		}
	}

	internal sealed class BitmapStats {
		internal readonly long timePreparing;

		internal readonly long timeBuilding;

		internal readonly long timeWriting;

		internal BitmapStats(long timePreparing, long timeBuilding, long timeWriting) {
			this.timePreparing = timePreparing;
			this.timeBuilding = timeBuilding;
			this.timeWriting = timeWriting;
		}

		internal static readonly DfsMidxWriter.BitmapStats ZERO = new DfsMidxWriter.BitmapStats(0, 0, 0);

		/* @return timePreparing */
		public long TimePreparing() {
			return timePreparing;
		}

		/* @return timeBuilding */
		public long TimeBuilding() {
			return timeBuilding;
		}

		/* @return timeWriting */
		public long TimeWriting() {
			return timeWriting;
		}

		public override bool Equals(object o) {
			if (!(o is DfsMidxWriter.BitmapStats)) {
				return false;
			}
			DfsMidxWriter.BitmapStats other = (DfsMidxWriter.BitmapStats)o;
			return true && Objects.Equals(timePreparing, other.timePreparing) && Objects.Equals(timeBuilding, other.timeBuilding) && Objects.Equals(timeWriting, other.timeWriting);
		}

		public override int GetHashCode() {
			return Objects.Hash(timePreparing, timeBuilding, timeWriting);
		}

		public override string ToString() {
			return "BitmapStats[" + "timePreparing=" + timePreparing + ", timeBuilding=" + timeBuilding + ", timeWriting=" + timeWriting + "]";
		}
	}

	/*
	 * Create a pack with the multipack index
	 *
	 * @param pm
	 *            a progress monitor
	 * @param objdb
	 *            an object database
	 * @param packs
	 *            the packs to cover
	 * @param base
	 *            parent of this midx in the chain (if any).
	 * @param packConfig
	 *            pack config with parameter to build bitmaps. Null to disable
	 *            bitmaps.
	 * @return a pack (uncommitted) with the multipack index of the packs passed
	 *         as parameter.
	 * @throws IOException
	 *             an error opening the packs or writing the stream.
	 */
	public static DfsPackDescription WriteMidx(ProgressMonitor pm, DfsObjDatabase objdb, List<DfsPackFile> packs, DfsPackDescription @base, PackConfig packConfig) {
		using (DfsReader ctx = objdb.NewReader())
		{
			PackIndexMerger.Builder dataBuilder = PackIndexMerger.DoBuilder();
			foreach (DfsPackFile pack in packs) {
				if (pack is DfsPackFileMidx) {
					// toObjectsToPack assumes one packid per pack while
					// calculating midx offsets. We need to fix that before
					// accepting midx to build new midx.
					throw new System.IO.IOException("MIDX not supported to build new midx");
					//$NON-NLS-1$
				}
				dataBuilder.AddPack(pack.GetPackDescription().GetPackName(), pack.GetPackIndex(ctx), new PackIndexMerger.ObjectTypeLookupLambda((offset) => pack.GetObjectType(ctx, offset)));
			}
			List<DfsPackDescription> packDescs = packs.Stream().Map<DfsPackDescription>(new FunctionLambda<DfsPackFile, DfsPackDescription>((a0_) => a0_.GetPackDescription())).Collect<List<DfsPackDescription>, object>(Collectors.ToList<DfsPackDescription>());
			return WriteMidx(pm, objdb, dataBuilder.Build(), packDescs, @base, packConfig);
		}
	}

	/*
	 * Create a pack with the multipack index from pre-merged index data
	 *
	 * @param pm
	 *            a progress monitor
	 * @param objdb
	 *            an object database
	 * @param data
	 *            merged pack index data
	 * @param packs
	 *            descriptions of the covered packs
	 * @param base
	 *            parent of this midx in the chain (if any).
	 * @param packConfig
	 *            pack config with parameter to build bitmaps. Null to disable
	 *            bitmaps.
	 * @return a pack (uncommitted) with the multipack index of the packs passed
	 *         as parameter.
	 * @throws IOException
	 *             an error writing the stream.
	 */
	public static DfsPackDescription WriteMidx(ProgressMonitor pm, DfsObjDatabase objdb, PackIndexMerger data, List<DfsPackDescription> packs, DfsPackDescription @base, PackConfig packConfig) {
		byte[] checksum;
		DfsPackDescription midxPackDesc = objdb.NewPack(DfsObjDatabase.PackSource.GC);
		long writeMidxStart = JavaSystem.CurrentTimeMillis();
		using (DfsOutputStream @out = objdb.WriteFile(midxPackDesc, PackExt.MULTI_PACK_INDEX))
		{
			MultiPackIndexWriter w = new MultiPackIndexWriter();
			MultiPackIndexWriter.Result result = w.Write(pm, @out, data);
			midxPackDesc.AddFileExt(PackExt.MULTI_PACK_INDEX);
			midxPackDesc.SetFileSize(PackExt.MULTI_PACK_INDEX, result.BytesWritten());
			midxPackDesc.SetObjectCount(result.ObjectCount());
			checksum = Base64.Decode(result.Checksum());
			Map<string, DfsPackDescription> byName = packs.Stream().Collect<Map<string, DfsPackDescription>, object>(Collectors.ToMap<DfsPackDescription, string, DfsPackDescription>(new FunctionLambda<DfsPackDescription, string>((a0_) => a0_.GetPackName()), Function.Identity<DfsPackDescription>()));
			List<DfsPackDescription> coveredPacks = result.PackNames().Stream().Map<DfsPackDescription>(new FunctionLambda<string, DfsPackDescription>((arg0) => byName.Get(arg0))).Collect<List<DfsPackDescription>, object>(Collectors.ToList<DfsPackDescription>());
			midxPackDesc.SetCoveredPacks(coveredPacks);
			if (@base != null) {
				midxPackDesc.SetMultiPackIndexBase(@base);
			}
		}
		long timeWritingMidx = JavaSystem.CurrentTimeMillis() - writeMidxStart;
		DfsMidxWriter.BitmapStats bitmapStats = DfsMidxWriter.BitmapStats.ZERO;
		// TODO(ifrade): At the moment we only support bitmaps on the base
		if (@base == null && packConfig != null) {
			bitmapStats = CreateAndAttachBitmaps(pm, objdb.GetRepository(), midxPackDesc, checksum, data, packConfig);
		}
		midxPackDesc.SetMidxStats(new DfsMidxWriter.Stats(timeWritingMidx, bitmapStats.TimePreparing(), bitmapStats.TimeBuilding(), bitmapStats.TimeWriting()));
		return midxPackDesc;
	}

	private static DfsMidxWriter.BitmapStats CreateAndAttachBitmaps(ProgressMonitor pm, DfsRepository db, DfsPackDescription desc, byte[] checksum, PackIndexMerger data, PackConfig cfg) {
		long prepareStart = JavaSystem.CurrentTimeMillis();
		// TODO(ifrade): Verify we duplicate the behaviour about tags of regular
		// bitmapping
		List<ObjectId> allHeads = db.GetRefDatabase().GetRefsByPrefix(Constants.R_HEADS).Stream().Map<ObjectId>(new FunctionLambda<Ref, ObjectId>((r) => r.GetObjectId())).Filter(new PredicateLambda<ObjectId>((a0_) => Objects.NonNull(a0_))).ToList();
		if (allHeads.IsEmpty()) {
			return DfsMidxWriter.BitmapStats.ZERO;
		}
		using (DfsReader ctx = db.GetObjectDatabase().NewReader())
		{
			global::NGit.ObjectIdOwnerMap<ObjectToPack> byId = new global::NGit.ObjectIdOwnerMap<ObjectToPack>();
			List<ObjectToPack> otps = data.ToObjectsToPack(pm, byId);
			RefAdvancerWalk adv = new RefAdvancerWalk(db, new RefAdvancerWalk.InPackPredicateLambda((c) => byId.Contains(c)));
			Set<RevCommit> inPack = adv.Advance(allHeads);
			PackBitmapIndexBuilder writeBitmaps = new PackBitmapIndexBuilder(otps);
			int commitCount = writeBitmaps.GetCommits().Cardinality();
			long buildStart = JavaSystem.CurrentTimeMillis();
			long timePreparing = buildStart - prepareStart;
			PackBitmapCalculator calculator = new PackBitmapCalculator(cfg);
			// This will do ctx.getBitmapIndex() to reuse/copy previous bitmaps
			calculator.Calculate(ctx, pm, commitCount, inPack, new HashSet<ObjectId>(), writeBitmaps);
			long writeStart = JavaSystem.CurrentTimeMillis();
			long timeBuilding = writeStart - buildStart;
			PackBitmapIndexWriter pbiWriter = db.GetObjectDatabase().GetPackBitmapIndexWriter(desc);
			pbiWriter.Write(writeBitmaps, checksum);
			long timeWriting = JavaSystem.CurrentTimeMillis() - writeStart;
			return new DfsMidxWriter.BitmapStats(timePreparing, timeBuilding, timeWriting);
		}
	}
}
