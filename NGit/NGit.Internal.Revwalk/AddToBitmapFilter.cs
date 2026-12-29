/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using BitmapIndex = NGit.BitmapIndex;
using Constants = NGit.Constants;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * A RevFilter that adds the visited commits to {@code bitmap} as a side
 * effect.
 * <p>
 * When the walk hits a commit that is part of {@code bitmap}'s
 * BitmapIndex, that entire bitmap is ORed into {@code bitmap} and the
 * commit and its parents are marked as SEEN so that the walk does not
 * have to visit its ancestors.  This ensures the walk is very short if
 * there is good bitmap coverage.
 */
public class AddToBitmapFilter : RevFilter {
	private readonly BitmapIndex.BitmapBuilder bitmap;

	/*
	 * Create a filter that adds visited commits to the given bitmap.
	 *
	 * @param bitmap bitmap to write visited commits to
	 */
	public AddToBitmapFilter(BitmapIndex.BitmapBuilder bitmap) {
		this.bitmap = bitmap;
	}

	public sealed override bool Include(RevWalk walker, RevCommit cmit) {
		BitmapIndex.Bitmap visitedBitmap;
		if (bitmap.Contains(cmit)) {
			// already included
		}
		else if ((visitedBitmap = bitmap.GetBitmapIndex().GetBitmap(cmit)) != null) {
			bitmap.Or(visitedBitmap);
		}
		else {
			bitmap.AddObject(cmit, Constants.OBJ_COMMIT);
			return true;
		}
		foreach (RevCommit p in cmit.GetParents()) {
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
