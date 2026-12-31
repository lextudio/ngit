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
using IBitmapIndex = NGit.IBitmapIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectFilter = NGit.Revwalk.Filter.ObjectFilter;
using ObjectId = NGit.ObjectId;

/// <summary>Helper class to do ObjectWalks with pack index bitmaps.</summary>
public sealed class BitmapWalker {
	private readonly ObjectWalk walker;

	private readonly IBitmapIndex bitmapIndex;

	private readonly IProgressMonitor pm;

	private long countOfBitmapIndexMisses;

	// Cached bitmap and commit to save walk time.
	private AnyObjectId prevCommit;

	private IBitmapIndex.IBitmap prevBitmap;

	/// <summary>Create a BitmapWalker.</summary>
	/// <param name="walker">walker to use when traversing the object graph.</param>
	/// <param name="bitmapIndex">index to obtain bitmaps from.</param>
	/// <param name="pm">progress monitor to report progress on.</param>
	public BitmapWalker(ObjectWalk walker, IBitmapIndex bitmapIndex, IProgressMonitor pm) {
		this.walker = walker;
		this.bitmapIndex = bitmapIndex;
		this.pm = (pm == null) ? NullProgressMonitor.Instance : pm;
	}

	/// <summary>Set the cached commit for the walker.</summary>
	/// <param name="prevCommit">the cached commit.</param>
	public void SetPrevCommit(AnyObjectId prevCommit) {
		this.prevCommit = prevCommit;
	}

	/// <summary>Set the bitmap associated with the cached commit for the walker.</summary>
	/// <param name="prevBitmap">the bitmap associated with the cached commit.</param>
	public void SetPrevBitmap(IBitmapIndex.IBitmap prevBitmap) {
		this.prevBitmap = prevBitmap;
	}

	/// <summary>
	/// Return the number of objects that had to be walked because they were not covered by a
	/// bitmap.
	/// </summary>
	/// <value>
	/// the number of objects that had to be walked because they were not covered by a
	///     bitmap.
	/// </value>
	public long CountOfBitmapIndexMisses => countOfBitmapIndexMisses;

	/// <summary>Return, as a bitmap, the objects reachable from the objects in start.</summary>
	/// <param name="start">the objects to start the object traversal from.</param>
	/// <param name="seen">the objects to skip if encountered during traversal.</param>
	/// <param name="ignoreMissing">true to ignore missing objects, false otherwise.</param>
	/// <returns>as a bitmap, the objects reachable from the objects in start.</returns>
	/// <exception cref="MissingObjectException">
	/// the object supplied is not available from the object
	///             database. This usually indicates the supplied object is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupAny"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually the type of the instance
	///             passed in. This usually indicates the caller used the wrong
	///             type in a
	///             <see cref="RevWalk.LookupAny"/>
	///             call.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public IBitmapIndex.IBitmapBuilder FindObjects(Iterable<ObjectId> start, IBitmapIndex.IBitmapBuilder seen, bool ignoreMissing) {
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
		IBitmapIndex.IBitmapBuilder result = bitmapIndex.NewBitmapBuilder();
		foreach (ObjectId obj in start) {
			IBitmapIndex.IBitmap bitmap = bitmapIndex.GetBitmap(obj);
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

	private IBitmapIndex.IBitmapBuilder FindObjectsWalk(Iterable<ObjectId> start, IBitmapIndex.IBitmapBuilder seen, bool ignoreMissingStart) {
		walker.Reset();
		IBitmapIndex.IBitmapBuilder bitmapResult = bitmapIndex.NewBitmapBuilder();
		foreach (ObjectId obj in start) {
			IBitmapIndex.IBitmap bitmap = bitmapIndex.GetBitmap(obj);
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
				walker.RevFilter = new AddToBitmapWithCacheFilter(prevCommit, prevBitmap, bitmapResult);
			}
			else if (seen == null) {
				walker.RevFilter = new AddToBitmapFilter(bitmapResult);
			}
			else {
				walker.RevFilter = new AddUnseenToBitmapFilter(seen, bitmapResult);
			}
			walker.ObjectFilter = new BitmapWalker.BitmapObjectFilter(bitmapResult);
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
				bitmapResult.AddObject(ro, ro.Type);
				pm.Update(1);
			}
		}
		return bitmapResult;
	}

	/// <summary>Filter that excludes objects already in the given bitmap.</summary>
	internal class BitmapObjectFilter : ObjectFilter {
		internal readonly IBitmapIndex.IBitmapBuilder bitmap;

		internal BitmapObjectFilter(IBitmapIndex.IBitmapBuilder bitmap) {
			this.bitmap = bitmap;
		}

		public sealed override bool Include(ObjectWalk walker, AnyObjectId objid) {
			return !bitmap.Contains(objid);
		}
	}
}
