/*
 * Copyright (C) 2010, 2017 Red Hat Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;
using FastIgnoreRule = NGit.Ignore.FastIgnoreRule;
using IMatcher = NGit.Ignore.IMatcher;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using PathMatcher = NGit.Ignore.Internal.PathMatcher;

/*
 * A single attributes rule corresponding to one line in a .gitattributes file.
 *
 * Inspiration from: {@link org.eclipse.jgit.ignore.FastIgnoreRule}
 *
 * @since 3.7
 */
public class AttributesRule {
	/*
	 * regular expression for splitting attributes - space, tab and \r (the C
	 * implementation oddly enough allows \r between attributes)
	 * */
	private const string ATTRIBUTES_SPLIT_REGEX = "[ \t\r]";

	//$NON-NLS-1$
	private static List<Attribute> ParseAttributes(string attributesLine) {
		// the C implementation oddly enough allows \r between attributes too.
		ArrayList<Attribute> result = new ArrayList<Attribute>();
		foreach (string attribute_each in attributesLine.SplitRegex(ATTRIBUTES_SPLIT_REGEX)) {
			string attribute = attribute_each;
			attribute = attribute.TrimAscii();
			if (attribute.Length == 0) {
				continue;
			}
			if (attribute.StartsWithOrdinal("-")) {
				//$NON-NLS-1$
				if (attribute.Length > 1) {
					result.Add(new Attribute(attribute.Substring(1), Attribute.State.UNSET));
				}
				continue;
			}
			if (attribute.StartsWithOrdinal("!")) {
				//$NON-NLS-1$
				if (attribute.Length > 1) {
					result.Add(new Attribute(attribute.Substring(1), Attribute.State.UNSPECIFIED));
				}
				continue;
			}
			int equalsIndex = attribute.IndexOfOrdinal('=');
			if (equalsIndex == -1) {
				result.Add(new Attribute(attribute, Attribute.State.SET));
			}
			else {
				string attributeKey = attribute.SubstringTo(0, equalsIndex);
				if (attributeKey.Length > 0) {
					string attributeValue = attribute.Substring(equalsIndex + 1);
					result.Add(new Attribute(attributeKey, attributeValue));
				}
			}
		}
		return result;
	}

	private readonly string pattern;

	private readonly List<Attribute> attributes;

	private readonly bool nameOnly;

	private readonly bool dirOnly;

	private readonly IMatcher matcher;

	/*
	 * Create a new attribute rule with the given pattern. Assumes that the
	 * pattern is already trimmed.
	 *
	 * @param pattern
	 *            Base pattern for the attributes rule. This pattern will be
	 *            parsed to generate rule parameters. It can not be
	 *            <code>null</code>.
	 * @param attributes
	 *            the rule attributes. This string will be parsed to read the
	 *            attributes.
	 */
	public AttributesRule(string pattern, string attributes) {
		this.attributes = ParseAttributes(attributes);
		if (pattern.EndsWithOrdinal("/")) {
			//$NON-NLS-1$
			pattern = pattern.SubstringTo(0, pattern.Length - 1);
			dirOnly = true;
		}
		else {
			dirOnly = false;
		}
		int slashIndex = pattern.IndexOfOrdinal('/');
		if (slashIndex < 0) {
			nameOnly = true;
		}
		else if (slashIndex == 0) {
			nameOnly = false;
		}
		else {
			nameOnly = false;
			// Contains "/" but does not start with one
			// Adding / to the start should not interfere with matching
			pattern = "/" + pattern;
			//$NON-NLS-1$
		}
		IMatcher candidateMatcher = IMatcher.NO_MATCH;
		try {
			candidateMatcher = PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(FastIgnoreRule.PATH_SEPARATOR), dirOnly);
		}
		catch (InvalidPatternException e) {
			// ignore: invalid patterns are silently ignored
		}
		this.matcher = candidateMatcher;
		this.pattern = pattern;
	}

	/*
	 * Whether to match directories only
	 *
	 * @return {@code true} if the pattern should match directories only
	 * @since 4.3
	 */
	public virtual bool IsDirOnly() {
		return dirOnly;
	}

	/*
	 * Return the attributes.
	 *
	 * @return an unmodifiable list of attributes (never returns
	 *         <code>null</code>)
	 */
	public virtual List<Attribute> GetAttributes() {
		return Collections.UnmodifiableList<Attribute>(attributes);
	}

	/*
	 * Whether the pattern is only a file name and not a path
	 *
	 * @return <code>true</code> if the pattern is just a file name and not a
	 *         path
	 */
	public virtual bool IsNameOnly() {
		return nameOnly;
	}

	/*
	 * Get the pattern
	 *
	 * @return The blob pattern to be used as a matcher (never returns
	 *         <code>null</code>)
	 */
	public virtual string GetPattern() {
		return pattern;
	}

	/*
	 * Returns <code>true</code> if a match was made.
	 *
	 * @param relativeTarget
	 *            Name pattern of the file, relative to the base directory of
	 *            this rule
	 * @param isDirectory
	 *            Whether the target file is a directory or not
	 * @return True if a match was made.
	 */
	public virtual bool IsMatch(string relativeTarget, bool isDirectory) {
		if (relativeTarget == null) {
			return false;
		}
		if (relativeTarget.Length == 0) {
			return false;
		}
		bool match = matcher.Matches(relativeTarget, isDirectory, true);
		return match;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		sb.Append(pattern);
		foreach (Attribute a in attributes) {
			sb.Append(" ");
			//$NON-NLS-1$
			sb.Append(a);
		}
		return sb.ToString();
	}
}
