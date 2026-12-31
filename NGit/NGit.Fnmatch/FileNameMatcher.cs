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
using NoClosingBracketException = NGit.Errors.NoClosingBracketException;

/// <summary>
/// This class can be used to match filenames against fnmatch like patterns. It
/// is not thread save.
/// </summary>
/// <remarks>
/// <para>
/// Supported are the wildcard characters * and ? and groups with:
/// </para><list type="bullet">
/// <item><description>characters e.g. [abc]</description></item>
/// <item><description>ranges e.g. [a-z]</description></item>
/// <item><description>the following character classes
/// <list type="bullet">
/// <item><description>[:alnum:]</description></item>
/// <item><description>[:alpha:]</description></item>
/// <item><description>[:blank:]</description></item>
/// <item><description>[:cntrl:]</description></item>
/// <item><description>[:digit:]</description></item>
/// <item><description>[:graph:]</description></item>
/// <item><description>[:lower:]</description></item>
/// <item><description>[:print:]</description></item>
/// <item><description>[:punct:]</description></item>
/// <item><description>[:space:]</description></item>
/// <item><description>[:upper:]</description></item>
/// <item><description>[:word:]</description></item>
/// <item><description>[:xdigit:]</description></item>
/// </list>
/// e. g. [[:xdigit:]]</description></item>
/// </list>
/// Any character can be escaped by prepending it with a \
/// </remarks>
public class FileNameMatcher {
	[Sharpen.JavaName("EMPTY_HEAD_LIST")] internal static readonly List<IHead> EmptyHeadList = Collections.EmptyList<IHead>();

	private static readonly Pattern characterClassStartPattern = Pattern.Compile("\\[[.:=]");

	//$NON-NLS-1$
	private List<IHead> headsStartValue;

	private List<IHead> heads;

	/// <summary>
	/// {<c>extendStringToMatchByOneCharacter(char)</c> needs a list for the
	/// new heads, allocating a new array would be bad for the performance, as
	/// the method gets called very often.
	/// </summary>
	private List<IHead> listForLocalUseage;

	/// <param name="headsStartValue">must be a list which will never be modified.</param>
	private FileNameMatcher(List<IHead> headsStartValue) : this(headsStartValue, headsStartValue) {
	}

	/// <param name="headsStartValue">must be a list which will never be modified.</param>
	/// <param name="heads">
	/// a list which will be cloned and then used as current head
	///            list.
	/// </param>
	private FileNameMatcher(List<IHead> headsStartValue, List<IHead> heads) {
		this.headsStartValue = headsStartValue;
		this.heads = new ArrayList<IHead>(heads.Size());
		this.heads.AddAll(heads);
		this.listForLocalUseage = new ArrayList<IHead>(heads.Size());
	}

	/// <summary>Constructor for FileNameMatcher</summary>
	/// <param name="patternString">must contain a pattern which fnmatch would accept.</param>
	/// <param name="invalidWildgetCharacter">
	/// if this parameter isn't null then this character will not
	///            match at wildcards(* and ? are wildcards).
	/// </param>
	/// <exception cref="InvalidPatternException">if the patternString contains a invalid fnmatch pattern.</exception>
	public FileNameMatcher(string patternString, char? invalidWildgetCharacter) : this(CreateHeadsStartValues(patternString, invalidWildgetCharacter)) {
	}

	/// <summary>
	/// A Copy Constructor which creates a new
	/// <see cref="FileNameMatcher"/> with the same state and
	/// reset point like <c>other</c>.
	/// </summary>
	/// <param name="other">
	/// another <see cref="FileNameMatcher"/>
	///            instance.
	/// </param>
	public FileNameMatcher(FileNameMatcher other) : this(other.headsStartValue, other.heads) {
	}

