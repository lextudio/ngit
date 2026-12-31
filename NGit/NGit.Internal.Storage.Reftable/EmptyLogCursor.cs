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
using IReflogEntry = NGit.IReflogEntry;

/// <summary>Empty <see cref="LogCursor"/> with no results.</summary>
internal class EmptyLogCursor : LogCursor {
	public override bool Next() {
		return false;
	}

	public override string RefName => null;

	public override long UpdateIndex => 0;

	public override IReflogEntry ReflogEntry => null;

	public override void Close() {
		// Do nothing.
	}
}
