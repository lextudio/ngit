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

/* {@link ObjectToPack} for {@link ObjectDirectory}. */
internal class LocalObjectToPack : ObjectToPack {
	/* Pack to reuse compressed data from, otherwise null. */
	internal Pack pack;

	/* Offset of the object's header in {@link #pack}. */
	internal long offset;

	/* Length of the data section of the object. */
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
