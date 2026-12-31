/*
 * Copyright (c) 2020, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>A RevFilter that adds the visited commits to <c>bitmap</c> as a side effect.</summary>
/// <remarks>
/// When the walk hits a commit that is the same as <c>cachedCommit</c> or is
/// part of <c>bitmap</c>'s BitmapIndex, that entire bitmap is ORed into
/// <c>bitmap</c> and the commit and its parents are marked as SEEN so that the
/// walk does not have to visit its ancestors. This ensures the walk is very
/// short if there is good bitmap coverage.
/// </remarks>
public class AddToBitmapWithCacheFilter : RevFilter {
	private readonly AnyObjectId cachedCommit;

	private readonly IBitmapIndex.IBitmap cachedBitmap;

	private readonly IBitmapIndex.IBitmapBuilder bitmap;

	/// <summary>
	/// Create a filter with a cached BitmapCommit that adds visited commits to
	/// the given bitmap.
	/// </summary>
	/// <param name="cachedCommit">the cached commit</param>
	/// <param name="cachedBitmap">the bitmap corresponds to <c>cachedCommit</c>}</param>
	/// <param name="bitmap">bitmap to write visited commits to</param>
	public AddToBitmapWithCacheFilter(AnyObjectId cachedCommit, IBitmapIndex.IBitmap cachedBitmap, IBitmapIndex.IBitmapBuilder bitmap) {
		this.cachedCommit = cachedCommit;
		this.cachedBitmap = cachedBitmap;
		this.bitmap = bitmap;
	}

	public sealed override bool Include(RevWalk rw, RevCommit c) {
		IBitmapIndex.IBitmap visitedBitmap;
		if (bitmap.Contains(c)) {
			// already included
		}
		else if ((visitedBitmap = bitmap.BitmapIndex.GetBitmap(c)) != null) {
			bitmap.Or(visitedBitmap);
		}
		else if (cachedCommit.Equals(c)) {
			bitmap.Or(cachedBitmap);
		}
		else {
			bitmap.AddObject(c, Constants.ObjCommit);
			return true;
		}
		foreach (RevCommit p in c.Parents) {
			p.Add(RevFlag.Seen);
		}
		return false;
	}

	public sealed override RevFilter Clone() {
		throw new System.NotSupportedException();
	}

	public sealed override bool RequiresCommitBody() {
		return false;
	}
}
