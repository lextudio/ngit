/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AddToBitmapFilter = NGit.Internal.Revwalk.AddToBitmapFilter;
using AddToBitmapWithCacheFilter = NGit.Internal.Revwalk.AddToBitmapWithCacheFilter;
using AddUnseenToBitmapFilter = NGit.Internal.Revwalk.AddUnseenToBitmapFilter;
using AnyObjectId = NGit.AnyObjectId;
using BitmapIndex = NGit.BitmapIndex;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectFilter = NGit.Revwalk.Filter.ObjectFilter;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;

/*
 * Helper class to do ObjectWalks with pack index bitmaps.
 *
 * @since 4.10
 */
public sealed class BitmapWalker {
	private readonly ObjectWalk walker;

	private readonly BitmapIndex bitmapIndex;

	private readonly ProgressMonitor pm;

	private long countOfBitmapIndexMisses;

	// Cached bitmap and commit to save walk time.
	private AnyObjectId prevCommit;

	private BitmapIndex.Bitmap prevBitmap;

	/*
	 * Create a BitmapWalker.
	 *
	 * @param walker
	 *            walker to use when traversing the object graph.
	 * @param bitmapIndex
	 *            index to obtain bitmaps from.
	 * @param pm
	 *            progress monitor to report progress on.
	 */
	public BitmapWalker(ObjectWalk walker, BitmapIndex bitmapIndex, ProgressMonitor pm) {
		this.walker = walker;
		this.bitmapIndex = bitmapIndex;
		this.pm = (pm == null) ? NullProgressMonitor.INSTANCE : pm;
	}

	/*
	 * Set the cached commit for the walker.
	 *
	 * @param prevCommit
	 *            the cached commit.
	 * @since 5.8
	 */
	public void SetPrevCommit(AnyObjectId prevCommit) {
		this.prevCommit = prevCommit;
	}

	/*
	 * Set the bitmap associated with the cached commit for the walker.
	 *
	 * @param prevBitmap
	 *            the bitmap associated with the cached commit.
	 * @since 5.8
	 */
	public void SetPrevBitmap(BitmapIndex.Bitmap prevBitmap) {
		this.prevBitmap = prevBitmap;
	}

	/*
	 * Return the number of objects that had to be walked because they were not covered by a
	 * bitmap.
	 *
	 * @return the number of objects that had to be walked because they were not covered by a
	 *     bitmap.
	 */
	public long GetCountOfBitmapIndexMisses() {
		return countOfBitmapIndexMisses;
	}

	/*
	 * Return, as a bitmap, the objects reachable from the objects in start.
	 *
	 * @param start
	 *            the objects to start the object traversal from.
	 * @param seen
	 *            the objects to skip if encountered during traversal.
	 * @param ignoreMissing
	 *            true to ignore missing objects, false otherwise.
	 * @return as a bitmap, the objects reachable from the objects in start.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object supplied is not available from the object
	 *             database. This usually indicates the supplied object is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually the type of the instance
	 *             passed in. This usually indicates the caller used the wrong
	 *             type in a
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}
	 *             call.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public BitmapIndex.BitmapBuilder FindObjects(Iterable<ObjectId> start, BitmapIndex.BitmapBuilder seen, bool ignoreMissing) {
		if (!ignoreMissing) {
			return FindObjectsWalk(start, seen, false);
		}
		try {
			return FindObjectsWalk(start, seen, true);
		}
		catch (MissingObjectException ignore) {
			// An object reachable from one of the "start"s is missing.
			// Walk from the "start"s one at a time so it can be excluded.
		}
		BitmapIndex.BitmapBuilder result = bitmapIndex.NewBitmapBuilder();
		foreach (ObjectId obj in start) {
			BitmapIndex.Bitmap bitmap = bitmapIndex.GetBitmap(obj);
			if (bitmap != null) {
				result.Or(bitmap);
			}
		}
		foreach (ObjectId obj in start) {
			if (result.Contains(obj)) {
				continue;
			}
			try {
				result.Or(FindObjectsWalk(Arrays.AsList<ObjectId>(obj), result, false));
			}
			catch (MissingObjectException ignore) {
				// An object reachable from this "start" is missing.
				//
				// This can happen when the client specified a "have" line
				// pointing to an object that is present but unreachable:
				// "git prune" and "git fsck" only guarantee that the object
				// database will continue to contain all objects reachable
				// from a ref and does not guarantee connectivity for other
				// objects in the object database.
				//
				// In this situation, skip the relevant "start" and move on
				// to the next one.
				//
				// TODO(czhen): Make findObjectsWalk resume the walk instead
				// once RevWalk and ObjectWalk support that.
			}
		}
		return result;
	}

	private BitmapIndex.BitmapBuilder FindObjectsWalk(Iterable<ObjectId> start, BitmapIndex.BitmapBuilder seen, bool ignoreMissingStart) {
		walker.Reset();
		BitmapIndex.BitmapBuilder bitmapResult = bitmapIndex.NewBitmapBuilder();
		foreach (ObjectId obj in start) {
			BitmapIndex.Bitmap bitmap = bitmapIndex.GetBitmap(obj);
			if (bitmap != null) {
				bitmapResult.Or(bitmap);
			}
		}
		bool marked = false;
		foreach (ObjectId obj in start) {
			try {
				if (!bitmapResult.Contains(obj)) {
					walker.MarkStart(walker.ParseAny(obj));
					marked = true;
				}
			}
			catch (MissingObjectException e) {
				if (ignoreMissingStart) {
					continue;
				}
				throw e;
			}
		}
		if (marked) {
			if (prevCommit != null) {
				walker.SetRevFilter(new AddToBitmapWithCacheFilter(prevCommit, prevBitmap, bitmapResult));
			}
			else if (seen == null) {
				walker.SetRevFilter(new AddToBitmapFilter(bitmapResult));
			}
			else {
				walker.SetRevFilter(new AddUnseenToBitmapFilter(seen, bitmapResult));
			}
			walker.SetObjectFilter(new BitmapWalker.BitmapObjectFilter(bitmapResult));
			while (walker.Next() != null) {
				// Iterate through all of the commits. The BitmapRevFilter does
				// the work.
				//
				// filter.include returns true for commits that do not have
				// a bitmap in bitmapIndex and are not reachable from a
				// bitmap in bitmapIndex encountered earlier in the walk.
				// Thus the number of commits returned by next() measures how
				// much history was traversed without being able to make use
				// of bitmaps.
				pm.Update(1);
				countOfBitmapIndexMisses++;
			}
			RevObject ro;
			while ((ro = walker.NextObject()) != null) {
				bitmapResult.AddObject(ro, ro.GetType());
				pm.Update(1);
			}
		}
		return bitmapResult;
	}

	/*
	 * Filter that excludes objects already in the given bitmap.
	 */
	internal class BitmapObjectFilter : ObjectFilter {
		internal readonly BitmapIndex.BitmapBuilder bitmap;

		internal BitmapObjectFilter(BitmapIndex.BitmapBuilder bitmap) {
			this.bitmap = bitmap;
		}

		public sealed override bool Include(ObjectWalk walker, AnyObjectId objid) {
			return !bitmap.Contains(objid);
		}
	}
}
