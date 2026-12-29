/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using ReflogEntry = NGit.ReflogEntry;

/* Empty {@link LogCursor} with no results. */
internal class EmptyLogCursor : LogCursor {
	public override bool Next() {
		return false;
	}

	public override string GetRefName() {
		return null;
	}

	public override long GetUpdateIndex() {
		return 0;
	}

	public override ReflogEntry GetReflogEntry() {
		return null;
	}

	public override void Close() {
		// Do nothing.
	}
}
