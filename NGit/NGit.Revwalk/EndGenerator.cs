/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

internal class EndGenerator : Generator {
	[Sharpen.JavaName("INSTANCE")] internal static readonly EndGenerator Instance = new EndGenerator();

	private EndGenerator() : base(false) {
	}

	public override RevCommit Next() {
		return null;
	}

	internal override int OutputType() {
		return 0;
	}
}
