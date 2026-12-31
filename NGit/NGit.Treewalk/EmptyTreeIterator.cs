/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;

/// <summary>Iterator over an empty tree (a directory with no files).</summary>
public class EmptyTreeIterator : AbstractTreeIterator {
	/// <summary>Create a new iterator with no parent.</summary>
	public EmptyTreeIterator() {
		// Create a root empty tree.
	}

	internal EmptyTreeIterator(AbstractTreeIterator p) : base(p) {
		pathLen = pathOffset;
	}

	/// <summary>Create an iterator for a subtree of an existing iterator.</summary>
	/// <param name="p">parent tree iterator.</param>
	/// <param name="childPath">
	/// path array to be used by the child iterator. This path must
	///            contain the path from the top of the walk to the first child
	///            and must end with a '/'.
	/// </param>
	/// <param name="childPathOffset">
	/// position within <c>childPath</c> where the child can
	///            insert its data. The value at
	///            <c>childPath[childPathOffset-1]</c> must be '/'.
	/// </param>
	/// <remarks>The caller is responsible for setting up the path of the child iterator.</remarks>
	public EmptyTreeIterator(AbstractTreeIterator p, byte[] childPath, int childPathOffset) : base(p, childPath, childPathOffset) {
		pathLen = childPathOffset - 1;
	}

	public override AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader) {
		return new EmptyTreeIterator(this);
	}

	public override bool HasId() {
		return false;
	}

	public override ObjectId GetEntryObjectId() {
		return ObjectId.ZeroId();
	}

	public override byte[] IdBuffer() {
		return AbstractTreeIterator.zeroid;
	}

	public override int IdOffset() {
		return 0;
	}

	public override void Reset() {
		// Do nothing.
	}

	public override bool First() {
		return true;
	}

	public override bool Eof() {
		return true;
	}

	public override void Next(int delta) {
		// Do nothing.
	}

	public override void Back(int delta) {
		// Do nothing.
	}

	public override void StopWalk() {
		if (parent != null) {
			parent.StopWalk();
		}
	}

	protected internal override bool NeedsStopWalk() {
		return parent != null && parent.NeedsStopWalk();
	}
}
