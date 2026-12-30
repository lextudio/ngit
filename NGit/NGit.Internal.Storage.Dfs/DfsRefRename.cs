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
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;

internal sealed class DfsRefRename : RefRename {
	internal DfsRefRename(RefUpdate src, RefUpdate dst) : base(src, dst) {
	}

	protected internal override RefUpdate.Result DoRename() {
		// TODO Correctly handle renaming foo/bar to foo.
		// TODO Batch these together into one log update.
		destination.SetExpectedOldObjectId(ObjectId.ZeroId());
		destination.SetNewObjectId(source.GetRef().GetObjectId());
		switch (destination.Update().Ordinal()) {
		case 3 /* NEW */:
			source.Delete();
			return RefUpdate.Result.RENAMED;
		default:
			return destination.GetResult();
		}
	}
}
