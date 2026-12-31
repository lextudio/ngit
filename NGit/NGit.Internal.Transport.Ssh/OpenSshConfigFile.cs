/*
 * Copyright (C) 2008, 2017, Google Inc.
 * Copyright (C) 2017, 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Ssh;

using Sharpen;
using FS = NGit.Util.FS;
using FileNameMatcher = NGit.Fnmatch.FileNameMatcher;
using ISshConfigStore = NGit.Transport.ISshConfigStore;
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using SshConstants = NGit.Transport.SshConstants;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Fairly complete configuration parser for the openssh ~/.ssh/config file.</summary>
/// <seealso href="http://man.openbsd.org/OpenBSD-current/man5/ssh_config.5"/>
/// <remarks>
/// <para>
/// Apache MINA sshd 2.1.0 has parsers for this, but it is buggy. Therefore we
/// implement our own parser to read an openssh configuration file.
/// </para>
/// <para>
/// Limitations compared to the full openssh 7.5 parser:
/// </para>
/// <list type="bullet">
/// <item><description>This parser does not handle Match or Include keywords.
/// </description></item><item><description>This parser does not do host name canonicalization.
/// </description></item></list>
/// <para>
/// Note that openssh's readconf.c is a validating parser; this parser does not
/// validate entries.
/// </para>
/// <para>
/// This config does %-substitutions for the following tokens:
/// </para>
/// <list type="bullet">
/// <item><description>%% - single %
/// </description></item><item><description>%C - short-hand for %l%h%p%r.
/// </description></item><item><description>%d - home directory path
/// </description></item><item><description>%h - remote host name
/// </description></item><item><description>%L - local host name without domain
/// </description></item><item><description>%l - FQDN of the local host
/// </description></item><item><description>%n - host name as specified in <see cref="OpenSshConfigFile.Lookup"/>
/// </description></item><item><description>%p - port number; if not given in <see cref="OpenSshConfigFile.Lookup"/>
/// replaced only if set in the config
/// </description></item><item><description>%r - remote user name; if not given in
/// <see cref="OpenSshConfigFile.Lookup"/> replaced only if set in the config
/// </description></item><item><description>%u - local user name
/// </description></item></list>
/// <para>
/// %i is not handled; Java has no concept of a "user ID". %T is always replaced
/// by NONE.
/// </para>
/// </remarks>
public class OpenSshConfigFile : ISshConfigStore {
	/// <summary>The user's home directory, as key files may be relative to here.</summary>
	private readonly File home;

	/// <summary>The .ssh/config file we read and monitor for updates.</summary>
	private readonly File configFile;

	/// <summary>User name of the user on the host OS.</summary>
	private readonly string localUserName;

	/// <summary>Modification time of <c>configFile</c> when it was last loaded.</summary>
	private Instant lastModified;

	/// <summary>
	/// Encapsulates entries read out of the configuration file, and a cache of
	/// fully resolved entries created from that.
	/// </summary>
	internal class State {
		internal List<OpenSshConfigFile.HostEntry> entries = new ArrayList<OpenSshConfigFile.HostEntry>();

		// Previous lookups, keyed by user@hostname:port
		internal Map<string, OpenSshConfigFile.HostEntry> hosts = new HashMap<string, OpenSshConfigFile.HostEntry>();

		public override string ToString() {
			return "State [entries=" + entries + ", hosts=" + hosts + "]";
		}
	}

	/// <summary>State read from the config file, plus the cache.</summary>
	private OpenSshConfigFile.State state;

	/// <summary>
	/// Creates a new <see cref="OpenSshConfigFile"/> that will read the config from
	/// file <c>config</c> use the given file <c>home</c> as "home" directory.
	/// </summary>
	/// <param name="home">user's home directory for the purpose of ~ replacement</param>
	/// <param name="config">file to load.</param>
	/// <param name="localUserName">user name of the current user on the local host OS</param>
	public OpenSshConfigFile(File home, File config, string localUserName) {
		this.home = home;
		this.configFile = config;
		this.localUserName = localUserName;
		state = new OpenSshConfigFile.State();
	}

	/// <summary>Locate the configuration for a specific host request.</summary>
	/// <param name="hostName">
	/// the name the user has supplied to the SSH tool. This may be a
	///            real host name, or it may just be a "Host" block in the
	///            configuration file.
	/// </param>
	/// <param name="port">the user supplied; &lt;= 0 if none</param>
	/// <param name="userName">the user supplied, may be <c>null</c> or empty if none given</param>
	/// <returns>the configuration for the requested name.</returns>
	public virtual OpenSshConfigFile.HostEntry Lookup(string hostName, int port, string userName) {
		return Lookup(hostName, port, userName, false);
	}

	public virtual OpenSshConfigFile.HostEntry LookupDefault(string hostName, int port, string userName) {
		return Lookup(hostName, port, userName, true);
	}

	private OpenSshConfigFile.HostEntry Lookup(string hostName, int port, string userName, bool fillDefaults) {
		OpenSshConfigFile.State cache = Refresh();
		string cacheKey = ToCacheKey(hostName, port, userName);
		OpenSshConfigFile.HostEntry h = cache.hosts.Get(cacheKey);
		if (h != null) {
			return h;
		}
		OpenSshConfigFile.HostEntry fullConfig = new OpenSshConfigFile.HostEntry();
		Iterator<OpenSshConfigFile.HostEntry> entries = cache.entries.Iterator();
		if (entries.HasNext()) {
			// Should always have at least the first top entry containing
			// key-value pairs before the first Host block
			fullConfig.Merge(entries.Next());
			entries.ForEachRemaining(new ConsumerLambda<OpenSshConfigFile.HostEntry>((entry) => {
				if (entry.Matches(hostName)) {
					fullConfig.Merge(entry);
				}
			}));
		}
		fullConfig.Substitute(hostName, port, userName, localUserName, home, fillDefaults);
		cache.hosts.Put(cacheKey, fullConfig);
		return fullConfig;
	}

	private string ToCacheKey(string hostName, int port, string userName) {
		string key = hostName;
		if (port > 0) {
			key = key + ':' + Integer.ToString(port);
		}
		if (userName != null && !userName.IsEmpty()) {
			key = userName + '@' + key;
		}
		return key;
	}

	private OpenSshConfigFile.State Refresh() {
		lock (this) {
			Instant mtime = FS.Detected.LastModifiedInstant(configFile);
			if (!mtime.Equals(lastModified)) {
				OpenSshConfigFile.State newState = new OpenSshConfigFile.State();
				try {
					using (BufferedReader br = Files.NewBufferedReader(configFile.ToPath(), StandardCharsets.UTF_8))
					{
						newState.entries = Parse(br);
					}
				}
				catch (System.IO.IOException none) {
					// Ignore -- we'll set and return an empty state
				}
				catch (System.Exception none) when (Sharpen.Throwables.IsRuntime(none)) {
					// Ignore -- we'll set and return an empty state
				}
				lastModified = mtime;
				state = newState;
			}
			return state;
		}
	}

	private List<OpenSshConfigFile.HostEntry> Parse(BufferedReader reader) {
		List<OpenSshConfigFile.HostEntry> entries = new ArrayList<OpenSshConfigFile.HostEntry>();
		// The man page doesn't say so, but the openssh parser (readconf.c)
		// starts out in active mode and thus always applies any lines that
		// occur before the first host block. We gather those options in a
		// HostEntry.
		OpenSshConfigFile.HostEntry defaults = new OpenSshConfigFile.HostEntry();
		OpenSshConfigFile.HostEntry current = defaults;
		entries.Add(defaults);
		string line;
		while ((line = reader.ReadLine()) != null) {
			line = line.Strip();
			if (line.IsEmpty()) {
				continue;
			}
			string[] parts = line.SplitRegex("[ \t]*[= \t]", 2);
			//$NON-NLS-1$
			string keyword = parts[0].Strip();
			if (keyword.IsEmpty()) {
				continue;
			}
			switch (keyword[0]) {
			case '#':
				continue;
			case '"':
				// Although the ssh-config man page doesn't say so, the openssh
				// parser does allow quoted keywords.
				List<string> dequoted = ParseList(keyword);
				keyword = dequoted.IsEmpty() ? "" : dequoted.Get(0);
				//$NON-NLS-1$
				break;
			default:
				// Keywords never contain hashes, nor whitespace
				int i = keyword.IndexOfOrdinal('#');
				if (i >= 0) {
					keyword = keyword.SubstringTo(0, i);
				}
				break;
			}
			if (keyword.IsEmpty()) {
				continue;
			}
			// man 5 ssh-config says lines had the format "keyword arguments",
			// with no indication that arguments were optional. However, let's
			// not crap out on missing arguments. See bug 444319.
			string argValue = parts.Length > 1 ? parts[1].Strip() : "";
			//$NON-NLS-1$
			if (StringUtils.EqualsIgnoreCase(SshConstants.Host, keyword)) {
				current = new OpenSshConfigFile.HostEntry(ParseList(argValue));
				entries.Add(current);
				continue;
			}
			if (OpenSshConfigFile.HostEntry.IsListKey(keyword)) {
				List<string> args = Validate(keyword, ParseList(argValue));
				current.SetValue(keyword, args);
			}
			else if (!argValue.IsEmpty()) {
				List<string> args = ParseList(argValue);
				string arg = args.IsEmpty() ? "" : args.Get(0);
				//$NON-NLS-1$
				argValue = Validate(keyword, arg);
				current.SetValue(keyword, argValue);
			}
		}
		return entries;
	}

	/// <summary>
	/// Splits the argument into a list of whitespace-separated elements.
	/// Elements containing whitespace must be quoted and will be de-quoted.
	/// Backslash-escapes are handled for quotes and blanks.
	/// </summary>
	/// <param name="argument">
	/// argument part of the configuration line as read from the
	///            config file
	/// </param>
	/// <returns>
	/// a <c>List</c> of elements, possibly empty and possibly
	///         containing empty elements, but not containing <c>null</c>
	/// </returns>
	private static List<string> ParseList(string argument) {
		List<string> result = new ArrayList<string>(4);
		int start = 0;
		int length = argument.Length;
		while (start < length) {
			// Skip whitespace
			char ch = argument[start];
			if (Character.IsWhitespace(ch)) {
				start++;
			}
			else if (ch == '#') {
				break;
				// Comment start
			}
			else {
				// Parse one token now.
				start = ParseToken(argument, start, length, result);
			}
		}
		return result;
	}

	/// <summary>
	/// Parses a token up to the next whitespace not inside a string quoted by
	/// single or double quotes. Inside a string, quotes can be escaped by
	/// backslash characters. Outside of a string, "\ " can be used to include a
	/// space in a token; inside a string "\ " is taken literally as '\' followed
	/// by ' '.
	/// </summary>
	/// <param name="argument">to parse the token out of</param>
	/// <param name="from">index at the beginning of the token</param>
	/// <param name="to">index one after the last character to look at</param>
	/// <param name="result">a list collecting tokens to which the parsed token is added</param>
	/// <returns>the index after the token</returns>
	private static int ParseToken(string argument, int from, int to, List<string> result) {
		StringBuilder b = new StringBuilder();
		int i = from;
		char quote = unchecked((char)(0));
		bool escaped = false;
		while (i < to) {
			char ch = argument[i];
			switch (ch) {
			case '"':
			case '\'':
				if (quote == 0) {
					if (escaped) {
						b.Append(ch);
					}
					else {
						quote = ch;
					}
				}
				else if (!escaped && quote == ch) {
					quote = unchecked((char)(0));
				}
				else {
					b.Append(ch);
				}
				escaped = false;
				break;
			case '\\':
				if (escaped) {
					b.Append(ch);
				}
				escaped = !escaped;
				break;
			case ' ':
				if (quote == 0) {
					if (escaped) {
						b.Append(ch);
						escaped = false;
					}
					else {
						goto SCAN_break;
					}
				}
				else {
					if (escaped) {
						b.Append('\\');
					}
					b.Append(ch);
					escaped = false;
				}
				break;
			default:
				if (escaped) {
					b.Append('\\');
				}
				if (quote == 0 && Character.IsWhitespace(ch)) {
					goto SCAN_break;
				}
				b.Append(ch);
				escaped = false;
				break;
			}
			i++;
		}
		SCAN_break: ;
		if (b.Length() > 0) {
			result.Add(b.ToString());
		}
		return i;
	}

	/// <summary>
	/// Hook to perform validation on a single value, or to sanitize it. If this
	/// throws an (unchecked) exception, parsing of the file is abandoned.
	/// </summary>
	/// <param name="key">of the entry</param>
	/// <param name="value">as read from the config file</param>
	/// <returns>the validated and possibly sanitized value</returns>
	protected internal virtual string Validate(string key, string value) {
		if (SshConstants.PreferredAuthentications.EqualsIgnoreCase(key)) {
			return StripWhitespace(value);
		}
		return value;
	}

	/// <summary>
	/// Hook to perform validation on values, or to sanitize them. If this throws
	/// an (unchecked) exception, parsing of the file is abandoned.
	/// </summary>
	/// <param name="key">of the entry</param>
	/// <param name="value">list of arguments as read from the config file</param>
	/// <returns>
	/// a <c>List</c> of values, possibly empty and possibly containing
	///         empty elements, but not containing <c>null</c>
	/// </returns>
	protected internal virtual List<string> Validate(string key, List<string> value) {
		return value;
	}

	/// <summary>
	/// Tells whether a given <c>name</c> matches the given list of patterns,
	/// accounting for negative matches.
	/// </summary>
	/// <param name="patterns">
	/// to test <c>name</c> against; any pattern starting with an
	///            exclamation mark is a negative pattern
	/// </param>
	/// <param name="name">to test</param>
	/// <returns>
	/// <c>true</c> if the <c>name</c> matches at least one of the
	///         non-negative patterns and none of the negative patterns,
	///         <c>false</c> otherwise
	/// </returns>
	public static bool PatternMatch(Iterable<string> patterns, string name) {
		bool doesMatch = false;
		foreach (string pattern in patterns) {
			if (pattern.StartsWithOrdinal("!")) {
				//$NON-NLS-1$
				if (PatternMatches(pattern.Substring(1), name)) {
					return false;
				}
			}
			else if (!doesMatch && PatternMatches(pattern, name)) {
				doesMatch = true;
			}
		}
		return doesMatch;
	}

	private static bool PatternMatches(string pattern, string name) {
		if (pattern.IndexOfOrdinal('*') >= 0 || pattern.IndexOfOrdinal('?') >= 0) {
			FileNameMatcher fn;
			try {
				fn = new FileNameMatcher(pattern, null);
			}
			catch (InvalidPatternException e) {
				return false;
			}
			fn.Append(name);
			return fn.IsMatch();
		}
		// Not a pattern but a full host name
		return pattern.Equals(name);
	}

	private static string StripWhitespace(string value) {
		StringBuilder b = new StringBuilder();
		int length = value.Length;
		for (int i = 0; i < length; i++) {
			char ch = value[i];
			if (!Character.IsWhitespace(ch)) {
				b.Append(ch);
			}
		}
		return b.ToString();
	}

	private static File ToFile(string path, File home) {
		if (path.StartsWithOrdinal("~/") || path.StartsWithOrdinal("~" + File.separator)) {
			//$NON-NLS-1$ //$NON-NLS-2$
			return new File(home, path.Substring(2));
		}
		File ret = new File(path);
		if (ret.IsAbsolute()) {
			return ret;
		}
		return new File(home, path);
	}

	/// <summary>Converts a positive value into an <c>int</c>.</summary>
	/// <param name="value">to convert</param>
	/// <returns>the value, or -1 if it wasn't a positive integral value</returns>
	public static int Positive(string value) {
		if (value != null) {
			try {
				return Integer.ParseUnsignedInt(value);
			}
			catch (NumberFormatException e) {
				// Ignore
			}
		}
		return -1;
	}

	/// <summary>
	/// Converts a ssh config flag value (yes/true/on - no/false/off) into an
	/// <c>boolean</c>.
	/// </summary>
	/// <param name="value">to convert</param>
	/// <returns>
	/// <c>true</c> if <c>value</c> is "yes", "on", or "true";
	///         <c>false</c> otherwise
	/// </returns>
	public static bool Flag(string value) {
		if (value == null) {
			return false;
		}
		return SshConstants.Yes.Equals(value) || SshConstants.On.Equals(value) || SshConstants.True.Equals(value);
	}

	/// <summary>
	/// Converts an OpenSSH time value into a number of seconds. The format is
	/// defined by OpenSSH as a sequence of (positive) integers with suffixes for
	/// seconds, minutes, hours, days, and weeks.
	/// </summary>
	/// <param name="value">to convert</param>
	/// <returns>
	/// the parsed value as a number of seconds, or -1 if the value is
	///         not a valid OpenSSH time value
	/// </returns>
	/// <seealso href="https://man.openbsd.org/sshd_config.5#TIME_FORMATS"/>
	public static int TimeSpec(string value) {
		if (value == null) {
			return -1;
		}
		try {
			int length = value.Length;
			int i = 0;
			int seconds = 0;
			bool valueSeen = false;
			while (i < length) {
				// Skip whitespace
				char ch = value[i];
				if (Character.IsWhitespace(ch)) {
					i++;
					continue;
				}
				if (ch == '+') {
					// OpenSSH uses strtol with base 10: a leading plus sign is
					// allowed.
					i++;
				}
				int val = 0;
				int j = i;
				while (j < length) {
					ch = value[j++];
					if (ch >= '0' && ch <= '9') {
						val = JavaMath.AddExact(JavaMath.MultiplyExact(val, 10), ch - '0');
					}
					else {
						j--;
						break;
					}
				}
				if (i == j) {
					// No digits seen
					return -1;
				}
				i = j;
				int multiplier = 1;
				if (i < length) {
					ch = value[i++];
					switch (ch) {
					case 's':
					case 'S':
						break;
					case 'm':
					case 'M':
						multiplier = 60;
						break;
					case 'h':
					case 'H':
						multiplier = 3600;
						break;
					case 'd':
					case 'D':
						multiplier = 24 * 3600;
						break;
					case 'w':
					case 'W':
						multiplier = 7 * 24 * 3600;
						break;
					default:
						if (Character.IsWhitespace(ch)) {
							break;
						}
						// Invalid time spec
						return -1;
					}
				}
				seconds = JavaMath.AddExact(seconds, JavaMath.MultiplyExact(val, multiplier));
				valueSeen = true;
			}
			return valueSeen ? seconds : -1;
		}
		catch (System.ArithmeticException e) {
			// Overflow
			return -1;
		}
	}

	/// <summary>Retrieves the local user name as given in the constructor.</summary>
	/// <value>the user name</value>
	public virtual string LocalUserName => localUserName;

	/// <summary>
	/// A host entry from the ssh config file. Any merging of global values and
	/// of several matching host entries, %-substitutions, and ~ replacement have
	/// all been done.
	/// </summary>
	public class HostEntry : ISshConfigStore.IHostConfig {
		/// <summary>
		/// Keys that can be specified multiple times, building up a list. (I.e.,
		/// those are the keys that do not follow the general rule of "first
		/// occurrence wins".)
		/// </summary>
		[Sharpen.JavaName("MULTI_KEYS")] internal static readonly Set<string> MultiKeys;

		/// <summary>
		/// Keys that take a whitespace-separated list of elements as argument.
		/// Because the dequote-handling is different, we must handle those in
		/// the parser. There are a few other keys that take comma-separated
		/// lists as arguments, but for the parser those are single arguments
		/// that must be quoted if they contain whitespace, and taking them apart
		/// is the responsibility of the user of those keys.
		/// </summary>
		[Sharpen.JavaName("LIST_KEYS")] internal static readonly Set<string> ListKeys;

		/// <summary>
		/// OpenSSH has renamed some config keys. This maps old names to new
		/// names.
		/// </summary>
		[Sharpen.JavaName("ALIASES")] internal static readonly Map<string, string> Aliases;

		internal Map<string, string> options;

		internal Map<string, List<string>> multiOptions;

		internal Map<string, List<string>> listOptions;

		internal readonly List<string> patterns;

		/// <summary>Constructor used to build the merged entry; never matches anything</summary>
		public HostEntry() {
			this.patterns = Collections.EmptyList<string>();
		}

		/// <param name="patterns">to be used in matching against host name.</param>
		public HostEntry(List<string> patterns) {
			this.patterns = patterns;
		}

		internal virtual bool Matches(string hostName) {
			return OpenSshConfigFile.PatternMatch(patterns, hostName);
		}

		internal static string ToKey(string key) {
			string k = Aliases.Get(key);
			return k != null ? k : key;
		}

		/// <summary>
		/// Retrieves the value of a single-valued key, or the first if the key
		/// has multiple values. Keys are case-insensitive, so
		/// <c>getValue("HostName") == getValue("HOSTNAME")</c>.
		/// </summary>
		/// <param name="key">to get the value of</param>
		/// <returns>the value, or <c>null</c> if none</returns>
		public virtual string GetValue(string key) {
			string k = ToKey(key);
			string result = options != null ? options.Get(k) : null;
			if (result == null) {
				// Let's be lenient and return at least the first value from
				// a list-valued or multi-valued key.
				List<string> values = listOptions != null ? listOptions.Get(k) : null;
				if (values == null) {
					values = multiOptions != null ? multiOptions.Get(k) : null;
				}
				if (values != null && !values.IsEmpty()) {
					result = values.Get(0);
				}
			}
			return result;
		}

		/// <summary>
		/// Retrieves the values of a multi or list-valued key. Keys are
		/// case-insensitive, so
		/// <c>getValue("HostName") == getValue("HOSTNAME")</c>.
		/// </summary>
		/// <param name="key">to get the values of</param>
		/// <returns>a possibly empty list of values</returns>
		public virtual List<string> GetValues(string key) {
			string k = ToKey(key);
			List<string> values = listOptions != null ? listOptions.Get(k) : null;
			if (values == null) {
				values = multiOptions != null ? multiOptions.Get(k) : null;
			}
			if (values == null || values.IsEmpty()) {
				return new ArrayList<string>();
			}
			return new ArrayList<string>(values);
		}

		/// <summary>
		/// Sets the value of a single-valued key if it not set yet, or adds a
		/// value to a multi-valued key. If the value is <c>null</c>, the key is
		/// removed altogether, whether it is single-, list-, or multi-valued.
		/// </summary>
		/// <param name="key">to modify</param>
		/// <param name="value">to set or add</param>
		public virtual void SetValue(string key, string value) {
			string k = ToKey(key);
			if (value == null) {
				if (multiOptions != null) {
					multiOptions.Remove(k);
				}
				if (listOptions != null) {
					listOptions.Remove(k);
				}
				if (options != null) {
					options.Remove(k);
				}
				return;
			}
			if (MultiKeys.Contains(k)) {
				if (multiOptions == null) {
					multiOptions = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				}
				List<string> values = multiOptions.Get(k);
				if (values == null) {
					values = new ArrayList<string>(4);
					multiOptions.Put(k, values);
				}
				values.Add(value);
			}
			else {
				if (options == null) {
					options = new TreeMap<string, string>(Strings.CASE_INSENSITIVE_ORDER);
				}
				if (!options.ContainsKey(k)) {
					options.Put(k, value);
				}
			}
		}

		/// <summary>Sets the values of a multi- or list-valued key.</summary>
		/// <param name="key">to set</param>
		/// <param name="values">a non-empty list of values</param>
		public virtual void SetValue(string key, List<string> values) {
			if (values.IsEmpty()) {
				return;
			}
			string k = ToKey(key);
			// Check multi-valued keys first; because of the replacement
			// strategy, they must take precedence over list-valued keys
			// which always follow the "first occurrence wins" strategy.
			//
			// Note that SendEnv is a multi-valued list-valued key. (It's
			// rather immaterial for JGit, though.)
			if (MultiKeys.Contains(k)) {
				if (multiOptions == null) {
					multiOptions = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				}
				List<string> items = multiOptions.Get(k);
				if (items == null) {
					items = new ArrayList<string>(values);
					multiOptions.Put(k, items);
				}
				else {
					items.AddAll(values);
				}
			}
			else {
				if (listOptions == null) {
					listOptions = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				}
				if (!listOptions.ContainsKey(k)) {
					listOptions.Put(k, values);
				}
			}
		}

		/// <summary>Does the key take a whitespace-separated list of values?</summary>
		/// <param name="key">to check</param>
		/// <returns><c>true</c> if the key is a list-valued key.</returns>
		public static bool IsListKey(string key) {
			return ListKeys.Contains(ToKey(key));
		}

		internal virtual void Merge(OpenSshConfigFile.HostEntry entry) {
			if (entry == null) {
				// Can occur if we could not read the config file
				return;
			}
			if (entry.options != null) {
				if (options == null) {
					options = new TreeMap<string, string>(Strings.CASE_INSENSITIVE_ORDER);
				}
				foreach (Map.Entry<string, string> item in entry.options.EntrySet()) {
					if (!options.ContainsKey(item.GetKey())) {
						options.Put(item.GetKey(), item.GetValue());
					}
				}
			}
			if (entry.listOptions != null) {
				if (listOptions == null) {
					listOptions = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				}
				foreach (Map.Entry<string, List<string>> item in entry.listOptions.EntrySet()) {
					if (!listOptions.ContainsKey(item.GetKey())) {
						listOptions.Put(item.GetKey(), item.GetValue());
					}
				}
			}
			if (entry.multiOptions != null) {
				if (multiOptions == null) {
					multiOptions = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				}
				foreach (Map.Entry<string, List<string>> item in entry.multiOptions.EntrySet()) {
					List<string> values = multiOptions.Get(item.GetKey());
					if (values == null) {
						values = new ArrayList<string>(item.GetValue());
						multiOptions.Put(item.GetKey(), values);
					}
					else {
						values.AddAll(item.GetValue());
					}
				}
			}
		}

		internal List<string> Substitute(List<string> values, string allowed, OpenSshConfigFile.Replacer r, bool withEnv) {
			List<string> result = new ArrayList<string>(values.Size());
			foreach (string value in values) {
				result.Add(r.Substitute(value, allowed, withEnv));
			}
			return result;
		}

		internal List<string> ReplaceTilde(List<string> values, File home) {
			List<string> result = new ArrayList<string>(values.Size());
			foreach (string value in values) {
				result.Add(OpenSshConfigFile.ToFile(value, home).GetPath());
			}
			return result;
		}

		internal virtual void Substitute(string originalHostName, int port, string userName, string localUserName, File home, bool fillDefaults) {
			int p = port > 0 ? port : OpenSshConfigFile.Positive(GetValue(SshConstants.Port));
			if (p <= 0) {
				p = SshConstants.SshDefaultPort;
			}
			string u = !StringUtils.IsEmptyOrNull(userName) ? userName : GetValue(SshConstants.User);
			if (u == null || u.IsEmpty()) {
				u = localUserName;
			}
			OpenSshConfigFile.Replacer r = new OpenSshConfigFile.Replacer(originalHostName, p, u, localUserName, home);
			if (options != null) {
				// HOSTNAME first
				string hostName = options.Get(SshConstants.HostName);
				if (hostName == null || hostName.IsEmpty()) {
					options.Put(SshConstants.HostName, originalHostName);
				}
				else {
					hostName = r.Substitute(hostName, "h", false);
					//$NON-NLS-1$
					options.Put(SshConstants.HostName, hostName);
					r.Update('h', hostName);
				}
			}
			else if (fillDefaults) {
				SetValue(SshConstants.HostName, originalHostName);
			}
			if (multiOptions != null) {
				List<string> values = multiOptions.Get(SshConstants.IdentityFile);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DefaultTokens, r, true);
					values = ReplaceTilde(values, home);
					multiOptions.Put(SshConstants.IdentityFile, values);
				}
				values = multiOptions.Get(SshConstants.CertificateFile);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DefaultTokens, r, true);
					values = ReplaceTilde(values, home);
					multiOptions.Put(SshConstants.CertificateFile, values);
				}
			}
			if (listOptions != null) {
				List<string> values = listOptions.Get(SshConstants.UserKnownHostsFile);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DefaultTokens, r, true);
					values = ReplaceTilde(values, home);
					listOptions.Put(SshConstants.UserKnownHostsFile, values);
				}
			}
			if (options != null) {
				// HOSTNAME already done above
				string value = options.Get(SshConstants.IdentityAgent);
				if (value != null && !SshConstants.None.Equals(value) && !SshConstants.EnvSshAuthSocket.Equals(value)) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DefaultTokens, true);
					value = OpenSshConfigFile.ToFile(value, home).GetPath();
					options.Put(SshConstants.IdentityAgent, value);
				}
				value = options.Get(SshConstants.ControlPath);
				if (value != null) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DefaultTokens, true);
					value = OpenSshConfigFile.ToFile(value, home).GetPath();
					options.Put(SshConstants.ControlPath, value);
				}
				value = options.Get(SshConstants.LocalCommand);
				if (value != null) {
					value = r.Substitute(value, "CdhLlnprTu", false);
					//$NON-NLS-1$
					options.Put(SshConstants.LocalCommand, value);
				}
				value = options.Get(SshConstants.RemoteCommand);
				if (value != null) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DefaultTokens, false);
					options.Put(SshConstants.RemoteCommand, value);
				}
				value = options.Get(SshConstants.ProxyCommand);
				if (value != null) {
					value = r.Substitute(value, "hnpr", false);
					//$NON-NLS-1$
					options.Put(SshConstants.ProxyCommand, value);
				}
			}
			// Match is not implemented and would need to be done elsewhere
			// anyway.
			if (fillDefaults) {
				string s = options.Get(SshConstants.User);
				if (StringUtils.IsEmptyOrNull(s)) {
					options.Put(SshConstants.User, u);
				}
				if (OpenSshConfigFile.Positive(options.Get(SshConstants.Port)) <= 0) {
					options.Put(SshConstants.Port, Integer.ToString(p));
				}
				if (OpenSshConfigFile.Positive(options.Get(SshConstants.ConnectionAttempts)) <= 0) {
					options.Put(SshConstants.ConnectionAttempts, "1");
					//$NON-NLS-1$
				}
			}
		}

		/// <summary>
		/// Retrieves an unmodifiable map of all single-valued options, with
		/// case-insensitive lookup by keys.
		/// </summary>
		/// <value>all single-valued options</value>
		public virtual Map<string, string> Options {
			get {
				if (options == null) {
					return Collections.EmptyMap<string, string>();
				}
				return Collections.UnmodifiableMap<string, string>(options);
			}
		}

		/// <summary>
		/// Retrieves an unmodifiable map of all multi-valued options, with
		/// case-insensitive lookup by keys.
		/// </summary>
		/// <value>all multi-valued options</value>
		public virtual Map<string, List<string>> MultiValuedOptions {
			get {
				if (listOptions == null && multiOptions == null) {
					return Collections.EmptyMap<string, List<string>>();
				}
				Map<string, List<string>> allValues = new TreeMap<string, List<string>>(Strings.CASE_INSENSITIVE_ORDER);
				if (multiOptions != null) {
					allValues.PutAll(multiOptions);
				}
				if (listOptions != null) {
					allValues.PutAll(listOptions);
				}
				return Collections.UnmodifiableMap<string, List<string>>(allValues);
			}
		}

		public override string ToString() {
			return "HostEntry [options=" + options + ", multiOptions=" + multiOptions + ", listOptions=" + listOptions + "]";
		}

		static HostEntry() {
			MultiKeys = new TreeSet<string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				MultiKeys.Add(SshConstants.CertificateFile);
				MultiKeys.Add(SshConstants.IdentityFile);
				MultiKeys.Add(SshConstants.LocalForward);
				MultiKeys.Add(SshConstants.RemoteForward);
				MultiKeys.Add(SshConstants.SendEnv);
			}
			ListKeys = new TreeSet<string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				ListKeys.Add(SshConstants.CanonicalDomains);
				ListKeys.Add(SshConstants.GlobalKnownHostsFile);
				ListKeys.Add(SshConstants.SendEnv);
				ListKeys.Add(SshConstants.UserKnownHostsFile);
				ListKeys.Add(SshConstants.AddKeysToAgent);
				// confirm timeSpec
			}
			Aliases = new TreeMap<string, string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				// See https://github.com/openssh/openssh-portable/commit/ee9c0da80
				Aliases.Put("PubkeyAcceptedKeyTypes", SshConstants.PubkeyAcceptedAlgorithms);
			}
		}
	}

	internal class Replacer {
		/// <summary>Tokens applicable to most keys.</summary>
		/// <seealso href="https://man.openbsd.org/ssh_config.5#TOKENS"/>
		[Sharpen.JavaName("DEFAULT_TOKENS")] public const string DefaultTokens = "CdhLlnpru";

		//$NON-NLS-1$
		internal readonly Map<char?, string> replacements = new HashMap<char?, string>();

		public Replacer(string host, int port, string user, string localUserName, File home) {
			replacements.Put(Character.ValueOf('%'), "%");
			//$NON-NLS-1$
			replacements.Put(Character.ValueOf('d'), home.GetPath());
			replacements.Put(Character.ValueOf('h'), host);
			string localhost = SystemReader.GetInstance().Hostname;
			replacements.Put(Character.ValueOf('l'), localhost);
			int period = localhost.IndexOfOrdinal('.');
			if (period > 0) {
				localhost = localhost.SubstringTo(0, period);
			}
			replacements.Put(Character.ValueOf('L'), localhost);
			replacements.Put(Character.ValueOf('n'), host);
			replacements.Put(Character.ValueOf('p'), Integer.ToString(port));
			replacements.Put(Character.ValueOf('r'), user == null ? "" : user);
			//$NON-NLS-1$
			replacements.Put(Character.ValueOf('u'), localUserName);
			replacements.Put(Character.ValueOf('C'), Substitute("%l%h%p%r", "hlpr", false));
			//$NON-NLS-1$ //$NON-NLS-2$
			replacements.Put(Character.ValueOf('T'), "NONE");
			//$NON-NLS-1$
		}

		public virtual void Update(char key, string value) {
			replacements.Put(Character.ValueOf(key), value);
			if ("lhpr".IndexOfOrdinal(key) >= 0) {
				//$NON-NLS-1$
				replacements.Put(Character.ValueOf('C'), Substitute("%l%h%p%r", "hlpr", false));
				//$NON-NLS-1$ //$NON-NLS-2$
			}
		}

		public virtual string Substitute(string input, string allowed, bool withEnv) {
			if (input == null || input.Length <= 1 || (input.IndexOfOrdinal('%') < 0 && (!withEnv || input.IndexOfOrdinal("${") < 0))) {
				//$NON-NLS-1$
				return input;
			}
			StringBuilder builder = new StringBuilder();
			int start = 0;
			int length = input.Length;
			while (start < length) {
				char ch = input[start];
				switch (ch) {
				case '%':
					if (start + 1 >= length) {
						break;
					}
					string replacement = null;
					ch = input[start + 1];
					if (ch == '%' || allowed.IndexOfOrdinal(ch) >= 0) {
						replacement = replacements.Get(Character.ValueOf(ch));
					}
					if (replacement == null) {
						builder.Append('%').Append(ch);
					}
					else {
						builder.Append(replacement);
					}
					start += 2;
					continue;
				case '$':
					if (!withEnv || start + 2 >= length) {
						break;
					}
					ch = input[start + 1];
					if (ch == '{') {
						int close = input.IndexOfOrdinal('}', start + 2);
						if (close > start + 2) {
							string variable = SystemReader.GetInstance().Getenv(input.SubstringTo(start + 2, close));
							if (!StringUtils.IsEmptyOrNull(variable)) {
								builder.Append(variable);
							}
							start = close + 1;
							continue;
						}
					}
					ch = '$';
					break;
				default:
					break;
				}
				builder.Append(ch);
				start++;
			}
			return builder.ToString();
		}
	}

	public override string ToString() {
		return "OpenSshConfig [home=" + home + ", configFile=" + configFile + ", lastModified=" + lastModified + ", state=" + state + "]";
	}

	ISshConfigStore.IHostConfig ISshConfigStore.Lookup(string a0, int a1, string a2) {
		return Lookup(a0, a1, a2);
	}

	ISshConfigStore.IHostConfig ISshConfigStore.LookupDefault(string a0, int a1, string a2) {
		return LookupDefault(a0, a1, a2);
	}
}
