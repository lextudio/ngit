/*
 * Copyright (C) 2010, Red Hat Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;

/// <summary>
/// Represents a bundle of attributes inherited from a base directory.
///
/// This class is not thread safe, it maintains state about the last match.
/// </summary>
public class AttributesNode {
	/// <summary>The rules that have been parsed into this node.</summary>
	private readonly List<AttributesRule> rules;

	/// <summary>Create an empty ignore node with no rules.</summary>
	public AttributesNode() {
		rules = new ArrayList<AttributesRule>();
	}

	/// <summary>Create an ignore node with given rules.</summary>
	/// <param name="rules">list of rules.</param>
	public AttributesNode(List<AttributesRule> rules) {
		this.rules = rules;
	}

	/// <summary>Parse files according to gitattribute standards.</summary>
	/// <param name="in">
	/// input stream holding the standard ignore format. The caller is
	///            responsible for closing the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">Error thrown when reading an ignore file.</exception>
	public virtual void Parse(InputStream @in) {
		BufferedReader br = AsReader(@in);
		string txt;
		while ((txt = br.ReadLine()) != null) {
			txt = txt.TrimAscii();
			if (txt.Length > 0 && !txt.StartsWithOrdinal("#") && !txt.StartsWithOrdinal("!")) {
				//$NON-NLS-1$
				int patternEndSpace = txt.IndexOfOrdinal(' ');
				int patternEndTab = txt.IndexOfOrdinal('\t');
				int patternEnd;
				if (patternEndSpace == -1) {
					patternEnd = patternEndTab;
				}
				else if (patternEndTab == -1) {
					patternEnd = patternEndSpace;
				}
				else {
					patternEnd = JavaMath.Min(patternEndSpace, patternEndTab);
				}
				if (patternEnd > -1) {
					rules.Add(new AttributesRule(txt.SubstringTo(0, patternEnd), txt.Substring(patternEnd + 1).TrimAscii()));
				}
			}
		}
	}

	private static BufferedReader AsReader(InputStream @in) {
		return new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8));
	}

	/// <summary>Getter for the field <c>rules</c>.</summary>
	/// <value>list of all ignore rules held by this node</value>
	public virtual List<AttributesRule> Rules => Collections.UnmodifiableList<AttributesRule>(rules);
}
