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

/*
 * Thrown when a pattern contains a character group which is open to the right
 * side or a character class which is open to the right side.
 */
public class NoClosingBracketException : InvalidPatternException {
	/*
	 * Constructor for NoClosingBracketException
	 *
	 * @param indexOfOpeningBracket
	 *            the position of the [ character which has no ] character.
	 * @param openingBracket
	 *            the unclosed bracket.
	 * @param closingBracket
	 *            the missing closing bracket.
	 * @param pattern
	 *            the invalid pattern.
	 */
	public NoClosingBracketException(int indexOfOpeningBracket, string openingBracket, string closingBracket, string pattern) : base(CreateMessage(indexOfOpeningBracket, openingBracket, closingBracket), pattern) {
	}

	private static string CreateMessage(int indexOfOpeningBracket, string openingBracket, string closingBracket) {
		return MessageFormat.Format(JGitText.Get().noClosingBracket, closingBracket, openingBracket, Integer.ValueOf(indexOfOpeningBracket));
	}
}
