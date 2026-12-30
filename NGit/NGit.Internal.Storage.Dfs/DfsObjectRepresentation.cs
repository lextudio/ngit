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
using ObjectId = NGit.ObjectId;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

internal class DfsObjectRepresentation : StoredObjectRepresentation {
	internal readonly DfsPackFile pack;

	internal int format;

	internal long offset;

	internal long length;

	internal ObjectId baseId;

	internal DfsObjectRepresentation(DfsPackFile pack) {
		this.pack = pack;
	}

	public override int GetFormat() {
		return format;
	}

	public override int GetWeight() {
		return (int)JavaMath.Min(length, Integer.MAX_VALUE);
	}

	public override ObjectId GetDeltaBase() {
		return baseId;
	}

	public override bool WasDeltaAttempted() {
		switch (pack.GetPackDescription().GetPackSource().Ordinal()) {
		case 4 /* GC */:
		case 3 /* GC_PART */:
		case 6 /* GC_REST */:
		case 5 /* GC_REST_PART */:
			return true;
		default:
			return false;
		}
	}
}
