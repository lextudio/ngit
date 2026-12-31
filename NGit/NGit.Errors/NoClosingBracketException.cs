/*
 * Copyright (C) 2008, Florian Köberle <florianskarten@web.de>
 * Copyright (C) 2009, Vasyl' Vavrychuk <vvavrychuk@gmail.com>
 * Copyright (C) 2009, Yann Simon <yann.simon.fr@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Thrown when a pattern contains a character group which is open to the right
/// side or a character class which is open to the right side.
/// </summary>
public class NoClosingBracketException : InvalidPatternException {
	/// <summary>Constructor for NoClosingBracketException</summary>
	/// <param name="indexOfOpeningBracket">the position of the [ character which has no ] character.</param>
	/// <param name="openingBracket">the unclosed bracket.</param>
	/// <param name="closingBracket">the missing closing bracket.</param>
	/// <param name="pattern">the invalid pattern.</param>
	public NoClosingBracketException(int indexOfOpeningBracket, string openingBracket, string closingBracket, string pattern) : base(CreateMessage(indexOfOpeningBracket, openingBracket, closingBracket), pattern) {
	}

	private static string CreateMessage(int indexOfOpeningBracket, string openingBracket, string closingBracket) {
		return MessageFormat.Format(JGitText.Get().noClosingBracket, closingBracket, openingBracket, Integer.ValueOf(indexOfOpeningBracket));
	}
}
