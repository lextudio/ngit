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
using JGitText = NGit.Internal.JGitText;

internal abstract class AbstractHead : Head {
	private List<Head> newHeads = null;

	private readonly bool star;

	/*
	 * Whether the char matches
	 *
	 * @param c
	 *            a char.
	 * @return whether the char matches
	 */
	protected internal abstract bool Matches(char c);

	internal AbstractHead(bool star) {
		this.star = star;
	}

	/*
	 * Set {@link org.eclipse.jgit.fnmatch.Head}s which will not be modified.
	 *
	 * @param newHeads
	 *            a list of {@link org.eclipse.jgit.fnmatch.Head}s which will
	 *            not be modified.
	 */
	public void SetNewHeads(List<Head> newHeads) {
		if (this.newHeads != null) {
			throw new System.InvalidOperationException(JGitText.Get().propertyIsAlreadyNonNull);
		}
		this.newHeads = newHeads;
	}

	public virtual List<Head> GetNextHeads(char c) {
		if (Matches(c)) {
			return newHeads;
		}
		return FileNameMatcher.EMPTY_HEAD_LIST;
	}

	internal virtual bool IsStar() {
		return star;
	}
}
