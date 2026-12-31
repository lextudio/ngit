/*
 * Copyright (C) 2008, Florian Köberle <florianskarten@web.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Fnmatch;

using Sharpen;

internal sealed class LastHead : IHead {
	[Sharpen.JavaName("INSTANCE")] internal static readonly IHead Instance = new LastHead();

	/// <summary>Don't call this constructor, use <c>INSTANCE</c></summary>
	private LastHead() {
		// defined because of javadoc and visibility modifier.
	}

	public List<IHead> GetNextHeads(char c) {
		return FileNameMatcher.EmptyHeadList;
	}
}
