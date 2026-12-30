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
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

/*
 * A DfsPackFile available for reuse as-is.
 */
public class DfsCachedPack : CachedPack {
	private readonly DfsPackFile pack;

	internal DfsCachedPack(DfsPackFile pack) {
		this.pack = pack;
	}

	/*
	 * Get pack file
	 *
	 * @return the pack passed to the constructor
	 */
	public virtual DfsPackFile GetPackFile() {
		return pack;
	}

	/*
	 * Get the description of the pack.
	 *
	 * @return the description of the pack.
	 */
	public virtual DfsPackDescription GetPackDescription() {
		return pack.GetPackDescription();
	}

	public override long GetObjectCount() {
		return GetPackDescription().GetObjectCount();
	}

	public override long GetDeltaCount() {
		return GetPackDescription().GetDeltaCount();
	}

	public override bool HasObject(ObjectToPack obj, StoredObjectRepresentation rep) {
		return ((DfsObjectRepresentation)rep).pack == pack;
	}

	internal virtual void CopyAsIs(PackOutputStream @out, DfsReader ctx) {
		pack.CopyPackAsIs(@out, ctx);
	}
}
