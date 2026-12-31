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
using InvalidPatternException = NGit.Errors.InvalidPatternException;
using SshConfigStore = NGit.Transport.SshConfigStore;
using SshConstants = NGit.Transport.SshConstants;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/*
 * Fairly complete configuration parser for the openssh ~/.ssh/config file.
 * <p>
 * Apache MINA sshd 2.1.0 has parsers for this, but it is buggy. Therefore we
 * implement our own parser to read an openssh configuration file.
 * </p>
 * <p>
 * Limitations compared to the full openssh 7.5 parser:
 * </p>
 * <ul>
 * <li>This parser does not handle Match or Include keywords.
 * <li>This parser does not do host name canonicalization.
 * </ul>
 * <p>
 * Note that openssh's readconf.c is a validating parser; this parser does not
 * validate entries.
 * </p>
 * <p>
 * This config does %-substitutions for the following tokens:
 * </p>
 * <ul>
 * <li>%% - single %
 * <li>%C - short-hand for %l%h%p%r.
 * <li>%d - home directory path
 * <li>%h - remote host name
 * <li>%L - local host name without domain
 * <li>%l - FQDN of the local host
 * <li>%n - host name as specified in {@link #lookup(String, int, String)}
 * <li>%p - port number; if not given in {@link #lookup(String, int, String)}
 * replaced only if set in the config
 * <li>%r - remote user name; if not given in
 * {@link #lookup(String, int, String)} replaced only if set in the config
 * <li>%u - local user name
 * </ul>
 * <p>
 * %i is not handled; Java has no concept of a "user ID". %T is always replaced
 * by NONE.
 * </p>
 *
 * @see <a href="http://man.openbsd.org/OpenBSD-current/man5/ssh_config.5">man
 *      ssh-config</a>
 */
public class OpenSshConfigFile : SshConfigStore {
	/* The user's home directory, as key files may be relative to here. */
	private readonly File home;

	/* The .ssh/config file we read and monitor for updates. */
	private readonly File configFile;

	/* User name of the user on the host OS. */
	private readonly string localUserName;

	/* Modification time of {@link #configFile} when it was last loaded. */
	private Instant lastModified;

	/*
	 * Encapsulates entries read out of the configuration file, and a cache of
	 * fully resolved entries created from that.
	 */
	internal class State {
		internal List<OpenSshConfigFile.HostEntry> entries = new ArrayList<OpenSshConfigFile.HostEntry>();

		// Previous lookups, keyed by user@hostname:port
		internal Map<string, OpenSshConfigFile.HostEntry> hosts = new HashMap<string, OpenSshConfigFile.HostEntry>();

		public override string ToString() {
			return "State [entries=" + entries + ", hosts=" + hosts + "]";
		}
	}

	/* State read from the config file, plus the cache. */
	private OpenSshConfigFile.State state;

	/*
	 * Creates a new {@link OpenSshConfigFile} that will read the config from
	 * file {@code config} use the given file {@code home} as "home" directory.
	 *
	 * @param home
	 *            user's home directory for the purpose of ~ replacement
	 * @param config
	 *            file to load.
	 * @param localUserName
	 *            user name of the current user on the local host OS
	 */
	public OpenSshConfigFile(File home, File config, string localUserName) {
		this.home = home;
		this.configFile = config;
		this.localUserName = localUserName;
		state = new OpenSshConfigFile.State();
	}