	private static List<IHead> CreateHeadsStartValues(string patternString, char? invalidWildgetCharacter) {
		List<AbstractHead> allHeads = ParseHeads(patternString, invalidWildgetCharacter);
		List<IHead> nextHeadsSuggestion = new ArrayList<IHead>(2);
		nextHeadsSuggestion.Add(LastHead.Instance);
		for (int i = allHeads.Size() - 1; i >= 0; i--) {
			AbstractHead head = allHeads.Get(i);
			// explanation:
			// a and * of the pattern "a*b"
			// need *b as newHeads
			// that's why * extends the list for it self and it's left neighbor.
			if (head.IsStar) {
				nextHeadsSuggestion.Add(head);
				head.SetNewHeads(nextHeadsSuggestion);
			}
			else {
				head.SetNewHeads(nextHeadsSuggestion);
				nextHeadsSuggestion = new ArrayList<IHead>(2);
				nextHeadsSuggestion.Add(head);
			}
		}
		return nextHeadsSuggestion;
	}

	private static int FindGroupEnd(int indexOfStartBracket, string pattern) {
		int firstValidCharClassIndex = indexOfStartBracket + 1;
		int firstValidEndBracketIndex = indexOfStartBracket + 2;
		if (indexOfStartBracket + 1 >= pattern.Length) {
			throw new NoClosingBracketException(indexOfStartBracket, "[", "]", pattern);
		}
		if (pattern[firstValidCharClassIndex] == '!') {
			firstValidCharClassIndex++;
			firstValidEndBracketIndex++;
		}
		Matcher charClassStartMatcher = characterClassStartPattern.Matcher(Strings.Chars(pattern));
		int groupEnd = -1;
		while (groupEnd == -1) {
			int possibleGroupEnd = IndexOfUnescaped(pattern, ']', firstValidEndBracketIndex);
			if (possibleGroupEnd == -1) {
				throw new NoClosingBracketException(indexOfStartBracket, "[", "]", pattern);
			}
			//$NON-NLS-1$
			bool foundCharClass = charClassStartMatcher.Find(firstValidCharClassIndex);
			if (foundCharClass && charClassStartMatcher.Start() < possibleGroupEnd) {
				string classStart = charClassStartMatcher.Group(0);
				string classEnd = classStart[1] + "]";
				//$NON-NLS-1$
				int classStartIndex = charClassStartMatcher.Start();
				int classEndIndex = pattern.IndexOfOrdinal(classEnd, classStartIndex + 2);
				if (classEndIndex == -1) {
					throw new NoClosingBracketException(classStartIndex, classStart, classEnd, pattern);
				}
				firstValidCharClassIndex = classEndIndex + 2;
				firstValidEndBracketIndex = firstValidCharClassIndex;
			}
			else {
				groupEnd = possibleGroupEnd;
			}
		}
		return groupEnd;
	}

	private static List<AbstractHead> ParseHeads(string pattern, char? invalidWildgetCharacter) {
		int currentIndex = 0;
		List<AbstractHead> heads = new ArrayList<AbstractHead>();
		while (currentIndex < pattern.Length) {
			int groupStart = IndexOfUnescaped(pattern, '[', currentIndex);
			if (groupStart == -1) {
				string patternPart = pattern.Substring(currentIndex);
				heads.AddAll(CreateSimpleHeads(patternPart, invalidWildgetCharacter));
				currentIndex = pattern.Length;
			}
			else {
				string patternPart = pattern.SubstringTo(currentIndex, groupStart);
				heads.AddAll(CreateSimpleHeads(patternPart, invalidWildgetCharacter));
				int groupEnd = FindGroupEnd(groupStart, pattern);
				string groupPart = pattern.SubstringTo(groupStart + 1, groupEnd);
				heads.Add(new GroupHead(groupPart, pattern));
				currentIndex = groupEnd + 1;
			}
		}
		return heads;
	}

	private static List<AbstractHead> CreateSimpleHeads(string patternPart, char? invalidWildgetCharacter) {
		List<AbstractHead> heads = new ArrayList<AbstractHead>(patternPart.Length);
		bool escaped = false;
		for (int i = 0; i < patternPart.Length; i++) {
			char c = patternPart[i];
			if (escaped) {
				CharacterHead head = new CharacterHead(c);
				heads.Add(head);
				escaped = false;
			}
			else {
				switch (c) {
				case '*':
					{
						AbstractHead head = CreateWildCardHead(invalidWildgetCharacter, true);
						heads.Add(head);
						break;
					}
				case '?':
					{
						AbstractHead head = CreateWildCardHead(invalidWildgetCharacter, false);
						heads.Add(head);
						break;
					}
				case '\\':
					escaped = true;
					break;
				default:
					CharacterHead head_1 = new CharacterHead(c);
					heads.Add(head_1);
					break;
				}
			}
		}
		return heads;
	}

