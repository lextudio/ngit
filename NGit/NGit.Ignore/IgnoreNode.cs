/*
 * Copyright (C) 2010, 2021 Red Hat Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Ignore;

using Sharpen;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Represents a bundle of ignore rules inherited from a base directory.
///
/// This class is not thread safe, it maintains state about the last match.
/// </summary>
public class IgnoreNode {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(IgnoreNode));

	/// <summary>Result from <see cref="IgnoreNode.IsIgnored"/>.</summary>
	public class MatchResult : Sharpen.Enum {
		/// <summary>The file is not ignored, due to a rule saying its not ignored.</summary>
		[Sharpen.JavaName("NOT_IGNORED")] public static readonly MatchResult NotIgnored = (MatchResult)new MatchResult().Init("NOT_IGNORED", 0);

		/// <summary>The file is ignored due to a rule in this node.</summary>
		[Sharpen.JavaName("IGNORED")] public static readonly MatchResult Ignored = (MatchResult)new MatchResult().Init("IGNORED", 1);

		/// <summary>The ignore status is unknown, check inherited rules.</summary>
		[Sharpen.JavaName("CHECK_PARENT")] public static readonly MatchResult CheckParent = (MatchResult)new MatchResult().Init("CHECK_PARENT", 2);

		/// <summary>
		/// The first previous (parent) ignore rule match (if any) should be
		/// negated, and then inherited rules applied.
		/// </summary>
		[Sharpen.JavaName("CHECK_PARENT_NEGATE_FIRST_MATCH")] public static readonly MatchResult CheckParentNegateFirstMatch = (MatchResult)new MatchResult().Init("CHECK_PARENT_NEGATE_FIRST_MATCH", 3);

		private static readonly MatchResult[] values_ = { NotIgnored, Ignored, CheckParent, CheckParentNegateFirstMatch };

		public static MatchResult[] Values() {
			return (MatchResult[])values_.Clone();
		}

		public static MatchResult ValueOf(string name) {
			return (MatchResult)Sharpen.Enum.ValueOf(typeof(MatchResult), name);
		}
	}

	/// <summary>The rules that have been parsed into this node.</summary>
	private readonly List<FastIgnoreRule> rules;

	/// <summary>Create an empty ignore node with no rules.</summary>
	public IgnoreNode() : this(new ArrayList<FastIgnoreRule>()) {
	}

	/// <summary>Create an ignore node with given rules.</summary>
	/// <param name="rules">list of rules.</param>
	public IgnoreNode(List<FastIgnoreRule> rules) {
		this.rules = rules;
	}

	/// <summary>Parse files according to gitignore standards.</summary>
	/// <param name="in">
	/// input stream holding the standard ignore format. The caller is
	///            responsible for closing the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">Error thrown when reading an ignore file.</exception>
	public virtual void Parse(InputStream @in) {
		Parse(null, @in);
	}

	/// <summary>Parse files according to gitignore standards.</summary>
	/// <param name="sourceName">identifying the source of the stream</param>
	/// <param name="in">
	/// input stream holding the standard ignore format. The caller is
	///            responsible for closing the stream.
	/// </param>
	/// <exception cref="System.IO.IOException">Error thrown when reading an ignore file.</exception>
	public virtual void Parse(string sourceName, InputStream @in) {
		BufferedReader br = AsReader(@in);
		string txt;
		int lineNumber = 1;
		while ((txt = br.ReadLine()) != null) {
			if (txt.Length > 0 && !txt.StartsWithOrdinal("#") && !txt.Equals("/")) {
				//$NON-NLS-1$ //$NON-NLS-2$
				FastIgnoreRule rule = new FastIgnoreRule();
				try {
					rule.Parse(txt);
				}
				catch (InvalidPatternException e) {
					if (sourceName != null) {
						Log.Error(MessageFormat.Format(JGitText.Get().badIgnorePatternFull, sourceName, Integer.ToString(lineNumber), e.Pattern, e.Message), e);
					}
					else {
						Log.Error(MessageFormat.Format(JGitText.Get().badIgnorePattern, e.Pattern), e);
					}
				}
				if (!rule.IsEmpty) {
					rules.Add(rule);
				}
			}
			lineNumber++;
		}
	}

	private static BufferedReader AsReader(InputStream @in) {
		return new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8));
	}

	/// <summary>Get list of all ignore rules held by this node</summary>
	/// <value>list of all ignore rules held by this node</value>
	public virtual List<FastIgnoreRule> Rules => Collections.UnmodifiableList<FastIgnoreRule>(rules);

	/// <summary>Determine if an entry path matches an ignore rule.</summary>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this ignore
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <returns>status of the path.</returns>
	public virtual IgnoreNode.MatchResult IsIgnored(string entryPath, bool isDirectory) {
		bool? result = CheckIgnored(entryPath, isDirectory);
		if (result == null) {
			return IgnoreNode.MatchResult.CheckParent;
		}
		return result.BooleanValue() ? IgnoreNode.MatchResult.Ignored : IgnoreNode.MatchResult.NotIgnored;
	}

	/// <summary>Determine if an entry path matches an ignore rule.</summary>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this ignore
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <returns>
	/// Boolean.TRUE, if the entry is ignored; Boolean.FALSE, if the
	///         entry is forced to be not ignored (negated match); or null, if
	///         undetermined
	/// </returns>
	public virtual bool? CheckIgnored(string entryPath, bool isDirectory) {
		// Parse rules in the reverse order that they were read because later
		// rules have higher priority
		for (int i = rules.Size() - 1; i > -1; i--) {
			FastIgnoreRule rule = rules.Get(i);
			if (rule.IsMatch(entryPath, isDirectory, true)) {
				return Boolean.ValueOf(rule.Result);
			}
		}
		return null;
	}

	public override string ToString() {
		return rules.ToString();
	}
}
