/*
 * Copyright (c) 2020, 2022 Julian Ruppel <julian.ruppel@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using FS = NGit.Util.FS;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/*
 * The standard "commit" configuration parameters.
 *
 * @since 5.13
 */
public class CommitConfig {
	/*
	 * Key for {@link Config#get(SectionParser)}.
	 */
	public static readonly Config.SectionParser<CommitConfig> KEY = new Config.SectionParserLambda<CommitConfig>((a0_) => new CommitConfig(a0_));

	private const string CUT = " ------------------------ >8 ------------------------\n";

	//$NON-NLS-1$
	private static readonly char[] COMMENT_CHARS = new char[] { '#', ';', '@', '!', '$', '%', '^', '&', '|', ':' };

	/*
	 * How to clean up commit messages when committing.
	 *
	 * @since 6.1
	 */
	public class CleanupMode : Sharpen.Enum, Config.ConfigEnum {
		/*
		 * {@link #WHITESPACE}, additionally remove comment lines.
		 */
		public static readonly CleanupMode STRIP = (CleanupMode)new CleanupMode().Init("STRIP", 0);

		/*
		 * Remove trailing whitespace and leading and trailing empty lines;
		 * collapse multiple empty lines to a single one.
		 */
		public static readonly CleanupMode WHITESPACE = (CleanupMode)new CleanupMode().Init("WHITESPACE", 1);

		/*
		 * Make no changes.
		 */
		public static readonly CleanupMode VERBATIM = (CleanupMode)new CleanupMode().Init("VERBATIM", 2);

		/*
		 * Omit everything from the first "scissor" line on, then apply
		 * {@link #WHITESPACE}.
		 */
		public static readonly CleanupMode SCISSORS = (CleanupMode)new CleanupMode().Init("SCISSORS", 3);

		/*
		 * Use {@link #STRIP} for user-edited messages, otherwise
		 * {@link #WHITESPACE}, unless overridden by a git config setting other
		 * than DEFAULT.
		 */
		public static readonly CleanupMode DEFAULT = (CleanupMode)new CleanupMode().Init("DEFAULT", 4);

		private static readonly CleanupMode[] values_ = { STRIP, WHITESPACE, VERBATIM, SCISSORS, DEFAULT };

		public static CleanupMode[] Values() {
			return (CleanupMode[])values_.Clone();
		}

		public static CleanupMode ValueOf(string name) {
			return (CleanupMode)Sharpen.Enum.ValueOf(typeof(CleanupMode), name);
		}

		public virtual string ToConfigValue() {
			return Name().ToLowerCase(Locale.ROOT);
		}

		public virtual bool MatchConfigValue(string @in) {
			return ToConfigValue().Equals(@in);
		}
	}

	private static readonly Charset DEFAULT_COMMIT_MESSAGE_ENCODING = StandardCharsets.UTF_8;

	private readonly string i18nCommitEncoding;

	private readonly string commitTemplatePath;

	private readonly CommitConfig.CleanupMode cleanupMode;

	private char commentCharacter = '#';

	private bool autoCommentChar = false;

