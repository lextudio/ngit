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

/// <summary>A DfsPackFile available for reuse as-is.</summary>
public class DfsCachedPack : CachedPack {
	private readonly DfsPackFile pack;

	internal DfsCachedPack(DfsPackFile pack) {
		this.pack = pack;
	}

	/// <summary>Get pack file</summary>
	/// <value>the pack passed to the constructor</value>
	public virtual DfsPackFile PackFile => pack;

	/// <summary>Get the description of the pack.</summary>
	/// <value>the description of the pack.</value>
	public virtual DfsPackDescription PackDescription => pack.PackDescription;

	public override long ObjectCount => PackDescription.ObjectCount;

	public override long DeltaCount => PackDescription.DeltaCount;

	public override bool HasObject(ObjectToPack obj, StoredObjectRepresentation rep) {
		return ((DfsObjectRepresentation)rep).pack == pack;
	}

	internal virtual void CopyAsIs(PackOutputStream @out, DfsReader ctx) {
		pack.CopyPackAsIs(@out, ctx);
	}
}
