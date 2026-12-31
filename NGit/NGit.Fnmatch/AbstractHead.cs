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

internal abstract class AbstractHead : IHead {
	private List<IHead> newHeads = null;

	private readonly bool star;

	/// <summary>Whether the char matches</summary>
	/// <param name="c">a char.</param>
	/// <returns>whether the char matches</returns>
	protected internal abstract bool Matches(char c);

	internal AbstractHead(bool star) {
		this.star = star;
	}

	/// <summary>Set <see cref="IHead"/>s which will not be modified.</summary>
	/// <param name="newHeads">
	/// a list of <see cref="IHead"/>s which will
	///            not be modified.
	/// </param>
	public void SetNewHeads(List<IHead> newHeads) {
		if (this.newHeads != null) {
			throw new System.InvalidOperationException(JGitText.Get().propertyIsAlreadyNonNull);
		}
		this.newHeads = newHeads;
	}

	public virtual List<IHead> GetNextHeads(char c) {
		if (Matches(c)) {
			return newHeads;
		}
		return FileNameMatcher.EmptyHeadList;
	}

	internal virtual bool IsStar => star;
}