	private CommitConfig(Config rc) {
		commitTemplatePath = rc.GetString(ConfigConstants.CONFIG_COMMIT_SECTION, null, ConfigConstants.CONFIG_KEY_COMMIT_TEMPLATE);
		i18nCommitEncoding = rc.GetString(ConfigConstants.CONFIG_SECTION_I18N, null, ConfigConstants.CONFIG_KEY_COMMIT_ENCODING);
		cleanupMode = rc.GetEnum<CommitConfig.CleanupMode>(ConfigConstants.CONFIG_COMMIT_SECTION, null, ConfigConstants.CONFIG_KEY_CLEANUP, CommitConfig.CleanupMode.DEFAULT);
		string comment = rc.GetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_COMMENT_CHAR);
		if (!StringUtils.IsEmptyOrNull(comment)) {
			if ("auto".EqualsIgnoreCase(comment)) {
				//$NON-NLS-1$
				autoCommentChar = true;
			}
			else if (comment != null) {
				char first = comment[0];
				if (first > ' ' && first < 127) {
					commentCharacter = first;
				}
			}
		}
	}

	/*
	 * Get the path to the commit template as defined in the git
	 * {@code commit.template} property.
	 *
	 * @return the path to commit template or {@code null} if not present.
	 */
	public virtual string GetCommitTemplatePath() {
		return commitTemplatePath;
	}

	/*
	 * Get the encoding of the commit as defined in the git
	 * {@code i18n.commitEncoding} property.
	 *
	 * @return the encoding or {@code null} if not present.
	 */
	public virtual string GetCommitEncoding() {
		return i18nCommitEncoding;
	}

	/*
	 * Retrieves the comment character set by git config
	 * {@code core.commentChar}.
	 *
	 * @return the character to use for comments in commit messages
	 * @since 6.2
	 */
	public virtual char GetCommentChar() {
		return commentCharacter;
	}

	/*
	 * Determines the comment character to use for a particular text. If
	 * {@code core.commentChar} is "auto", tries to determine an unused
	 * character; if none is found, falls back to '#'. Otherwise returns the
	 * character given by {@code core.commentChar}.
	 *
	 * @param text
	 *            existing text
	 *
	 * @return the character to use
	 * @since 6.2
	 */
	public virtual char GetCommentChar(string text) {
		if (IsAutoCommentChar()) {
			char toUse = DetermineCommentChar(text);
			if (toUse > 0) {
				return toUse;
			}
			return '#';
		}
		return GetCommentChar();
	}

	/*
	 * Tells whether the comment character should be determined by choosing a
	 * character not occurring in a commit message.
	 *
	 * @return {@code true} if git config {@code core.commentChar} is "auto"
	 * @since 6.2
	 */
	public virtual bool IsAutoCommentChar() {
		return autoCommentChar;
	}

	/*
	 * Retrieves the {@link CleanupMode} as given by git config
	 * {@code commit.cleanup}.
	 *
	 * @return the {@link CleanupMode}; {@link CleanupMode#DEFAULT} if the git
	 *         config is not set
	 * @since 6.1
	 */
	public virtual CommitConfig.CleanupMode GetCleanupMode() {
		return cleanupMode;
	}

	/*
	 * Computes a non-default {@link CleanupMode} from the given mode and the
	 * git config.
	 *
	 * @param mode
	 *            {@link CleanupMode} to resolve
	 * @param defaultStrip
	 *            if {@code true} return {@link CleanupMode#STRIP} if the git
	 *            config is also "default", otherwise return
	 *            {@link CleanupMode#WHITESPACE}
	 * @return the {@code mode}, if it is not {@link CleanupMode#DEFAULT},
	 *         otherwise the resolved mode, which is never
	 *         {@link CleanupMode#DEFAULT}
	 * @since 6.1
	 */
	public virtual CommitConfig.CleanupMode Resolve(CommitConfig.CleanupMode mode, bool defaultStrip) {
		if (CommitConfig.CleanupMode.DEFAULT == mode) {
			CommitConfig.CleanupMode defaultMode = GetCleanupMode();
			if (CommitConfig.CleanupMode.DEFAULT == defaultMode) {
				return defaultStrip ? CommitConfig.CleanupMode.STRIP : CommitConfig.CleanupMode.WHITESPACE;
			}
			return defaultMode;
		}
		return mode;
	}

	/*
	 * Get the content to the commit template as defined in
	 * {@code commit.template}. If no {@code i18n.commitEncoding} is specified,
	 * UTF-8 fallback is used.
	 *
	 * @param repository
	 *            to resolve relative path in local git repo config
	 *
	 * @return content of the commit template or {@code null} if not present.
	 * @throws IOException
	 *             if the template file can not be read
	 * @throws FileNotFoundException
	 *             if the template file does not exists
	 * @throws ConfigInvalidException
	 *             if a {@code commitEncoding} is specified and is invalid
	 * @since 6.0
	 */
	public virtual string GetCommitTemplateContent(Repository repository) {
		if (commitTemplatePath == null) {
			return null;
		}
		File commitTemplateFile;
		FS fileSystem = repository.GetFS();
		if (commitTemplatePath.StartsWithOrdinal("~/")) {
			//$NON-NLS-1$
			commitTemplateFile = fileSystem.Resolve(fileSystem.UserHome(), commitTemplatePath.Substring(2));
		}
		else {
			commitTemplateFile = fileSystem.Resolve(null, commitTemplatePath);
		}
		if (!commitTemplateFile.IsAbsolute()) {
			commitTemplateFile = fileSystem.Resolve(repository.GetWorkTree().GetAbsoluteFile(), commitTemplatePath);
		}
		Charset commitMessageEncoding = GetEncoding();
		return RawParseUtils.Decode(commitMessageEncoding, IO.ReadFully(commitTemplateFile));
	}

	private Charset GetEncoding() {
		Charset commitMessageEncoding = DEFAULT_COMMIT_MESSAGE_ENCODING;
		if (i18nCommitEncoding == null) {
			return null;
		}
		try {
			commitMessageEncoding = Charset.ForName(i18nCommitEncoding);
		}
		catch (IllegalCharsetNameException e) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().invalidEncoding, i18nCommitEncoding), e);
		}
		catch (UnsupportedCharsetException e) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().invalidEncoding, i18nCommitEncoding), e);
		}
		return commitMessageEncoding;
	}

	/*
	 * Processes a text according to the given {@link CleanupMode}.
	 *
	 * @param text
	 *            text to process
	 * @param mode
	 *            {@link CleanupMode} to use
	 * @param commentChar
	 *            comment character (normally {@code #}) to use if {@code mode}
	 *            is {@link CleanupMode#STRIP} or {@link CleanupMode#SCISSORS}
	 * @return the processed text
	 * @throws IllegalArgumentException
	 *             if {@code mode} is {@link CleanupMode#DEFAULT} (use
	 *             {@link #resolve(CleanupMode, boolean)} first)
	 * @since 6.1
	 */
	public static string CleanText(string text, CommitConfig.CleanupMode mode, char commentChar) {
		string toProcess = text;
		bool strip = false;
		switch (mode.Ordinal()) {
		case 2 /* VERBATIM */:
			return text;
		case 3 /* SCISSORS */:
			string cut = commentChar + CUT;
			if (text.StartsWithOrdinal(cut)) {
				return "";
				//$NON-NLS-1$
			}
			int cutPos = text.IndexOfOrdinal('\n' + cut);
			if (cutPos >= 0) {
				toProcess = text.SubstringTo(0, cutPos + 1);
			}
			break;
		case 0 /* STRIP */:
			strip = true;
			break;
		case 1 /* WHITESPACE */:
			break;
		case 4 /* DEFAULT */:
		default:
			// Internal error; no translation
			throw new System.ArgumentException("Invalid clean-up mode " + mode);
			//$NON-NLS-1$
		}
		// WHITESPACE
		StringBuilder result = new StringBuilder();
		bool lastWasEmpty = true;
		foreach (string line_each in toProcess.SplitRegex("\n")) {
			string line = line_each;
			//$NON-NLS-1$
			line = line.StripTrailing();
			if (line.IsEmpty()) {
				if (!lastWasEmpty) {
					result.Append('\n');
					lastWasEmpty = true;
				}
			}
			else if (!strip || !IsComment(line, commentChar)) {
				lastWasEmpty = false;
				result.Append(line).Append('\n');
			}
		}
		int bufferSize = result.Length();
		if (lastWasEmpty && bufferSize > 0) {
			bufferSize--;
			result.SetLength(bufferSize);
		}
		if (bufferSize > 0 && !toProcess.EndsWithOrdinal("\n")) {
			//$NON-NLS-1$
			if (result.CharAt(bufferSize - 1) == '\n') {
				result.SetLength(bufferSize - 1);
			}
		}
		return result.ToString();
	}

	private static bool IsComment(string text, char commentChar) {
		int len = text.Length;
		for (int i = 0; i < len; i++) {
			char ch = text[i];
			if (!Character.IsWhitespace(ch)) {
				return ch == commentChar;
			}
		}
		return false;
	}

	/*
	 * Determines a comment character by choosing one from a limited set of
	 * 7-bit ASCII characters that do not occur in the given text at the
	 * beginning of any line. If none can be determined, {@code (char) 0} is
	 * returned.
	 *
	 * @param text
	 *            to get a comment character for
	 * @return the comment character, or {@code (char) 0} if none could be
	 *         determined
	 * @since 6.2
	 */
	public static char DetermineCommentChar(string text) {
		if (StringUtils.IsEmptyOrNull(text)) {
			return '#';
		}
		bool[] inUse = new bool[127];
		foreach (string line in text.SplitRegex("\n")) {
			//$NON-NLS-1$
			int len = line.Length;
			for (int i = 0; i < len; i++) {
				char ch = line[i];
				if (!Character.IsWhitespace(ch)) {
					if (ch < inUse.Length) {
						inUse[ch] = true;
					}
					break;
				}
			}
		}
		foreach (char candidate in COMMENT_CHARS) {
			if (!inUse[candidate]) {
				return candidate;
			}
		}
		return unchecked((char)(0));
	}
}
