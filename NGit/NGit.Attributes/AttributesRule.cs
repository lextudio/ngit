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
using IIMatcher = NGit.Ignore.IIMatcher;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using PathMatcher = NGit.Ignore.Internal.PathMatcher;

/// <summary>
/// A single attributes rule corresponding to one line in a .gitattributes file.
///
/// Inspiration from: <see cref="FastIgnoreRule"/>
/// </summary>
public class AttributesRule {
	/// <summary>
	/// regular expression for splitting attributes - space, tab and \r (the C
	/// implementation oddly enough allows \r between attributes)
	/// </summary>
	[Sharpen.JavaName("ATTRIBUTES_SPLIT_REGEX")] private const string AttributesSplitRegex = "[ \t\r]";

	//$NON-NLS-1$
	private static List<Attribute> ParseAttributes(string attributesLine) {
		// the C implementation oddly enough allows \r between attributes too.
		ArrayList<Attribute> result = new ArrayList<Attribute>();
		foreach (string attribute_each in attributesLine.SplitRegex(AttributesSplitRegex)) {
			string attribute = attribute_each;
			attribute = attribute.TrimAscii();
			if (attribute.Length == 0) {
				continue;
			}
			if (attribute.StartsWithOrdinal("-")) {
				//$NON-NLS-1$
				if (attribute.Length > 1) {
					result.Add(new Attribute(attribute.Substring(1), Attribute.State.Unset));
				}
				continue;
			}
			if (attribute.StartsWithOrdinal("!")) {
				//$NON-NLS-1$
				if (attribute.Length > 1) {
					result.Add(new Attribute(attribute.Substring(1), Attribute.State.Unspecified));
				}
				continue;
			}
			int equalsIndex = attribute.IndexOfOrdinal('=');
			if (equalsIndex == -1) {
				result.Add(new Attribute(attribute, Attribute.State.Set));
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

	private readonly IIMatcher matcher;

	/// <summary>
	/// Create a new attribute rule with the given pattern. Assumes that the
	/// pattern is already trimmed.
	/// </summary>
	/// <param name="pattern">
	/// Base pattern for the attributes rule. This pattern will be
	///            parsed to generate rule parameters. It can not be
	///            <c>null</c>.
	/// </param>
	/// <param name="attributes">
	/// the rule attributes. This string will be parsed to read the
	///            attributes.
	/// </param>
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
		IIMatcher candidateMatcher = IIMatcher.NoMatch;
		try {
			candidateMatcher = PathMatcher.CreatePathMatcher(pattern, Character.ValueOf(FastIgnoreRule.PathSeparator), dirOnly);
		}
		catch (InvalidPatternException e) {
			// ignore: invalid patterns are silently ignored
		}
		this.matcher = candidateMatcher;
		this.pattern = pattern;
	}

	/// <summary>Whether to match directories only</summary>
	/// <value><c>true</c> if the pattern should match directories only</value>
	public virtual bool IsDirOnly => dirOnly;

	/// <summary>Return the attributes.</summary>
	/// <value>
	/// an unmodifiable list of attributes (never returns
	///         <c>null</c>)
	/// </value>
	public virtual List<Attribute> Attributes => Collections.UnmodifiableList<Attribute>(attributes);

	/// <summary>Whether the pattern is only a file name and not a path</summary>
	/// <value>
	/// <c>true</c> if the pattern is just a file name and not a
	///         path
	/// </value>
	public virtual bool IsNameOnly => nameOnly;

	/// <summary>Get the pattern</summary>
	/// <value>
	/// The blob pattern to be used as a matcher (never returns
	///         <c>null</c>)
	/// </value>
	public virtual string Pattern => pattern;

	/// <summary>Returns <c>true</c> if a match was made.</summary>
	/// <param name="relativeTarget">
	/// Name pattern of the file, relative to the base directory of
	///            this rule
	/// </param>
	/// <param name="isDirectory">Whether the target file is a directory or not</param>
	/// <returns>True if a match was made.</returns>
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
