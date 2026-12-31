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

[Sharpen.JavaName("Head")]
internal interface IHead {
	/// <summary>Get the character which decides which heads are returned</summary>
	/// <param name="c">the character which decides which heads are returned.</param>
	/// <returns>a list of heads based on the input.</returns>
	List<IHead> GetNextHeads(char c);
}

internal sealed class HeadLambda(System.Func<char, List<IHead>> body) : IHead {
	public List<IHead> GetNextHeads(char a0) {
		return body(a0);
	}
}
