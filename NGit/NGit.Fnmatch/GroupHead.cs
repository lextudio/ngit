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
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using JGitText = NGit.Internal.JGitText;

internal sealed class GroupHead : AbstractHead {
	private readonly List<GroupHead.ICharacterPattern> characterClasses;

	[Sharpen.JavaName("REGEX_PATTERN")] private static readonly Pattern RegexPattern = Pattern.Compile("([^-][-][^-]|\\[[.:=].*?[.:=]\\])");

	//$NON-NLS-1$
	private readonly bool inverse;

	internal GroupHead(string pattern, string wholePattern) : base(false) {
		this.characterClasses = new ArrayList<GroupHead.ICharacterPattern>();
		this.inverse = pattern.StartsWithOrdinal("!");
		//$NON-NLS-1$
		if (inverse) {
			pattern = pattern.Substring(1);
		}
		Matcher matcher = RegexPattern.Matcher(Strings.Chars(pattern));
		while (matcher.Find()) {
			string characterClass = matcher.Group(0);
			if (characterClass.Length == 3 && characterClass[1] == '-') {
				char start = characterClass[0];
				char end = characterClass[2];
				characterClasses.Add(new GroupHead.CharacterRange(start, end));
			}
			else if (characterClass.Equals("[:alnum:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.LetterPattern.Instance);
				characterClasses.Add(GroupHead.DigitPattern.Instance);
			}
			else if (characterClass.Equals("[:alpha:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.LetterPattern.Instance);
			}
			else if (characterClass.Equals("[:blank:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.OneCharacterPattern(' '));
				characterClasses.Add(new GroupHead.OneCharacterPattern('\t'));
			}
			else if (characterClass.Equals("[:cntrl:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.CharacterRange('\u0000', '\u001f'));
				characterClasses.Add(new GroupHead.OneCharacterPattern('\u007f'));
			}
			else if (characterClass.Equals("[:digit:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.DigitPattern.Instance);
			}
			else if (characterClass.Equals("[:graph:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.CharacterRange('!', '~'));
				characterClasses.Add(GroupHead.LetterPattern.Instance);
				characterClasses.Add(GroupHead.DigitPattern.Instance);
			}
			else if (characterClass.Equals("[:lower:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.LowerPattern.Instance);
			}
			else if (characterClass.Equals("[:print:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.CharacterRange(' ', '~'));
				characterClasses.Add(GroupHead.LetterPattern.Instance);
				characterClasses.Add(GroupHead.DigitPattern.Instance);
			}
			else if (characterClass.Equals("[:punct:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.PunctPattern.Instance);
			}
			else if (characterClass.Equals("[:space:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.WhitespacePattern.Instance);
			}
			else if (characterClass.Equals("[:upper:]")) {
				//$NON-NLS-1$
				characterClasses.Add(GroupHead.UpperPattern.Instance);
			}
			else if (characterClass.Equals("[:xdigit:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.CharacterRange('0', '9'));
				characterClasses.Add(new GroupHead.CharacterRange('a', 'f'));
				characterClasses.Add(new GroupHead.CharacterRange('A', 'F'));
			}
			else if (characterClass.Equals("[:word:]")) {
				//$NON-NLS-1$
				characterClasses.Add(new GroupHead.OneCharacterPattern('_'));
				characterClasses.Add(GroupHead.LetterPattern.Instance);
				characterClasses.Add(GroupHead.DigitPattern.Instance);
			}
			else {
				string message = MessageFormat.Format(JGitText.Get().characterClassIsNotSupported, characterClass);
				throw new InvalidPatternException(message, wholePattern);
			}
			pattern = matcher.ReplaceFirst("");
			//$NON-NLS-1$
			matcher.Reset(Strings.Chars(pattern));
		}
		// pattern contains now no ranges
		for (int i = 0; i < pattern.Length; i++) {
			char c = pattern[i];
			characterClasses.Add(new GroupHead.OneCharacterPattern(c));
		}
	}

	protected internal sealed override bool Matches(char c) {
		foreach (GroupHead.ICharacterPattern pattern in characterClasses) {
			if (pattern.Matches(c)) {
				return !inverse;
			}
		}
		return inverse;
	}

	[Sharpen.JavaName("CharacterPattern")]
	internal interface ICharacterPattern {
		/// <param name="c">the character to test</param>
		/// <returns>returns true if the character matches a pattern.</returns>
		bool Matches(char c);
	}

	internal sealed class CharacterPatternLambda(System.Func<char, bool> body) : ICharacterPattern {
		public bool Matches(char a0) {
			return body(a0);
		}
	}

	internal sealed class CharacterRange : GroupHead.ICharacterPattern {
		internal readonly char start;

		internal readonly char end;

		internal CharacterRange(char start, char end) {
			this.start = start;
			this.end = end;
		}

		public bool Matches(char c) {
			return start <= c && c <= end;
		}
	}

	internal sealed class DigitPattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.DigitPattern Instance = new GroupHead.DigitPattern();

		public bool Matches(char c) {
			return Character.IsDigit(c);
		}
	}

	internal sealed class LetterPattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.LetterPattern Instance = new GroupHead.LetterPattern();

		public bool Matches(char c) {
			return Character.IsLetter(c);
		}
	}

	internal sealed class LowerPattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.LowerPattern Instance = new GroupHead.LowerPattern();

		public bool Matches(char c) {
			return Character.IsLowerCase(c);
		}
	}

	internal sealed class UpperPattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.UpperPattern Instance = new GroupHead.UpperPattern();

		public bool Matches(char c) {
			return Character.IsUpperCase(c);
		}
	}

	internal sealed class WhitespacePattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.WhitespacePattern Instance = new GroupHead.WhitespacePattern();

		public bool Matches(char c) {
			return Character.IsWhitespace(c);
		}
	}

	internal sealed class OneCharacterPattern : GroupHead.ICharacterPattern {
		internal char expectedCharacter;

		internal OneCharacterPattern(char c) {
			this.expectedCharacter = c;
		}

		public bool Matches(char c) {
			return this.expectedCharacter == c;
		}
	}

	internal sealed class PunctPattern : GroupHead.ICharacterPattern {
		[Sharpen.JavaName("INSTANCE")] internal static readonly GroupHead.PunctPattern Instance = new GroupHead.PunctPattern();

		internal static string punctCharacters = "-!\"#$%&'()*+,./:;<=>?@[\\]_`{|}~";

		//$NON-NLS-1$
		public bool Matches(char c) {
			return punctCharacters.IndexOfOrdinal(c) != -1;
		}
	}
}
