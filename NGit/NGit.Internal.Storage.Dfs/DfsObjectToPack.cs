/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

/* {@link ObjectToPack} for {@link DfsObjDatabase}. */
public class DfsObjectToPack : ObjectToPack {
	private const int FLAG_FOUND = 1 << 0;

	/* Pack to reuse compressed data from, otherwise null. */
	internal DfsPackFile pack;

	/* Offset of the object's header in {@link #pack}. */
	internal long offset;

	/* Length of the data section of the object. */
	internal long length;

	internal DfsObjectToPack(AnyObjectId src, int type) : base(src, type) {
	}

	internal bool IsFound() {
		return IsExtendedFlag(FLAG_FOUND);
	}

	internal void SetFound() {
		SetExtendedFlag(FLAG_FOUND);
	}

	protected internal override void ClearReuseAsIs() {
		base.ClearReuseAsIs();
		pack = null;
	}

	public override void Select(StoredObjectRepresentation @ref) {
		DfsObjectRepresentation ptr = (DfsObjectRepresentation)@ref;
		this.pack = ptr.pack;
		this.offset = ptr.offset;
		this.length = ptr.length;
	}
}
