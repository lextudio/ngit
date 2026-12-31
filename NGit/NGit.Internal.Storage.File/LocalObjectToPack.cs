/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

/// <summary><see cref="ObjectToPack"/> for <see cref="ObjectDirectory"/>.</summary>
internal class LocalObjectToPack : ObjectToPack {
	/// <summary>Pack to reuse compressed data from, otherwise null.</summary>
	internal Pack pack;

	/// <summary>Offset of the object's header in <c>pack</c>.</summary>
	internal long offset;

	/// <summary>Length of the data section of the object.</summary>
	internal long length;

	internal LocalObjectToPack(AnyObjectId src, int type) : base(src, type) {
	}

	protected internal override void ClearReuseAsIs() {
		base.ClearReuseAsIs();
		pack = null;
	}

	public override void Select(StoredObjectRepresentation @ref) {
		LocalObjectRepresentation ptr = (LocalObjectRepresentation)@ref;
		this.pack = ptr.pack;
		this.offset = ptr.offset;
		this.length = ptr.length;
	}
}
