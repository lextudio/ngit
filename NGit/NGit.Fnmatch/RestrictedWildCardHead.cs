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

internal sealed class RestrictedWildCardHead : AbstractHead {
	private readonly char excludedCharacter;

	internal RestrictedWildCardHead(char excludedCharacter, bool star) : base(star) {
		this.excludedCharacter = excludedCharacter;
	}

	protected internal sealed override bool Matches(char c) {
		return c != excludedCharacter;
	}

	public override string ToString() {
		return IsStar() ? "*" : "?";
		//$NON-NLS-1$ //$NON-NLS-2$
	}
}