	/*
	 * Locate the configuration for a specific host request.
	 *
	 * @param hostName
	 *            the name the user has supplied to the SSH tool. This may be a
	 *            real host name, or it may just be a "Host" block in the
	 *            configuration file.
	 * @param port
	 *            the user supplied; &lt;= 0 if none
	 * @param userName
	 *            the user supplied, may be {@code null} or empty if none given
	 * @return the configuration for the requested name.
	 */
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
			Instant mtime = FS.DETECTED.LastModifiedInstant(configFile);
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
			if (StringUtils.EqualsIgnoreCase(SshConstants.HOST, keyword)) {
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

	/*
	 * Splits the argument into a list of whitespace-separated elements.
	 * Elements containing whitespace must be quoted and will be de-quoted.
	 * Backslash-escapes are handled for quotes and blanks.
	 *
	 * @param argument
	 *            argument part of the configuration line as read from the
	 *            config file
	 * @return a {@link List} of elements, possibly empty and possibly
	 *         containing empty elements, but not containing {@code null}
	 */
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

	/*
	 * Parses a token up to the next whitespace not inside a string quoted by
	 * single or double quotes. Inside a string, quotes can be escaped by
	 * backslash characters. Outside of a string, "\ " can be used to include a
	 * space in a token; inside a string "\ " is taken literally as '\' followed
	 * by ' '.
	 *
	 * @param argument
	 *            to parse the token out of
	 * @param from
	 *            index at the beginning of the token
	 * @param to
	 *            index one after the last character to look at
	 * @param result
	 *            a list collecting tokens to which the parsed token is added
	 * @return the index after the token
	 */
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

	/*
	 * Hook to perform validation on a single value, or to sanitize it. If this
	 * throws an (unchecked) exception, parsing of the file is abandoned.
	 *
	 * @param key
	 *            of the entry
	 * @param value
	 *            as read from the config file
	 * @return the validated and possibly sanitized value
	 */
	protected internal virtual string Validate(string key, string value) {
		if (SshConstants.PREFERRED_AUTHENTICATIONS.EqualsIgnoreCase(key)) {
			return StripWhitespace(value);
		}
		return value;
	}

	/*
	 * Hook to perform validation on values, or to sanitize them. If this throws
	 * an (unchecked) exception, parsing of the file is abandoned.
	 *
	 * @param key
	 *            of the entry
	 * @param value
	 *            list of arguments as read from the config file
	 * @return a {@link List} of values, possibly empty and possibly containing
	 *         empty elements, but not containing {@code null}
	 */
	protected internal virtual List<string> Validate(string key, List<string> value) {
		return value;
	}

	/*
	 * Tells whether a given {@code name} matches the given list of patterns,
	 * accounting for negative matches.
	 *
	 * @param patterns
	 *            to test {@code name} against; any pattern starting with an
	 *            exclamation mark is a negative pattern
	 * @param name
	 *            to test
	 * @return {@code true} if the {@code name} matches at least one of the
	 *         non-negative patterns and none of the negative patterns,
	 *         {@code false} otherwise
	 * @since 7.1
	 */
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

	/*
	 * Converts a positive value into an {@code int}.
	 *
	 * @param value
	 *            to convert
	 * @return the value, or -1 if it wasn't a positive integral value
	 */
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

	/*
	 * Converts a ssh config flag value (yes/true/on - no/false/off) into an
	 * {@code boolean}.
	 *
	 * @param value
	 *            to convert
	 * @return {@code true} if {@code value} is "yes", "on", or "true";
	 *         {@code false} otherwise
	 */
	public static bool Flag(string value) {
		if (value == null) {
			return false;
		}
		return SshConstants.YES.Equals(value) || SshConstants.ON.Equals(value) || SshConstants.TRUE.Equals(value);
	}

	/*
	 * Converts an OpenSSH time value into a number of seconds. The format is
	 * defined by OpenSSH as a sequence of (positive) integers with suffixes for
	 * seconds, minutes, hours, days, and weeks.
	 *
	 * @param value
	 *            to convert
	 * @return the parsed value as a number of seconds, or -1 if the value is
	 *         not a valid OpenSSH time value
	 * @see <a href="https://man.openbsd.org/sshd_config.5#TIME_FORMATS">OpenBSD
	 *      man 5 sshd_config, section TIME FORMATS</a>
	 */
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

	/*
	 * Retrieves the local user name as given in the constructor.
	 *
	 * @return the user name
	 */
	public virtual string LocalUserName => localUserName;

	/*
	 * A host entry from the ssh config file. Any merging of global values and
	 * of several matching host entries, %-substitutions, and ~ replacement have
	 * all been done.
	 */
	public class HostEntry : SshConfigStore.HostConfig {
		/*
		 * Keys that can be specified multiple times, building up a list. (I.e.,
		 * those are the keys that do not follow the general rule of "first
		 * occurrence wins".)
		 */
		internal static readonly Set<string> MULTI_KEYS;

		/*
		 * Keys that take a whitespace-separated list of elements as argument.
		 * Because the dequote-handling is different, we must handle those in
		 * the parser. There are a few other keys that take comma-separated
		 * lists as arguments, but for the parser those are single arguments
		 * that must be quoted if they contain whitespace, and taking them apart
		 * is the responsibility of the user of those keys.
		 */
		internal static readonly Set<string> LIST_KEYS;

		/*
		 * OpenSSH has renamed some config keys. This maps old names to new
		 * names.
		 */
		internal static readonly Map<string, string> ALIASES;

		internal Map<string, string> options;

		internal Map<string, List<string>> multiOptions;

		internal Map<string, List<string>> listOptions;

		internal readonly List<string> patterns;

		/*
		 * Constructor used to build the merged entry; never matches anything
		 */
		public HostEntry() {
			this.patterns = Collections.EmptyList<string>();
		}

		/*
		 * @param patterns
		 *            to be used in matching against host name.
		 */
		public HostEntry(List<string> patterns) {
			this.patterns = patterns;
		}

		internal virtual bool Matches(string hostName) {
			return OpenSshConfigFile.PatternMatch(patterns, hostName);
		}

		internal static string ToKey(string key) {
			string k = ALIASES.Get(key);
			return k != null ? k : key;
		}

		/*
		 * Retrieves the value of a single-valued key, or the first if the key
		 * has multiple values. Keys are case-insensitive, so
		 * {@code getValue("HostName") == getValue("HOSTNAME")}.
		 *
		 * @param key
		 *            to get the value of
		 * @return the value, or {@code null} if none
		 */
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

		/*
		 * Retrieves the values of a multi or list-valued key. Keys are
		 * case-insensitive, so
		 * {@code getValue("HostName") == getValue("HOSTNAME")}.
		 *
		 * @param key
		 *            to get the values of
		 * @return a possibly empty list of values
		 */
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

		/*
		 * Sets the value of a single-valued key if it not set yet, or adds a
		 * value to a multi-valued key. If the value is {@code null}, the key is
		 * removed altogether, whether it is single-, list-, or multi-valued.
		 *
		 * @param key
		 *            to modify
		 * @param value
		 *            to set or add
		 */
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
			if (MULTI_KEYS.Contains(k)) {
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

		/*
		 * Sets the values of a multi- or list-valued key.
		 *
		 * @param key
		 *            to set
		 * @param values
		 *            a non-empty list of values
		 */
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
			if (MULTI_KEYS.Contains(k)) {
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

		/*
		 * Does the key take a whitespace-separated list of values?
		 *
		 * @param key
		 *            to check
		 * @return {@code true} if the key is a list-valued key.
		 */
		public static bool IsListKey(string key) {
			return LIST_KEYS.Contains(ToKey(key));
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
			int p = port > 0 ? port : OpenSshConfigFile.Positive(GetValue(SshConstants.PORT));
			if (p <= 0) {
				p = SshConstants.SSH_DEFAULT_PORT;
			}
			string u = !StringUtils.IsEmptyOrNull(userName) ? userName : GetValue(SshConstants.USER);
			if (u == null || u.IsEmpty()) {
				u = localUserName;
			}
			OpenSshConfigFile.Replacer r = new OpenSshConfigFile.Replacer(originalHostName, p, u, localUserName, home);
			if (options != null) {
				// HOSTNAME first
				string hostName = options.Get(SshConstants.HOST_NAME);
				if (hostName == null || hostName.IsEmpty()) {
					options.Put(SshConstants.HOST_NAME, originalHostName);
				}
				else {
					hostName = r.Substitute(hostName, "h", false);
					//$NON-NLS-1$
					options.Put(SshConstants.HOST_NAME, hostName);
					r.Update('h', hostName);
				}
			}
			else if (fillDefaults) {
				SetValue(SshConstants.HOST_NAME, originalHostName);
			}
			if (multiOptions != null) {
				List<string> values = multiOptions.Get(SshConstants.IDENTITY_FILE);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, r, true);
					values = ReplaceTilde(values, home);
					multiOptions.Put(SshConstants.IDENTITY_FILE, values);
				}
				values = multiOptions.Get(SshConstants.CERTIFICATE_FILE);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, r, true);
					values = ReplaceTilde(values, home);
					multiOptions.Put(SshConstants.CERTIFICATE_FILE, values);
				}
			}
			if (listOptions != null) {
				List<string> values = listOptions.Get(SshConstants.USER_KNOWN_HOSTS_FILE);
				if (values != null) {
					values = Substitute(values, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, r, true);
					values = ReplaceTilde(values, home);
					listOptions.Put(SshConstants.USER_KNOWN_HOSTS_FILE, values);
				}
			}
			if (options != null) {
				// HOSTNAME already done above
				string value = options.Get(SshConstants.IDENTITY_AGENT);
				if (value != null && !SshConstants.NONE.Equals(value) && !SshConstants.ENV_SSH_AUTH_SOCKET.Equals(value)) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, true);
					value = OpenSshConfigFile.ToFile(value, home).GetPath();
					options.Put(SshConstants.IDENTITY_AGENT, value);
				}
				value = options.Get(SshConstants.CONTROL_PATH);
				if (value != null) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, true);
					value = OpenSshConfigFile.ToFile(value, home).GetPath();
					options.Put(SshConstants.CONTROL_PATH, value);
				}
				value = options.Get(SshConstants.LOCAL_COMMAND);
				if (value != null) {
					value = r.Substitute(value, "CdhLlnprTu", false);
					//$NON-NLS-1$
					options.Put(SshConstants.LOCAL_COMMAND, value);
				}
				value = options.Get(SshConstants.REMOTE_COMMAND);
				if (value != null) {
					value = r.Substitute(value, OpenSshConfigFile.Replacer.DEFAULT_TOKENS, false);
					options.Put(SshConstants.REMOTE_COMMAND, value);
				}
				value = options.Get(SshConstants.PROXY_COMMAND);
				if (value != null) {
					value = r.Substitute(value, "hnpr", false);
					//$NON-NLS-1$
					options.Put(SshConstants.PROXY_COMMAND, value);
				}
			}
			// Match is not implemented and would need to be done elsewhere
			// anyway.
			if (fillDefaults) {
				string s = options.Get(SshConstants.USER);
				if (StringUtils.IsEmptyOrNull(s)) {
					options.Put(SshConstants.USER, u);
				}
				if (OpenSshConfigFile.Positive(options.Get(SshConstants.PORT)) <= 0) {
					options.Put(SshConstants.PORT, Integer.ToString(p));
				}
				if (OpenSshConfigFile.Positive(options.Get(SshConstants.CONNECTION_ATTEMPTS)) <= 0) {
					options.Put(SshConstants.CONNECTION_ATTEMPTS, "1");
					//$NON-NLS-1$
				}
			}
		}

		/*
		 * Retrieves an unmodifiable map of all single-valued options, with
		 * case-insensitive lookup by keys.
		 *
		 * @return all single-valued options
		 */
		public virtual Map<string, string> Options {
			get {
				if (options == null) {
					return Collections.EmptyMap<string, string>();
				}
				return Collections.UnmodifiableMap<string, string>(options);
			}
		}

		/*
		 * Retrieves an unmodifiable map of all multi-valued options, with
		 * case-insensitive lookup by keys.
		 *
		 * @return all multi-valued options
		 */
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
			MULTI_KEYS = new TreeSet<string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				MULTI_KEYS.Add(SshConstants.CERTIFICATE_FILE);
				MULTI_KEYS.Add(SshConstants.IDENTITY_FILE);
				MULTI_KEYS.Add(SshConstants.LOCAL_FORWARD);
				MULTI_KEYS.Add(SshConstants.REMOTE_FORWARD);
				MULTI_KEYS.Add(SshConstants.SEND_ENV);
			}
			LIST_KEYS = new TreeSet<string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				LIST_KEYS.Add(SshConstants.CANONICAL_DOMAINS);
				LIST_KEYS.Add(SshConstants.GLOBAL_KNOWN_HOSTS_FILE);
				LIST_KEYS.Add(SshConstants.SEND_ENV);
				LIST_KEYS.Add(SshConstants.USER_KNOWN_HOSTS_FILE);
				LIST_KEYS.Add(SshConstants.ADD_KEYS_TO_AGENT);
				// confirm timeSpec
			}
			ALIASES = new TreeMap<string, string>(Strings.CASE_INSENSITIVE_ORDER);
			{
				// See https://github.com/openssh/openssh-portable/commit/ee9c0da80
				ALIASES.Put("PubkeyAcceptedKeyTypes", SshConstants.PUBKEY_ACCEPTED_ALGORITHMS);
			}
		}
	}

	internal class Replacer {
		/*
		 * Tokens applicable to most keys.
		 *
		 * @see <a href="https://man.openbsd.org/ssh_config.5#TOKENS">man
		 *      ssh_config</a>
		 */
		public const string DEFAULT_TOKENS = "CdhLlnpru";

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

	SshConfigStore.HostConfig SshConfigStore.Lookup(string a0, int a1, string a2) {
		return Lookup(a0, a1, a2);
	}

	SshConfigStore.HostConfig SshConfigStore.LookupDefault(string a0, int a1, string a2) {
		return LookupDefault(a0, a1, a2);
	}
}
