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

/*
 * Represents a bundle of ignore rules inherited from a base directory.
 *
 * This class is not thread safe, it maintains state about the last match.
 */
public class IgnoreNode {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(IgnoreNode));

	/* Result from {@link IgnoreNode#isIgnored(String, boolean)}. */
	public class MatchResult : Sharpen.Enum {
		/* The file is not ignored, due to a rule saying its not ignored. */
		public static readonly MatchResult NOT_IGNORED = (MatchResult)new MatchResult().Init("NOT_IGNORED", 0);

		/* The file is ignored due to a rule in this node. */
		public static readonly MatchResult IGNORED = (MatchResult)new MatchResult().Init("IGNORED", 1);

		/* The ignore status is unknown, check inherited rules. */
		public static readonly MatchResult CHECK_PARENT = (MatchResult)new MatchResult().Init("CHECK_PARENT", 2);

		/*
		 * The first previous (parent) ignore rule match (if any) should be
		 * negated, and then inherited rules applied.
		 *
		 * @since 3.6
		 */
		public static readonly MatchResult CHECK_PARENT_NEGATE_FIRST_MATCH = (MatchResult)new MatchResult().Init("CHECK_PARENT_NEGATE_FIRST_MATCH", 3);

		private static readonly MatchResult[] values_ = { NOT_IGNORED, IGNORED, CHECK_PARENT, CHECK_PARENT_NEGATE_FIRST_MATCH };

		public static MatchResult[] Values() {
			return (MatchResult[])values_.Clone();
		}

		public static MatchResult ValueOf(string name) {
			return (MatchResult)Sharpen.Enum.ValueOf(typeof(MatchResult), name);
		}
	}

	/* The rules that have been parsed into this node. */
	private readonly List<FastIgnoreRule> rules;

	/*
	 * Create an empty ignore node with no rules.
	 */
	public IgnoreNode() : this(new ArrayList<FastIgnoreRule>()) {
	}

	/*
	 * Create an ignore node with given rules.
	 *
	 * @param rules
	 *            list of rules.
	 */
	public IgnoreNode(List<FastIgnoreRule> rules) {
		this.rules = rules;
	}

	/*
	 * Parse files according to gitignore standards.
	 *
	 * @param in
	 *            input stream holding the standard ignore format. The caller is
	 *            responsible for closing the stream.
	 * @throws java.io.IOException
	 *             Error thrown when reading an ignore file.
	 */
	public virtual void Parse(InputStream @in) {
		Parse(null, @in);
	}

	/*
	 * Parse files according to gitignore standards.
	 *
	 * @param sourceName
	 *            identifying the source of the stream
	 * @param in
	 *            input stream holding the standard ignore format. The caller is
	 *            responsible for closing the stream.
	 * @throws java.io.IOException
	 *             Error thrown when reading an ignore file.
	 * @since 5.11
	 */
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
						LOG.Error(MessageFormat.Format(JGitText.Get().badIgnorePatternFull, sourceName, Integer.ToString(lineNumber), e.GetPattern(), e.Message), e);
					}
					else {
						LOG.Error(MessageFormat.Format(JGitText.Get().badIgnorePattern, e.GetPattern()), e);
					}
				}
				if (!rule.IsEmpty()) {
					rules.Add(rule);
				}
			}
			lineNumber++;
		}
	}

	private static BufferedReader AsReader(InputStream @in) {
		return new BufferedReader(new InputStreamReader(@in, StandardCharsets.UTF_8));
	}

	/*
	 * Get list of all ignore rules held by this node
	 *
	 * @return list of all ignore rules held by this node
	 */
	public virtual List<FastIgnoreRule> GetRules() {
		return Collections.UnmodifiableList<FastIgnoreRule>(rules);
	}

	/*
	 * Determine if an entry path matches an ignore rule.
	 *
	 * @param entryPath
	 *            the path to test. The path must be relative to this ignore
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @return status of the path.
	 */
	public virtual IgnoreNode.MatchResult IsIgnored(string entryPath, bool isDirectory) {
		bool? result = CheckIgnored(entryPath, isDirectory);
		if (result == null) {
			return IgnoreNode.MatchResult.CHECK_PARENT;
		}
		return result.BooleanValue() ? IgnoreNode.MatchResult.IGNORED : IgnoreNode.MatchResult.NOT_IGNORED;
	}

	/*
	 * Determine if an entry path matches an ignore rule.
	 *
	 * @param entryPath
	 *            the path to test. The path must be relative to this ignore
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @return Boolean.TRUE, if the entry is ignored; Boolean.FALSE, if the
	 *         entry is forced to be not ignored (negated match); or null, if
	 *         undetermined
	 * @since 4.11
	 */
	public virtual bool? CheckIgnored(string entryPath, bool isDirectory) {
		// Parse rules in the reverse order that they were read because later
		// rules have higher priority
		for (int i = rules.Size() - 1; i > -1; i--) {
			FastIgnoreRule rule = rules.Get(i);
			if (rule.IsMatch(entryPath, isDirectory, true)) {
				return Boolean.ValueOf(rule.GetResult());
			}
		}
		return null;
	}

	public override string ToString() {
		return rules.ToString();
	}
}
