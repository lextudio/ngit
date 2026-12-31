/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using Constants = NGit.Constants;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using ObjectReader = NGit.ObjectReader;

/// <summary>
/// Iterate and update a <see cref="DirCache"/> as part of a
/// <c>TreeWalk</c>.
/// </summary>
/// <remarks>
/// <para>
/// Like <see cref="DirCacheIterator"/> this iterator allows
/// a DirCache to be used in parallel with other sorts of iterators in a
/// TreeWalk. However any entry which appears in the source DirCache and which is
/// skipped by the TreeFilter is automatically copied into
/// <see cref="DirCacheBuilder"/>, thus retaining it in the
/// newly updated index.
/// </para><para>
/// This iterator is suitable for update processes, or even a simple delete
/// algorithm. For example deleting a path:
///
/// <code>
/// final DirCache dirc = db.lockDirCache();
/// final DirCacheBuilder edit = dirc.builder();
///
/// final TreeWalk walk = new TreeWalk(db);
/// walk.reset();
/// walk.setRecursive(true);
/// walk.setFilter(PathFilter.create(&quot;name/to/remove&quot;));
/// walk.addTree(new DirCacheBuildIterator(edit));
///
/// while (walk.next())
/// 	; // do nothing on a match as we want to remove matches
/// edit.commit();
/// </code></para>
/// </remarks>
public class DirCacheBuildIterator : DirCacheIterator {
	private readonly DirCacheBuilder builder;

	/// <summary>Create a new iterator for an already loaded DirCache instance.</summary>
	/// <param name="dcb">
	/// the cache builder for the cache to walk. The cache must be
	///            already loaded into memory.
	/// </param>
	/// <remarks>
	/// The iterator implementation may copy part of the cache's data during
	/// construction, so the cache must be read in prior to creating the
	/// iterator.
	/// </remarks>
	public DirCacheBuildIterator(DirCacheBuilder dcb) : base(dcb.DirCache) {
		builder = dcb;
	}

	internal DirCacheBuildIterator(DirCacheBuildIterator p, DirCacheTree dct) : base(p, dct) {
		builder = p.builder;
	}

	public override AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader) {
		if (currentSubtree == null) {
			throw new IncorrectObjectTypeException(GetEntryObjectId(), Constants.TYPE_TREE);
		}
		return new DirCacheBuildIterator(this, currentSubtree);
	}

	public override void Skip() {
		if (currentSubtree != null) {
			builder.Keep(ptr, currentSubtree.EntrySpan);
		}
		else {
			builder.Keep(ptr, 1);
		}
		Next(1);
	}

	public override void StopWalk() {
		int cur = ptr;
		int cnt = cache.EntryCount;
		if (cur < cnt) {
			builder.Keep(cur, cnt - cur);
		}
	}

	protected internal override bool NeedsStopWalk() {
		return ptr < cache.EntryCount;
	}
}
