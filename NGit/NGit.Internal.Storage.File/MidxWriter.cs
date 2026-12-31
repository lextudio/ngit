/*
 * Copyright (C) 2026, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Base64 = NGit.Util.Base64;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using IPackBitmapIndexWriter = NGit.Internal.Storage.Pack.IPackBitmapIndexWriter;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using MidxMetadataReader = NGit.Internal.Storage.Midx.MidxMetadataReader;
using MultiPackIndexWriter = NGit.Internal.Storage.Midx.MultiPackIndexWriter;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackBitmapCalculator = NGit.Internal.Storage.Pack.PackBitmapCalculator;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackIndexMerger = NGit.Internal.Storage.Midx.PackIndexMerger;
using RefAdvancerWalk = NGit.Internal.Revwalk.RefAdvancerWalk;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>Helper to write multipack indexes.</summary>
public class MidxWriter {
	/// <summary>Do not build a midx if there are less than this amount of packs to cover.</summary>
	[Sharpen.JavaName("MIN_PACKS_FOR_MIDX")] private const int MinPacksForMidx = 2;

	/// <summary>Write a mdix over the packs</summary>
	/// <param name="pm">a progress monitor</param>
	/// <param name="repo">the repository</param>
	/// <param name="packs">packs to cover with the midx</param>
	/// <param name="midxOut">file to write the resulting midx</param>
	/// <param name="packConfig">config for the bitmap writing. Null to skip writing bitmaps.</param>
	/// <exception cref="System.IO.IOException">an error reading any of the input packs or indexes</exception>
	public static void WriteMidx(IProgressMonitor pm, Repository repo, Collection<Pack> packs, File midxOut, PackConfig packConfig) {
		List<Pack> packList = FlattenMidxPackList(packs).Stream().Sorted(Comparator.Comparing<Pack, string>(new FunctionLambda<Pack, string>((a0_) => a0_.PackName))).ToList();
		if (packList.Size() < MinPacksForMidx) {
			return;
		}
		using (WindowCursor ctx = (WindowCursor)repo.NewObjectReader())
		{
			PackIndexMerger.Builder builder = PackIndexMerger.DoBuilder();
			builder.SetProgressMonitor(pm);
			pm.BeginTask("Adding packs to midx", packList.Size());
			//$NON-NLS-1$
			foreach (Pack pack in packList) {
				if (pack is PackMidx) {
					throw new System.ArgumentException("Building midx from other midx not supported yet");
				}
				PackFile packFile = pack.PackFile.Create(PackExt.Index);
				builder.AddPack(packFile.GetName(), pack.Index, new PackIndexMerger.ObjectTypeLookupLambda((offset) => pack.GetObjectType(ctx, offset)));
				pm.Update(1);
			}
			PackIndexMerger data = builder.Build();
			pm.EndTask();
			File oldMidxBitmaps = null;
			if (midxOut.Exists()) {
				MidxMetadataReader.MidxMetadata midxMetadata = MidxMetadataReader.Read(midxOut);
				byte[] checksum = midxMetadata.Checksum();
				string midxBitmapsPath = midxOut.GetAbsoluteFile() + "-" + ObjectId.FromRaw(checksum).Name() + "." + PackExt.BitmapIndex.Extension;
				File previousBitmaps = new File(midxBitmapsPath);
				if (previousBitmaps.Exists()) {
					oldMidxBitmaps = previousBitmaps;
				}
			}
			string midxFilename = midxOut.GetAbsolutePath();
			File midxOutTmp = new File(midxFilename + PackExt.BitmapIndex.TmpExtension);
			MultiPackIndexWriter writer = new MultiPackIndexWriter();
			MultiPackIndexWriter.Result result;
			using (FileOutputStream @out = new FileOutputStream(midxOutTmp.GetAbsolutePath()))
			{
				result = writer.Write(pm, @out, data);
			}
			File midxOutBitmaps = new File(midxOut.GetAbsoluteFile() + "-" + ObjectId.FromRaw(Base64.Decode(result.Checksum())).Name() + "." + PackExt.BitmapIndex.Extension);
			File midxOutBitmapsTmp = null;
			if (packConfig != null) {
				midxOutBitmapsTmp = new File(midxOut.GetAbsolutePath() + "-" + ObjectId.FromRaw(Base64.Decode(result.Checksum())).Name() + PackExt.BitmapIndex.TmpExtension);
				CreateAndAttachBitmaps(pm, repo, midxOutBitmapsTmp, Base64.Decode(result.Checksum()), data, new PackConfig(repo));
			}
			FileUtils.Rename(midxOutTmp.GetAbsoluteFile(), midxOut.GetAbsoluteFile(), StandardCopyOption.ATOMIC_MOVE);
			if (midxOutBitmapsTmp != null) {
				FileUtils.Rename(midxOutBitmapsTmp.GetAbsoluteFile(), midxOutBitmaps.GetAbsoluteFile(), StandardCopyOption.ATOMIC_MOVE);
			}
			if (oldMidxBitmaps != null && !oldMidxBitmaps.Equals(midxOutBitmaps)) {
				FileUtils.Delete(oldMidxBitmaps);
			}
		}
	}

	private static void CreateAndAttachBitmaps(IProgressMonitor pm, Repository repo, File midxBitmapsOut, byte[] checksum, PackIndexMerger data, PackConfig cfg) {
		// TODO(ifrade): Verify we duplicate the behaviour about tags of regular
		// bitmapping
		List<ObjectId> allHeads = repo.RefDatabase.GetRefsByPrefix(Constants.RHeads).Stream().Map<ObjectId>(new FunctionLambda<IRef, ObjectId>((a0_) => a0_.ObjectId)).Filter(new PredicateLambda<ObjectId>((a0_) => Objects.NonNull(a0_))).ToList();
		if (allHeads.IsEmpty()) {
			return;
		}
		global::NGit.ObjectIdOwnerMap<ObjectToPack> byId = new global::NGit.ObjectIdOwnerMap<ObjectToPack>();
		List<ObjectToPack> otps = data.ToObjectsToPack(pm, byId);
		RefAdvancerWalk adv = new RefAdvancerWalk(repo, new RefAdvancerWalk.InPackPredicateLambda((arg0) => byId.Contains(arg0)));
		Set<RevCommit> inPack = adv.Advance(allHeads);
		PackBitmapIndexBuilder writeBitmaps = new PackBitmapIndexBuilder(otps);
		int commitCount = writeBitmaps.Commits.Cardinality();
		PackBitmapCalculator calculator = new PackBitmapCalculator(cfg);
		// This will do ctx.getBitmapIndex() to reuse/copy previous bitmaps
		calculator.Calculate(repo.NewObjectReader(), NullProgressMonitor.Instance, commitCount, inPack, new HashSet<ObjectId>(), writeBitmaps);
		using (FileOutputStream @out = new FileOutputStream(midxBitmapsOut.GetAbsolutePath()))
		{
			IPackBitmapIndexWriter pbiWriter = new PackBitmapIndexWriterV1(@out);
			pbiWriter.Write(writeBitmaps, checksum);
		}
	}

	internal static List<Pack> FlattenMidxPackList(Collection<Pack> packs) {
		List<Pack> output = new ArrayList<Pack>();
		foreach (Pack p in packs) {
			List<Pack> coveredPacks = new ArrayList<Pack>(p.CoveredPacks);
			if (coveredPacks.IsEmpty()) {
				output.Add(p);
			}
			else {
				Collections.Reverse(coveredPacks);
				output.AddAll(coveredPacks);
			}
		}
		return Collections.UnmodifiableList<Pack>(output);
	}
}
