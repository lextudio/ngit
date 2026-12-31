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
using Constants = NGit.Constants;
using IBitmapIndex = NGit.IBitmapIndex;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// A RevFilter that adds the visited commits to <c>bitmap</c> as a side
/// effect.
/// </summary>
/// <remarks>
/// <para>
/// When the walk hits a commit that is part of <c>bitmap</c>'s
/// BitmapIndex, that entire bitmap is ORed into <c>bitmap</c> and the
/// commit and its parents are marked as SEEN so that the walk does not
/// have to visit its ancestors.  This ensures the walk is very short if
/// there is good bitmap coverage.
/// </para><para>
/// Commits named in <c>seen</c> are considered already seen.  If one is
/// encountered, that commit and its parents will be marked with the SEEN
/// flag to prevent the walk from visiting its ancestors.</para>
/// </remarks>
public class AddUnseenToBitmapFilter : RevFilter {
	private readonly IBitmapIndex.IBitmapBuilder seen;

	private readonly IBitmapIndex.IBitmapBuilder bitmap;

	/// <summary>
	/// Create a filter that adds visited commits to the given bitmap, but does not walk
	/// through the objects in <c>seen</c>.
	/// </summary>
	/// <param name="seen">objects that are already seen</param>
	/// <param name="bitmap">bitmap to write visited commits to</param>
	public AddUnseenToBitmapFilter(IBitmapIndex.IBitmapBuilder seen, IBitmapIndex.IBitmapBuilder bitmap) {
		this.seen = seen;
		this.bitmap = bitmap;
	}

	public sealed override bool Include(RevWalk walker, RevCommit cmit) {
		IBitmapIndex.IBitmap visitedBitmap;
		if (seen.Contains(cmit) || bitmap.Contains(cmit)) {
			// already seen or included
		}
		else if ((visitedBitmap = bitmap.BitmapIndex.GetBitmap(cmit)) != null) {
			bitmap.Or(visitedBitmap);
		}
		else {
			bitmap.AddObject(cmit, Constants.ObjCommit);
			return true;
		}
		foreach (RevCommit p in cmit.Parents) {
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
