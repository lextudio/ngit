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

/// <summary>The standard "commit" configuration parameters.</summary>
public class CommitConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<CommitConfig> Key = new Config.SectionParserLambda<CommitConfig>((a0_) => new CommitConfig(a0_));

	[Sharpen.JavaName("CUT")] private const string Cut = " ------------------------ >8 ------------------------\n";

	//$NON-NLS-1$
	[Sharpen.JavaName("COMMENT_CHARS")] private static readonly char[] CommentChars = new char[] { '#', ';', '@', '!', '$', '%', '^', '&', '|', ':' };

	/// <summary>How to clean up commit messages when committing.</summary>
	public class CleanupMode : Sharpen.Enum, Config.IConfigEnum {
		/// <summary><see cref="CommitConfig.CleanupMode.Whitespace"/>, additionally remove comment lines.</summary>
		[Sharpen.JavaName("STRIP")] public static readonly CleanupMode Strip = (CleanupMode)new CleanupMode().Init("STRIP", 0);

		/// <summary>
		/// Remove trailing whitespace and leading and trailing empty lines;
		/// collapse multiple empty lines to a single one.
		/// </summary>
		[Sharpen.JavaName("WHITESPACE")] public static readonly CleanupMode Whitespace = (CleanupMode)new CleanupMode().Init("WHITESPACE", 1);

		/// <summary>Make no changes.</summary>
		[Sharpen.JavaName("VERBATIM")] public static readonly CleanupMode Verbatim = (CleanupMode)new CleanupMode().Init("VERBATIM", 2);

		/// <summary>
		/// Omit everything from the first "scissor" line on, then apply
		/// <see cref="CommitConfig.CleanupMode.Whitespace"/>.
		/// </summary>
		[Sharpen.JavaName("SCISSORS")] public static readonly CleanupMode Scissors = (CleanupMode)new CleanupMode().Init("SCISSORS", 3);

		/// <summary>
		/// Use <see cref="CommitConfig.CleanupMode.Strip"/> for user-edited messages, otherwise
		/// <see cref="CommitConfig.CleanupMode.Whitespace"/>, unless overridden by a git config setting other
		/// than DEFAULT.
		/// </summary>
		[Sharpen.JavaName("DEFAULT")] public static readonly CleanupMode Default = (CleanupMode)new CleanupMode().Init("DEFAULT", 4);

		private static readonly CleanupMode[] values_ = { Strip, Whitespace, Verbatim, Scissors, Default };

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

	[Sharpen.JavaName("DEFAULT_COMMIT_MESSAGE_ENCODING")] private static readonly Charset DefaultCommitMessageEncoding = StandardCharsets.UTF_8;

	private readonly string i18nCommitEncoding;

	private readonly string commitTemplatePath;

	private readonly CommitConfig.CleanupMode cleanupMode;

	private char commentCharacter = '#';

	private bool autoCommentChar = false;

	private CommitConfig(Config rc) {
		commitTemplatePath = rc.GetString(ConfigConstants.ConfigCommitSection, null, ConfigConstants.ConfigKeyCommitTemplate);
		i18nCommitEncoding = rc.GetString(ConfigConstants.ConfigSectionI18n, null, ConfigConstants.ConfigKeyCommitEncoding);
		cleanupMode = rc.GetEnum<CommitConfig.CleanupMode>(ConfigConstants.ConfigCommitSection, null, ConfigConstants.ConfigKeyCleanup, CommitConfig.CleanupMode.Default);
		string comment = rc.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyCommentChar);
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

	/// <summary>
	/// Get the path to the commit template as defined in the git
	/// <c>commit.template</c> property.
	/// </summary>
	/// <value>the path to commit template or <c>null</c> if not present.</value>
	public virtual string CommitTemplatePath => commitTemplatePath;

	/// <summary>
	/// Get the encoding of the commit as defined in the git
	/// <c>i18n.commitEncoding</c> property.
	/// </summary>
	/// <value>the encoding or <c>null</c> if not present.</value>
	public virtual string CommitEncoding => i18nCommitEncoding;

	/// <summary>
	/// Retrieves the comment character set by git config
	/// <c>core.commentChar</c>.
	/// </summary>
	/// <value>the character to use for comments in commit messages</value>
	public virtual char CommentChar => commentCharacter;

	/// <summary>
	/// Determines the comment character to use for a particular text. If
	/// <c>core.commentChar</c> is "auto", tries to determine an unused
	/// character; if none is found, falls back to '#'. Otherwise returns the
	/// character given by <c>core.commentChar</c>.
	/// </summary>
	/// <param name="text">existing text</param>
	/// <returns>the character to use</returns>
	public virtual char GetCommentChar(string text) {
		if (IsAutoCommentChar) {
			char toUse = DetermineCommentChar(text);
			if (toUse > 0) {
				return toUse;
			}
			return '#';
		}
		return CommentChar;
	}

	/// <summary>
	/// Tells whether the comment character should be determined by choosing a
	/// character not occurring in a commit message.
	/// </summary>
	/// <value><c>true</c> if git config <c>core.commentChar</c> is "auto"</value>
	public virtual bool IsAutoCommentChar => autoCommentChar;

	/// <summary>
	/// Retrieves the <see cref="CommitConfig.CleanupMode"/> as given by git config
	/// <c>commit.cleanup</c>.
	/// </summary>
	/// <returns>
	/// the <see cref="CommitConfig.CleanupMode"/>; <see cref="CommitConfig.CleanupMode.Default"/> if the git
	///         config is not set
	/// </returns>
	public virtual CommitConfig.CleanupMode GetCleanupMode() {
		return cleanupMode;
	}

	/// <summary>
	/// Computes a non-default <see cref="CommitConfig.CleanupMode"/> from the given mode and the
	/// git config.
	/// </summary>
	/// <param name="mode"><see cref="CommitConfig.CleanupMode"/> to resolve</param>
	/// <param name="defaultStrip">
	/// if <c>true</c> return <see cref="CommitConfig.CleanupMode.Strip"/> if the git
	///            config is also "default", otherwise return
	///            <see cref="CommitConfig.CleanupMode.Whitespace"/>
	/// </param>
	/// <returns>
	/// the <c>mode</c>, if it is not <see cref="CommitConfig.CleanupMode.Default"/>,
	///         otherwise the resolved mode, which is never
	///         <see cref="CommitConfig.CleanupMode.Default"/>
	/// </returns>
	public virtual CommitConfig.CleanupMode Resolve(CommitConfig.CleanupMode mode, bool defaultStrip) {
		if (CommitConfig.CleanupMode.Default == mode) {
			CommitConfig.CleanupMode defaultMode = GetCleanupMode();
			if (CommitConfig.CleanupMode.Default == defaultMode) {
				return defaultStrip ? CommitConfig.CleanupMode.Strip : CommitConfig.CleanupMode.Whitespace;
			}
			return defaultMode;
		}
		return mode;
	}

	/// <summary>
	/// Get the content to the commit template as defined in
	/// <c>commit.template</c>. If no <c>i18n.commitEncoding</c> is specified,
	/// UTF-8 fallback is used.
	/// </summary>
	/// <param name="repository">to resolve relative path in local git repo config</param>
	/// <returns>content of the commit template or <c>null</c> if not present.</returns>
	/// <exception cref="System.IO.IOException">if the template file can not be read</exception>
	/// <exception cref="System.IO.FileNotFoundException">if the template file does not exists</exception>
	/// <exception cref="ConfigInvalidException">if a <c>commitEncoding</c> is specified and is invalid</exception>
	public virtual string GetCommitTemplateContent(Repository repository) {
		if (commitTemplatePath == null) {
			return null;
		}
		File commitTemplateFile;
		FS fileSystem = repository.FS;
		if (commitTemplatePath.StartsWithOrdinal("~/")) {
			//$NON-NLS-1$
			commitTemplateFile = fileSystem.Resolve(fileSystem.UserHome(), commitTemplatePath.Substring(2));
		}
		else {
			commitTemplateFile = fileSystem.Resolve(null, commitTemplatePath);
		}
		if (!commitTemplateFile.IsAbsolute()) {
			commitTemplateFile = fileSystem.Resolve(repository.WorkTree.GetAbsoluteFile(), commitTemplatePath);
		}
		Charset commitMessageEncoding = Encoding;
		return RawParseUtils.Decode(commitMessageEncoding, IO.ReadFully(commitTemplateFile));
	}

	private Charset Encoding {
		get {
			Charset commitMessageEncoding = DefaultCommitMessageEncoding;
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
	}

	/// <summary>Processes a text according to the given <see cref="CommitConfig.CleanupMode"/>.</summary>
	/// <param name="text">text to process</param>
	/// <param name="mode"><see cref="CommitConfig.CleanupMode"/> to use</param>
	/// <param name="commentChar">
	/// comment character (normally <c>#</c>) to use if <c>mode</c>
	///            is <see cref="CommitConfig.CleanupMode.Strip"/> or <see cref="CommitConfig.CleanupMode.Scissors"/>
	/// </param>
	/// <returns>the processed text</returns>
	/// <exception cref="System.ArgumentException">
	/// if <c>mode</c> is <see cref="CommitConfig.CleanupMode.Default"/> (use
	///             <see cref="CommitConfig.Resolve"/> first)
	/// </exception>
	public static string CleanText(string text, CommitConfig.CleanupMode mode, char commentChar) {
		string toProcess = text;
		bool strip = false;
		switch (mode.Ordinal()) {
		case 2 /* VERBATIM */:
			return text;
		case 3 /* SCISSORS */:
			string cut = commentChar + Cut;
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

	/// <summary>
	/// Determines a comment character by choosing one from a limited set of
	/// 7-bit ASCII characters that do not occur in the given text at the
	/// beginning of any line. If none can be determined, <c>(char) 0</c> is
	/// returned.
	/// </summary>
	/// <param name="text">to get a comment character for</param>
	/// <returns>
	/// the comment character, or <c>(char) 0</c> if none could be
	///         determined
	/// </returns>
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
		foreach (char candidate in CommentChars) {
			if (!inUse[candidate]) {
				return candidate;
			}
		}
		return unchecked((char)(0));
	}
}
