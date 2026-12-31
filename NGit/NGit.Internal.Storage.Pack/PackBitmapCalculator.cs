/*
 * Copyright (C) 2026, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BitmapWalker = NGit.Revwalk.BitmapWalker;
using IBitmapIndex = NGit.IBitmapIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using PackBitmapIndexBuilder = NGit.Internal.Storage.File.PackBitmapIndexBuilder;
using PackConfig = NGit.Storage.Pack.PackConfig;

/// <summary>
/// Helper to find out interesting commits, create their bitmaps and write them
/// into the PackBitmapIndexBuilder.
/// </summary>
public class PackBitmapCalculator {
	private readonly PackConfig config;

	/// <summary>Constructor</summary>
	/// <param name="config">configuration</param>
	public PackBitmapCalculator(PackConfig config) {
		this.config = config;
	}

	/// <summary>Choose commits, create bitmaps and send them to the builder</summary>
	/// <param name="reader">an object reader</param>
	/// <param name="pm">a progress monitor</param>
	/// <param name="wants">where to start walking looking for commits to bitmap</param>
	/// <param name="numCommits">expected number of new commits to include in the bitmap</param>
	/// <param name="excludeFromBitmapSelection">commits to ignore</param>
	/// <param name="writeBitmaps">store of newly created bitmaps</param>
	/// <exception cref="System.IO.IOException">an error</exception>
	public virtual void Calculate<T0_, T1_>(ObjectReader reader, IProgressMonitor pm, int numCommits, Set<T0_> wants, Set<T1_> excludeFromBitmapSelection, PackBitmapIndexBuilder writeBitmaps) where T0_ : ObjectId where T1_ : ObjectId {
		PackWriterBitmapPreparer bitmapPreparer = new PackWriterBitmapPreparer(reader, writeBitmaps, pm, Collections.SetOf<ObjectId>(wants), config);
		Collection<BitmapCommit> selectedCommits = bitmapPreparer.SelectCommits(numCommits, excludeFromBitmapSelection);
		pm.BeginTask(JGitText.Get().buildingBitmaps, selectedCommits.Size());
		BitmapWalker walker = bitmapPreparer.NewBitmapWalker();
		AnyObjectId last = null;
		foreach (BitmapCommit cmit in selectedCommits) {
			if (!cmit.IsReuseWalker) {
				walker = bitmapPreparer.NewBitmapWalker();
			}
			IBitmapIndex.IBitmapBuilder bitmap = walker.FindObjects(Collections.Singleton<BitmapCommit>(cmit), null, false);
			if (last != null && cmit.IsReuseWalker && !bitmap.Contains(last)) {
				throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().bitmapMissingObject, cmit.Name(), last.Name()));
			}
			last = BitmapCommit.CopyFrom(cmit).Build();
			writeBitmaps.ProcessBitmapForWrite(cmit, bitmap.Build(), cmit.Flags);
			// The bitmap walker should stop when the walk hits the previous
			// commit, which saves time.
			walker.SetPrevCommit(last);
			walker.SetPrevBitmap(bitmap);
			pm.Update(1);
		}
		pm.EndTask();
	}
}
