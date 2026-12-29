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
using BitmapIndex = NGit.BitmapIndex;
using Constants = NGit.Constants;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * A RevFilter that adds the visited commits to {@code bitmap} as a side effect.
 * <p>
 * When the walk hits a commit that is the same as {@code cachedCommit} or is
 * part of {@code bitmap}'s BitmapIndex, that entire bitmap is ORed into
 * {@code bitmap} and the commit and its parents are marked as SEEN so that the
 * walk does not have to visit its ancestors. This ensures the walk is very
 * short if there is good bitmap coverage.
 */
public class AddToBitmapWithCacheFilter : RevFilter {
	private readonly AnyObjectId cachedCommit;

	private readonly BitmapIndex.Bitmap cachedBitmap;

	private readonly BitmapIndex.BitmapBuilder bitmap;

	/*
	 * Create a filter with a cached BitmapCommit that adds visited commits to
	 * the given bitmap.
	 *
	 * @param cachedCommit
	 *            the cached commit
	 * @param cachedBitmap
	 *            the bitmap corresponds to {@code cachedCommit}}
	 * @param bitmap
	 *            bitmap to write visited commits to
	 */
	public AddToBitmapWithCacheFilter(AnyObjectId cachedCommit, BitmapIndex.Bitmap cachedBitmap, BitmapIndex.BitmapBuilder bitmap) {
		this.cachedCommit = cachedCommit;
		this.cachedBitmap = cachedBitmap;
		this.bitmap = bitmap;
	}

	public sealed override bool Include(RevWalk rw, RevCommit c) {
		BitmapIndex.Bitmap visitedBitmap;
		if (bitmap.Contains(c)) {
			// already included
		}
		else if ((visitedBitmap = bitmap.GetBitmapIndex().GetBitmap(c)) != null) {
			bitmap.Or(visitedBitmap);
		}
		else if (cachedCommit.Equals(c)) {
			bitmap.Or(cachedBitmap);
		}
		else {
			bitmap.AddObject(c, Constants.OBJ_COMMIT);
			return true;
		}
		foreach (RevCommit p in c.GetParents()) {
			p.Add(RevFlag.SEEN);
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