	private static AbstractHead CreateWildCardHead(char? invalidWildgetCharacter, bool star) {
		if (invalidWildgetCharacter != null) {
			return new RestrictedWildCardHead(invalidWildgetCharacter.CharValue(), star);
		}
		return new WildCardHead(star);
	}

	/// <param name="c">new character to append</param>
	/// <returns>true to continue, false if the matcher can stop appending</returns>
	private bool ExtendStringToMatchByOneCharacter(char c) {
		List<IHead> newHeads = listForLocalUseage;
		newHeads.Clear();
		List<IHead> lastAddedHeads = null;
		for (int i = 0; i < heads.Size(); i++) {
			IHead head = heads.Get(i);
			List<IHead> headsToAdd = head.GetNextHeads(c);
			// Why the next performance optimization isn't wrong:
			// Some times two heads return the very same list.
			// We save future effort if we don't add these heads again.
			// This is the case with the heads "a" and "*" of "a*b" which
			// both can return the list ["*","b"]
			if (headsToAdd != lastAddedHeads) {
				if (!headsToAdd.IsEmpty()) {
					newHeads.AddAll(headsToAdd);
				}
				lastAddedHeads = headsToAdd;
			}
		}
		listForLocalUseage = heads;
		heads = newHeads;
		return !newHeads.IsEmpty();
	}

	private static int IndexOfUnescaped(string searchString, char ch, int fromIndex) {
		for (int i = fromIndex; i < searchString.Length; i++) {
			char current = searchString[i];
			if (current == ch) {
				return i;
			}
			if (current == '\\') {
				i++;
			}
			// Skip the next char as it is escaped }
		}
		return -1;
	}

	/// <summary>Append to the string which is matched against the patterns of this class</summary>
	/// <param name="stringToMatch">
	/// extends the string which is matched against the patterns of
	///            this class.
	/// </param>
	public virtual void Append(string stringToMatch) {
		for (int i = 0; i < stringToMatch.Length; i++) {
			char c = stringToMatch[i];
			if (!ExtendStringToMatchByOneCharacter(c)) {
				break;
			}
		}
	}

	/// <summary>Resets this matcher to it's state right after construction.</summary>
	public virtual void Reset() {
		heads.Clear();
		heads.AddAll(headsStartValue);
	}

	/// <summary>
	/// Create a <see cref="FileNameMatcher"/> instance which
	/// uses the same pattern like this matcher, but has the current state of
	/// this matcher as reset and start point
	/// </summary>
	/// <returns>
	/// a <see cref="FileNameMatcher"/> instance which
	///         uses the same pattern like this matcher, but has the current
	///         state of this matcher as reset and start point.
	/// </returns>
	public virtual FileNameMatcher CreateMatcherForSuffix() {
		List<IHead> copyOfHeads = new ArrayList<IHead>(heads.Size());
		copyOfHeads.AddAll(heads);
		return new FileNameMatcher(copyOfHeads);
	}

	/// <summary>Whether the matcher matches</summary>
	/// <returns>whether the matcher matches</returns>
	public virtual bool IsMatch() {
		if (heads.IsEmpty()) {
			return false;
		}
		ListIterator<IHead> headIterator = heads.ListIterator(heads.Size());
		while (headIterator.HasPrevious()) {
			IHead head = headIterator.Previous();
			if (head == LastHead.Instance) {
				return true;
			}
		}
		return false;
	}

	/// <summary>Whether a match can be appended</summary>
	/// <returns>a boolean.</returns>
	public virtual bool CanAppendMatch() {
		foreach (IHead head in heads) {
			if (head != LastHead.Instance) {
				return true;
			}
		}
		return false;
	}
}
