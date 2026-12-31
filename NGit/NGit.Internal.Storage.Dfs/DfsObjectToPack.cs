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

/// <summary><see cref="ObjectToPack"/> for <see cref="DfsObjDatabase"/>.</summary>
public class DfsObjectToPack : ObjectToPack {
	[Sharpen.JavaName("FLAG_FOUND")] private const int FlagFound = 1 << 0;

	/// <summary>Pack to reuse compressed data from, otherwise null.</summary>
	internal DfsPackFile pack;

	/// <summary>Offset of the object's header in <c>pack</c>.</summary>
	internal long offset;

	/// <summary>Length of the data section of the object.</summary>
	internal long length;

	internal DfsObjectToPack(AnyObjectId src, int type) : base(src, type) {
	}

	internal bool IsFound => IsExtendedFlag(FlagFound);

	internal void SetFound() {
		SetExtendedFlag(FlagFound);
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
