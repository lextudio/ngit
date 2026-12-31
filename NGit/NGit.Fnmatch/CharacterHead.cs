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

internal sealed class CharacterHead : AbstractHead {
	private readonly char expectedCharacter;

	/// <summary>Constructor for CharacterHead</summary>
	/// <param name="expectedCharacter">expected <c>char</c></param>
	internal CharacterHead(char expectedCharacter) : base(false) {
		this.expectedCharacter = expectedCharacter;
	}

	protected internal sealed override bool Matches(char c) {
		return c == expectedCharacter;
	}

	public override string ToString() {
		return Strings.ValueOf(expectedCharacter);
	}
}
