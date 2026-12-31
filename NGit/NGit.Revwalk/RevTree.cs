/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>A reference to a tree of subtrees/files.</summary>
public class RevTree : RevObject {
	/// <summary>Create a new tree reference.</summary>
	/// <param name="id">object name for the tree.</param>
	protected internal RevTree(AnyObjectId id) : base(id) {
	}

	public sealed override int Type => Constants.OBJ_TREE;

	internal override void ParseHeaders(RevWalk walk) {
		if (walk.reader.Has(this)) {
			flags |= RevObject.PARSED;
		}
		else {
			throw new MissingObjectException(this, Type);
		}
	}

	internal override void ParseBody(RevWalk walk) {
		if ((flags & RevObject.PARSED) == 0) {
			ParseHeaders(walk);
		}
	}
}
