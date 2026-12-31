/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2009, Google, Inc.
 * Copyright (C) 2009, JetBrains s.r.o.
 * Copyright (C) 2007-2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2008, Thad Hughes <thadh@thad.corp.google.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using ConfigChangedEvent = NGit.Events.ConfigChangedEvent;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using FS = NGit.Util.FS;
using IConfigChangedListener = NGit.Events.IConfigChangedListener;
using JGitText = NGit.Internal.JGitText;
using ListenerHandle = NGit.Events.ListenerHandle;
using ListenerList = NGit.Events.ListenerList;
using RawParseUtils = NGit.Util.RawParseUtils;
using RefSpec = NGit.Transport.RefSpec;
using StringUtils = NGit.Util.StringUtils;

/// <summary>Git style <c>.config</c>, <c>.gitconfig</c>, <c>.gitmodules</c> file.</summary>
public class Config {
	[Sharpen.JavaName("EMPTY_STRING_ARRAY")] private static readonly string[] EmptyStringArray = new string[] {  };

	[Sharpen.JavaName("MAX_DEPTH")] private const int MaxDepth = 10;

	[Sharpen.JavaName("DEFAULT_GETTER")] private static readonly ITypedConfigGetter DefaultGetter = new DefaultTypedConfigGetter();

	private static ITypedConfigGetter typedGetter = DefaultGetter;

	/// <summary>the change listeners</summary>
	private readonly ListenerList listeners = new ListenerList();

	/// <summary>Immutable current state of the configuration data.</summary>
	/// <remarks>
	/// This state is copy-on-write. It should always contain an immutable list
	/// of the configuration keys/values.
	/// </remarks>
	private readonly AtomicReference<ConfigSnapshot> state;

	private readonly Config baseConfig;

	/// <summary>Magic value indicating a missing entry.</summary>
	/// <remarks>
	/// This value is tested for reference equality in some contexts, so we
	/// must ensure it is a special copy of the empty string.  It also must
	/// be treated like the empty string.
	/// </remarks>
	[Sharpen.JavaName("MISSING_ENTRY")] private static readonly string MissingEntry = Strings.New();

	/// <summary>Create a configuration with no default fallback.</summary>
	public Config() : this(null) {
	}

	/// <summary>Create an empty configuration with a fallback for missing keys.</summary>
	/// <param name="defaultConfig">
	/// the base configuration to be consulted when a key is missing
	///            from this configuration instance.
	/// </param>
	public Config(Config defaultConfig) {
		baseConfig = defaultConfig;
		state = new AtomicReference<ConfigSnapshot>(NewState());
	}

	/// <summary>Retrieves this config's base config.</summary>
	/// <value>the base configuration of this config.</value>
	public virtual Config BaseConfig => baseConfig;

	/// <summary>Check if a given string is the "missing" value.</summary>
	/// <param name="value">string to be checked.</param>
	/// <returns>true if the given string is the "missing" value.</returns>
	public static bool IsMissing(string value) {
		return ReferenceEquals(value, MissingEntry);
	}

	/// <summary>
	/// Globally sets a <see cref="ITypedConfigGetter"/> that is
	/// subsequently used to read typed values from all git configs.
	/// </summary>
	/// <param name="getter">to use; if <c>null</c> use the default getter.</param>
	public static void SetTypedConfigGetter(ITypedConfigGetter getter) {
		typedGetter = getter == null ? DefaultGetter : getter;
	}

	/// <summary>Escape the value before saving</summary>
	/// <param name="x">the value to escape</param>
	/// <returns>the escaped value</returns>
	internal static string EscapeValue(string x) {
		if (x.IsEmpty()) {
			return "";
			//$NON-NLS-1$
		}
		bool needQuote = x[0] == ' ' || x[x.Length - 1] == ' ';
		StringBuilder r = new StringBuilder(x.Length);
		for (int k = 0; k < x.Length; k++) {
			char c = x[k];
			// git-config(1) lists the limited set of supported escape sequences, but
			// the documentation is otherwise not especially normative. In particular,
			// which ones of these produce and/or require escaping and/or quoting
			// around them is not documented and was discovered by trial and error.
			// In summary:
			//
			// * Quotes are only required if there is leading/trailing whitespace or a
			//   comment character.
			// * Bytes that have a supported escape sequence are escaped, except for
			//   \b for some reason which isn't.
			// * Needing an escape sequence is not sufficient reason to quote the
			//   value.
			switch (c) {
			case '\u0000':
				// Unix command line calling convention cannot pass a '\0' as an
				// argument, so there is no equivalent way in C git to store a null byte
				// in a config value.
				throw new System.ArgumentException(JGitText.Get().configValueContainsNullByte);
			case '\n':
				r.Append('\\').Append('n');
				break;
			case '\t':
				r.Append('\\').Append('t');
				break;
			case '\u0008':
				// Doesn't match `git config foo.bar $'x\by'`, which doesn't escape the
				// \x08, but since both escaped and unescaped forms are readable, we'll
				// prefer internal consistency here.
				r.Append('\\').Append('b');
				break;
			case '\\':
				r.Append('\\').Append('\\');
				break;
			case '"':
				r.Append('\\').Append('"');
				break;
			case '#':
			case ';':
				needQuote = true;
				r.Append(c);
				break;
			default:
				r.Append(c);
				break;
			}
		}
		return needQuote ? '"' + r.ToString() + '"' : r.ToString();
	}

	internal static string EscapeSubsection(string x) {
		if (x.IsEmpty()) {
			return "\"\"";
			//$NON-NLS-1$
		}
		StringBuilder r = (new StringBuilder(x.Length + 2)).Append('"');
		for (int k = 0; k < x.Length; k++) {
			char c = x[k];
			// git-config(1) lists the limited set of supported escape sequences
			// (which is even more limited for subsection names than for values).
			switch (c) {
			case '\u0000':
				throw new System.ArgumentException(JGitText.Get().configSubsectionContainsNullByte);
			case '\n':
				throw new System.ArgumentException(JGitText.Get().configSubsectionContainsNewline);
			case '\\':
			case '"':
				r.Append('\\').Append(c);
				break;
			default:
				r.Append(c);
				break;
			}
		}
		return r.Append('"').ToString();
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual int GetInt(string section, string name, int defaultValue) {
		return GetInt(section, null, name, defaultValue);
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual int? GetInt(string section, string name) {
		return GetInt(section, null, name);
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual int GetInt(string section, string subsection, string name, int defaultValue) {
		int? v = typedGetter.GetInt(this, section, subsection, name, Integer.ValueOf(defaultValue));
		return v == null ? defaultValue : v.IntValue();
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual int? GetInt(string section, string subsection, string name) {
		return typedGetter.GetInt(this, section, subsection, name, null);
	}

	/// <summary>
	/// Obtain an integer value from the configuration which must be inside given
	/// range.
	/// </summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimum value</param>
	/// <param name="maxValue">maximum value</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual int GetIntInRange(string section, string name, int minValue, int maxValue, int defaultValue) {
		return GetIntInRange(section, null, name, minValue, maxValue, defaultValue);
	}

	/// <summary>
	/// Obtain an integer value from the configuration which must be inside given
	/// range.
	/// </summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimum value</param>
	/// <param name="maxValue">maximum value</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual int? GetIntInRange(string section, string name, int minValue, int maxValue) {
		return GetIntInRange(section, null, name, minValue, maxValue);
	}

	/// <summary>
	/// Obtain an integer value from the configuration which must be inside given
	/// range.
	/// </summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimum value</param>
	/// <param name="maxValue">maximum value</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual int GetIntInRange(string section, string subsection, string name, int minValue, int maxValue, int defaultValue) {
		int? v = typedGetter.GetIntInRange(this, section, subsection, name, minValue, maxValue, Integer.ValueOf(defaultValue));
		return v == null ? defaultValue : v.IntValue();
	}

	/// <summary>
	/// Obtain an integer value from the configuration which must be inside given
	/// range.
	/// </summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimum value</param>
	/// <param name="maxValue">maximum value</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual int? GetIntInRange(string section, string subsection, string name, int minValue, int maxValue) {
		return typedGetter.GetIntInRange(this, section, subsection, name, minValue, maxValue, null);
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual long GetLong(string section, string name, long defaultValue) {
		return GetLong(section, null, name, defaultValue);
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual long? GetLong(string section, string name) {
		return GetLong(section, null, name);
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	public virtual long GetLong(string section, string subsection, string name, long defaultValue) {
		long? v = typedGetter.GetLong(this, section, subsection, name, Long.ValueOf(defaultValue));
		return v == null ? defaultValue : v.LongValue();
	}

	/// <summary>Obtain an integer value from the configuration.</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>
	/// an integer value from the configuration, or <c>null</c> if not
	///         set.
	/// </returns>
	public virtual long? GetLong(string section, string subsection, string name) {
		return typedGetter.GetLong(this, section, subsection, name, null);
	}

	/// <summary>Get a boolean value from the git config</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>
	/// true if any value or defaultValue is true, false for missing or
	///         explicit false
	/// </returns>
	public virtual bool GetBoolean(string section, string name, bool defaultValue) {
		bool? v = typedGetter.GetBoolean(this, section, null, name, Boolean.ValueOf(defaultValue));
		return v == null ? defaultValue : v.BooleanValue();
	}

	/// <summary>Get a boolean value from the git config</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>configured boolean value, or <c>null</c> if not set.</returns>
	public virtual bool? GetBoolean(string section, string name) {
		return GetBoolean(section, null, name);
	}

	/// <summary>Get a boolean value from the git config</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>
	/// true if any value or defaultValue is true, false for missing or
	///         explicit false
	/// </returns>
	public virtual bool GetBoolean(string section, string subsection, string name, bool defaultValue) {
		bool? v = typedGetter.GetBoolean(this, section, subsection, name, Boolean.ValueOf(defaultValue));
		return v == null ? defaultValue : v.BooleanValue();
	}

	/// <summary>Get a boolean value from the git config</summary>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>configured boolean value, or <c>null</c> if not set.</returns>
	public virtual bool? GetBoolean(string section, string subsection, string name) {
		return typedGetter.GetBoolean(this, section, subsection, name, null);
	}

	/// <summary>Parse an enumeration from the configuration.</summary>
	/// <typeparam name="T">type of the returned enum</typeparam>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>the selected enumeration value, or <c>defaultValue</c>.</returns>
	public virtual T GetEnum<T>(string section, string subsection, string name, T defaultValue) where T : Sharpen.Enum {
		T[] all = AllValuesOf<T>(defaultValue);
		return typedGetter.GetEnum<T>(this, all, section, subsection, name, defaultValue);
	}

	private static T[] AllValuesOf<T>(T value) {
		try {
			return (T[])Classes.GetMethod(value.GetType(), "values").Invoke(null);
			//$NON-NLS-1$
		}
		catch (System.Exception err) when (!Sharpen.Throwables.IsError(err)) {
			string typeName = value.GetType().GetName();
			string msg = MessageFormat.Format(JGitText.Get().enumValuesNotAvailable, typeName);
			throw new System.ArgumentException(msg, err);
		}
	}

	/// <summary>Parse an enumeration from the configuration.</summary>
	/// <typeparam name="T">type of the returned enum</typeparam>
	/// <param name="all">
	/// all possible values in the enumeration which should be
	///            recognized. Typically <c>EnumType.values()</c>.
	/// </param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>the selected enumeration value, or <c>defaultValue</c>.</returns>
	/// <remarks>
	/// Deprecated. use <see cref="Config.GetEnum"/> or
	///             {<see cref="Config.GetEnum"/>} instead.
	/// </remarks>
	public virtual T GetEnum<T>(T[] all, string section, string subsection, string name, T defaultValue) where T : Sharpen.Enum {
		return typedGetter.GetEnum<T>(this, all, section, subsection, name, defaultValue);
	}

	/// <summary>Parse an enumeration from the configuration.</summary>
	/// <typeparam name="T">type of the returned enum</typeparam>
	/// <param name="all">
	/// all possible values in the enumeration which should be
	///            recognized. Typically <c>EnumType.values()</c>.
	/// </param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <returns>the selected enumeration value, or <c>null</c> if not set.</returns>
	public virtual T GetEnum<T>(T[] all, string section, string subsection, string name) where T : Sharpen.Enum {
		return typedGetter.GetEnum<T>(this, all, section, subsection, name, default);
	}

	/// <summary>Get string value or null if not found.</summary>
	/// <param name="section">the section</param>
	/// <param name="subsection">the subsection for the value</param>
	/// <param name="name">the key name</param>
	/// <returns>a String value from the config, <c>null</c> if not found</returns>
	public virtual string GetString(string section, string subsection, string name) {
		return GetRawString(section, subsection, name);
	}

	/// <summary>Get a list of string values</summary>
	/// <param name="section">the section</param>
	/// <param name="subsection">the subsection for the value</param>
	/// <param name="name">the key name</param>
	/// <returns>array of zero or more values from the configuration.</returns>
	/// <remarks>
	/// If this instance was created with a base, the base's values are returned
	/// first (if any).
	/// </remarks>
	public virtual string[] GetStringList(string section, string subsection, string name) {
		string[] @base;
		if (baseConfig != null) {
			@base = baseConfig.GetStringList(section, subsection, name);
		}
		else {
			@base = EmptyStringArray;
		}
		string[] self = GetRawStringList(section, subsection, name);
		if (self == null) {
			return @base;
		}
		if (@base.Length == 0) {
			return self;
		}
		string[] res = new string[@base.Length + self.Length];
		int n = @base.Length;
		JavaSystem.Arraycopy(@base, 0, res, 0, n);
		JavaSystem.Arraycopy(self, 0, res, n, self.Length);
		return res;
	}

	/// <summary>Parse a numerical time unit, such as "1 minute", from the configuration.</summary>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <param name="wantUnit">
	/// the units of <c>defaultValue</c> and the return value, as
	///            well as the units to assume if the value does not contain an
	///            indication of the units.
	/// </param>
	/// <returns>
	/// the value, or <c>defaultValue</c> if not set, expressed in
	///         <c>units</c>.
	/// </returns>
	public virtual long GetTimeUnit(string section, string subsection, string name, long defaultValue, TimeUnit wantUnit) {
		long? v = typedGetter.GetTimeUnit(this, section, subsection, name, Long.ValueOf(defaultValue), wantUnit);
		return v == null ? defaultValue : v.LongValue();
	}

	/// <summary>Parse a numerical time unit, such as "1 minute", from the configuration.</summary>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <param name="wantUnit">
	/// the units of <c>defaultValue</c> and the return value, as
	///            well as the units to assume if the value does not contain an
	///            indication of the units.
	/// </param>
	/// <returns>
	/// the value, or <c>null</c> if not set, expressed in
	///         <c>units</c>.
	/// </returns>
	public virtual long? GetTimeUnit(string section, string subsection, string name, TimeUnit wantUnit) {
		return typedGetter.GetTimeUnit(this, section, subsection, name, null, wantUnit);
	}

	/// <summary>
	/// Parse a string value and treat it as a file path, replacing a ~/ prefix
	/// by the user's home directory.
	/// </summary>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <param name="fs">to use to convert the string into a path.</param>
	/// <param name="resolveAgainst">
	/// directory to resolve the path against if it is a relative
	///            path; <c>null</c> to use the Java process's current
	///            directory.
	/// </param>
	/// <param name="defaultValue">to return if no value was present</param>
	/// <returns>the <c>Path</c>, or <c>defaultValue</c> if not set</returns>
	/// <remarks>
	/// Note: this may throw <c>InvalidPathException</c> if the string is
	/// not a valid path.
	/// </remarks>
	public virtual Path GetPath(string section, string subsection, string name, FS fs, File resolveAgainst, Path defaultValue) {
		return typedGetter.GetPath(this, section, subsection, name, fs, resolveAgainst, defaultValue);
	}

	/// <summary>
	/// Parse a list of <see cref="RefSpec"/>s from the
	/// configuration.
	/// </summary>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <returns>
	/// a possibly empty list of
	///         <see cref="RefSpec"/>s
	/// </returns>
	public virtual List<RefSpec> GetRefSpecs(string section, string subsection, string name) {
		return typedGetter.GetRefSpecs(this, section, subsection, name);
	}

	/// <summary>
	/// Get set of all subsections of specified section within this configuration
	/// and its base configuration
	/// </summary>
	/// <param name="section">section to search for.</param>
	/// <returns>
	/// set of all subsections of specified section within this
	///         configuration and its base configuration; may be empty if no
	///         subsection exists. The set's iterator returns sections in the
	///         order they are declared by the configuration starting from this
	///         instance and progressing through the base.
	/// </returns>
	public virtual Set<string> GetSubsections(string section) {
		return State.GetSubsections(section);
	}

	/// <summary>Get the sections defined in this <see cref="Config"/>.</summary>
	/// <value>
	/// the sections defined in this <see cref="Config"/>.
	///         The set's iterator returns sections in the order they are
	///         declared by the configuration starting from this instance and
	///         progressing through the base.
	/// </value>
	public virtual Set<string> Sections => State.Sections;

	/// <summary>Get the list of names defined for this section</summary>
	/// <param name="section">the section</param>
	/// <returns>the list of names defined for this section</returns>
	public virtual Set<string> GetNames(string section) {
		return GetNames(section, null);
	}

	/// <summary>Get the list of names defined for this subsection</summary>
	/// <param name="section">the section</param>
	/// <param name="subsection">the subsection</param>
	/// <returns>the list of names defined for this subsection</returns>
	public virtual Set<string> GetNames(string section, string subsection) {
		return State.GetNames(section, subsection);
	}

	/// <summary>Get the list of names defined for this section</summary>
	/// <param name="section">the section</param>
	/// <param name="recursive">
	/// if <c>true</c> recursively adds the names defined in all base
	///            configurations
	/// </param>
	/// <returns>the list of names defined for this section</returns>
	public virtual Set<string> GetNames(string section, bool recursive) {
		return State.GetNames(section, null, recursive);
	}

	/// <summary>Get the list of names defined for this section</summary>
	/// <param name="section">the section</param>
	/// <param name="subsection">the subsection</param>
	/// <param name="recursive">
	/// if <c>true</c> recursively adds the names defined in all base
	///            configurations
	/// </param>
	/// <returns>the list of names defined for this subsection</returns>
	public virtual Set<string> GetNames(string section, string subsection, bool recursive) {
		return State.GetNames(section, subsection, recursive);
	}

	/// <summary>Obtain a handle to a parsed set of configuration values.</summary>
	/// <typeparam name="T">type of configuration model to return.</typeparam>
	/// <param name="parser">
	/// parser which can create the model if it is not already
	///            available in this configuration file. The parser is also used
	///            as the key into a cache and must obey the hashCode and equals
	///            contract in order to reuse a parsed model.
	/// </param>
	/// <returns>the parsed object instance, which is cached inside this config.</returns>
	public virtual T Get<T>(Config.ISectionParser<T> parser) {
		ConfigSnapshot myState = State;
		T obj = (T)(object)myState.cache.Get(parser);
		if (obj == null) {
			obj = parser.Parse(this);
			myState.cache.Put(parser, obj);
		}
		return obj;
	}

	/// <summary>Remove a cached configuration object.</summary>
	/// <param name="parser">parser used to obtain the configuration object.</param>
	/// <seealso cref="Config.Get"/>
	/// <remarks>
	/// If the associated configuration object has not yet been cached, this
	/// method has no effect.
	/// </remarks>
	public virtual void Uncache<T>(Config.ISectionParser<T> parser) {
		state.Get().cache.Remove(parser);
	}

	/// <summary>Adds a listener to be notified about changes.</summary>
	/// <param name="listener">the listener</param>
	/// <returns>the handle to the registered listener</returns>
	/// <remarks>
	/// Clients are supposed to remove the listeners after they are done with
	/// them using the <see cref="ListenerHandle.Remove"/>
	/// method
	/// </remarks>
	public virtual ListenerHandle AddChangeListener(IConfigChangedListener listener) {
		return listeners.AddConfigChangedListener(listener);
	}

	/// <summary>Determine whether to issue change events for transient changes.</summary>
	/// <returns>whether to issue change events for transient changes</returns>
	/// <remarks>
	/// <para>
	/// If <c>true</c> is returned (which is the default behavior),
	/// <see cref="Config.FireConfigChangedEvent"/> will be called upon each change.
	/// </para><para>
	/// Subclasses that override this to return <c>false</c> are
	/// responsible for issuing <see cref="Config.FireConfigChangedEvent"/> calls
	/// themselves.</para>
	/// </remarks>
	protected internal virtual bool NotifyUponTransientChanges() {
		return true;
	}

	/// <summary>Notifies the listeners</summary>
	protected internal virtual void FireConfigChangedEvent() {
		listeners.Dispatch<IConfigChangedListener>(new ConfigChangedEvent());
	}

	private string GetRawString(string section, string subsection, string name) {
		string[] lst = GetRawStringList(section, subsection, name);
		if (lst != null) {
			return lst[lst.Length - 1];
		}
		else if (baseConfig != null) {
			return baseConfig.GetRawString(section, subsection, name);
		}
		else {
			return null;
		}
	}

	private string[] GetRawStringList(string section, string subsection, string name) {
		return state.Get().Get(section, subsection, name);
	}

	private ConfigSnapshot State {
		get {
			ConfigSnapshot cur;
			ConfigSnapshot upd;
			do {
				cur = state.Get();
				ConfigSnapshot @base = BaseState;
				if (cur.baseState == @base) {
					return cur;
				}
				upd = new ConfigSnapshot(cur.entryList, @base);
			} while (!state.CompareAndSet(cur, upd));
			return upd;
		}
	}

	private ConfigSnapshot BaseState => baseConfig != null ? baseConfig.State : null;

	/// <summary>
	/// Add or modify a configuration value. The parameters will result in a
	/// configuration entry like this.
	/// </summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="value">parameter value</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value
	/// </code>
	/// </remarks>
	public virtual void SetInt(string section, string subsection, string name, int value) {
		SetLong(section, subsection, name, value);
	}

	/// <summary>
	/// Add or modify a configuration value. The parameters will result in a
	/// configuration entry like this.
	/// </summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="value">parameter value</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value
	/// </code>
	/// </remarks>
	public virtual void SetLong(string section, string subsection, string name, long value) {
		SetString(section, subsection, name, StringUtils.FormatWithSuffix(value));
	}

	/// <summary>
	/// Add or modify a configuration value. The parameters will result in a
	/// configuration entry like this.
	/// </summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="value">parameter value</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value
	/// </code>
	/// </remarks>
	public virtual void SetBoolean(string section, string subsection, string name, bool value) {
		SetString(section, subsection, name, value ? "true" : "false");
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/// <summary>
	/// Add or modify a configuration value. The parameters will result in a
	/// configuration entry like this.
	/// </summary>
	/// <typeparam name="T">type of the enum to set</typeparam>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="value">parameter value</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value
	/// </code>
	/// </remarks>
	public virtual void SetEnum<T>(string section, string subsection, string name, T value) where T : Sharpen.Enum {
		string n;
		if (value is Config.IConfigEnum) {
			n = ((Config.IConfigEnum)(object)value).ToConfigValue();
		}
		else {
			n = value.Name().ToLowerCase(Locale.ROOT).Replace('_', ' ');
		}
		SetString(section, subsection, name, n);
	}

	/// <summary>
	/// Add or modify a configuration value. The parameters will result in a
	/// configuration entry like this.
	/// </summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="value">parameter value, e.g. "true"</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value
	/// </code>
	/// </remarks>
	public virtual void SetString(string section, string subsection, string name, string value) {
		SetStringList(section, subsection, name, Collections.SingletonList<string>(value));
	}

	/// <summary>Remove a configuration value.</summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	public virtual void Unset(string section, string subsection, string name) {
		SetStringList(section, subsection, name, Collections.EmptyList<string>());
	}

	/// <summary>Remove all configuration values under a single section.</summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	public virtual void UnsetSection(string section, string subsection) {
		RemoveSection(section, subsection);
	}

	/// <summary>Removes all configuration values under a single section.</summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <returns>
	/// <c>true</c> if a section was present and was removed;
	///         <c>false</c> if the config was not changed (i.e., no such
	///         section was present)
	/// </returns>
	public virtual bool RemoveSection(string section, string subsection) {
		ConfigSnapshot src;
		ConfigSnapshot res;
		AtomicBoolean changed = new AtomicBoolean();
		do {
			src = state.Get();
			changed.Set(false);
			res = UnsetSection(src, section, subsection, changed);
		} while (!state.CompareAndSet(src, res));
		return changed.Get();
	}

	private ConfigSnapshot UnsetSection(ConfigSnapshot srcState, string section, string subsection, AtomicBoolean changed) {
		int max = srcState.entryList.Size();
		ArrayList<ConfigLine> r = new ArrayList<ConfigLine>(max);
		bool lastWasMatch = false;
		foreach (ConfigLine e in srcState.entryList) {
			if (e.includedFrom != null) {
				r.Add(e);
				continue;
			}
			if (lastWasMatch && e.section == null && e.subsection == null) {
				continue;
				// skip this padding line in the section.
			}
			lastWasMatch = e.Match(section, subsection);
			if (lastWasMatch) {
				// Skip this record, it's for the section we are removing.
				changed.Set(true);
				continue;
			}
			r.Add(e);
		}
		return NewState(r);
	}

	/// <summary>Set a configuration value.</summary>
	/// <param name="section">section name, e.g "branch"</param>
	/// <param name="subsection">optional subsection value, e.g. a branch name</param>
	/// <param name="name">parameter name, e.g. "filemode"</param>
	/// <param name="values">list of zero or more values for this key.</param>
	/// <remarks>
	/// <code>
	/// [section &quot;subsection&quot;]
	///         name = value1
	///         name = value2
	/// </code>
	/// </remarks>
	public virtual void SetStringList(string section, string subsection, string name, List<string> values) {
		ConfigSnapshot src;
		ConfigSnapshot res;
		do {
			src = state.Get();
			res = ReplaceStringList(src, section, subsection, name, values);
		} while (!state.CompareAndSet(src, res));
		if (NotifyUponTransientChanges()) {
			FireConfigChangedEvent();
		}
	}

	private ConfigSnapshot ReplaceStringList(ConfigSnapshot srcState, string section, string subsection, string name, List<string> values) {
		List<ConfigLine> entries = Copy(srcState, values);
		int entryIndex = 0;
		int valueIndex = 0;
		int insertPosition = -1;
		// Reset the first n Entry objects that match this input name.
		//
		while (entryIndex < entries.Size() && valueIndex < values.Size()) {
			ConfigLine e = entries.Get(entryIndex);
			if (e.includedFrom == null && e.Match(section, subsection, name)) {
				entries.Set(entryIndex, e.ForValue(values.Get(valueIndex++)));
				insertPosition = entryIndex + 1;
			}
			entryIndex++;
		}
		// Remove any extra Entry objects that we no longer need.
		//
		if (valueIndex == values.Size() && entryIndex < entries.Size()) {
			while (entryIndex < entries.Size()) {
				ConfigLine e = entries.Get(entryIndex++);
				if (e.includedFrom == null && e.Match(section, subsection, name)) {
					entries.Remove(--entryIndex);
				}
			}
		}
		// Insert new Entry objects for additional/new values.
		//
		if (valueIndex < values.Size() && entryIndex == entries.Size()) {
			if (insertPosition < 0) {
				// We didn't find a matching key above, but maybe there
				// is already a section available that matches. Insert
				// after the last key of that section.
				//
				insertPosition = FindSectionEnd(entries, section, subsection, true);
			}
			if (insertPosition < 0) {
				// We didn't find any matching section header for this key,
				// so we must create a new section header at the end.
				//
				ConfigLine e = new ConfigLine();
				e.section = section;
				e.subsection = subsection;
				entries.Add(e);
				insertPosition = entries.Size();
			}
			while (valueIndex < values.Size()) {
				ConfigLine e = new ConfigLine();
				e.section = section;
				e.subsection = subsection;
				e.name = name;
				e.value = values.Get(valueIndex++);
				entries.Add(insertPosition++, e);
			}
		}
		return NewState(entries);
	}

	private static List<ConfigLine> Copy(ConfigSnapshot src, List<string> values) {
		// At worst we need to insert 1 line for each value, plus 1 line
		// for a new section header. Assume that and allocate the space.
		//
		int max = src.entryList.Size() + values.Size() + 1;
		ArrayList<ConfigLine> r = new ArrayList<ConfigLine>(max);
		r.AddAll(src.entryList);
		return r;
	}

	private static int FindSectionEnd(List<ConfigLine> entries, string section, string subsection, bool skipIncludedLines) {
		for (int i = 0; i < entries.Size(); i++) {
			ConfigLine e = entries.Get(i);
			if (e.includedFrom != null && skipIncludedLines) {
				continue;
			}
			if (e.Match(section, subsection, null)) {
				i++;
				while (i < entries.Size()) {
					e = entries.Get(i);
					if (e.Match(section, subsection, e.name)) {
						i++;
					}
					else {
						break;
					}
				}
				return i;
			}
		}
		return -1;
	}

	/// <summary>Get this configuration, formatted as a Git style text file.</summary>
	/// <returns>this configuration, formatted as a Git style text file.</returns>
	public virtual string ToText() {
		StringBuilder @out = new StringBuilder();
		foreach (ConfigLine e in state.Get().entryList) {
			if (e.includedFrom != null) {
				continue;
			}
			if (e.prefix != null) {
				@out.Append(e.prefix);
			}
			if (e.section != null && e.name == null) {
				@out.Append('[');
				@out.Append(e.section);
				if (e.subsection != null) {
					@out.Append(' ');
					string escaped = EscapeValue(e.subsection);
					// make sure to avoid double quotes here
					bool quoted = escaped.StartsWithOrdinal("\"") && escaped.EndsWithOrdinal("\"");
					//$NON-NLS-1$
					if (!quoted) {
						@out.Append('"');
					}
					@out.Append(escaped);
					if (!quoted) {
						@out.Append('"');
					}
				}
				@out.Append(']');
			}
			else if (e.section != null && e.name != null) {
				if (e.prefix == null || "".Equals(e.prefix)) {
					@out.Append('\t');
				}
				@out.Append(e.name);
				if (!IsMissing(e.value)) {
					@out.Append(" =");
					//$NON-NLS-1$
					if (e.value != null) {
						@out.Append(' ');
						@out.Append(EscapeValue(e.value));
					}
				}
				if (e.suffix != null) {
					@out.Append(' ');
				}
			}
			if (e.suffix != null) {
				@out.Append(e.suffix);
			}
			@out.Append('\n');
		}
		return @out.ToString();
	}

	/// <summary>Clear this configuration and reset to the contents of the parsed string.</summary>
	/// <param name="text">Git style text file listing configuration properties.</param>
	/// <exception cref="ConfigInvalidException">
	/// the text supplied is not formatted correctly. No changes were
	///             made to <c>this</c>.
	/// </exception>
	public virtual void FromText(string text) {
		state.Set(NewState(FromTextRecurse(text, 1, null)));
	}

	private List<ConfigLine> FromTextRecurse(string text, int depth, string includedFrom) {
		if (depth > MaxDepth) {
			throw new ConfigInvalidException(JGitText.Get().tooManyIncludeRecursions);
		}
		List<ConfigLine> newEntries = new ArrayList<ConfigLine>();
		Config.StringReader @in = new Config.StringReader(text);
		ConfigLine last = null;
		ConfigLine e = new ConfigLine();
		e.includedFrom = includedFrom;
		for (; ; ) {
			int input = @in.Read();
			if (-1 == input) {
				if (e.section != null) {
					newEntries.Add(e);
				}
				break;
			}
			char c = (char)input;
			if ('\n' == c) {
				// End of this entry.
				newEntries.Add(e);
				if (e.section != null) {
					last = e;
				}
				e = new ConfigLine();
				e.includedFrom = includedFrom;
			}
			else if (';' == c || '#' == c) {
				// The rest of this line is a comment; put into suffix.
				@in.Reset();
				e.suffix = ReadRestOfLine(@in);
			}
			else if (e.section == null && Character.IsWhitespace(c)) {
				// Save the leading whitespace (if any).
				@in.Reset();
				e.prefix = ReadLeadingWhitespace(@in);
			}
			else if ('[' == c) {
				// This is a section header.
				e.section = ReadSectionName(@in);
				input = @in.Read();
				if ('"' == input) {
					e.subsection = ReadSubsectionName(@in);
					input = @in.Read();
				}
				if (']' != input) {
					throw new ConfigInvalidException(JGitText.Get().badGroupHeader);
				}
				e.suffix = ReadRestOfLine(@in);
			}
			else if (last != null) {
				// Read a value.
				e.section = last.section;
				e.subsection = last.subsection;
				@in.Reset();
				e.name = ReadKeyName(@in);
				if (e.name.EndsWithOrdinal("\n")) {
					//$NON-NLS-1$
					e.name = e.name.SubstringTo(0, e.name.Length - 1);
					e.value = MissingEntry;
				}
				else {
					e.value = ReadValue(@in);
				}
				if (e.section.EqualsIgnoreCase("include")) {
					//$NON-NLS-1$
					AddIncludedConfig(newEntries, e, depth);
				}
			}
			else {
				throw new ConfigInvalidException(JGitText.Get().invalidLineInConfigFile);
			}
		}
		return newEntries;
	}

	/// <summary>Read the included config from the specified (possibly) relative path</summary>
	/// <param name="relPath">
	/// possibly relative path to the included config, as specified in
	///            this config
	/// </param>
	/// <returns>the read bytes, or null if the included config should be ignored</returns>
	/// <exception cref="ConfigInvalidException">if something went wrong while reading the config</exception>
	protected internal virtual byte[] ReadIncludedConfig(string relPath) {
		return null;
	}

	private void AddIncludedConfig(List<ConfigLine> newEntries, ConfigLine line, int depth) {
		if (!line.name.EqualsIgnoreCase("path") || line.value == null || line.value.Equals(MissingEntry)) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().invalidLineInConfigFileWithParam, line));
		}
		byte[] bytes = ReadIncludedConfig(line.value);
		if (bytes == null) {
			return;
		}
		string decoded;
		if (IsUtf8(bytes)) {
			decoded = RawParseUtils.Decode(StandardCharsets.UTF_8, bytes, 3, bytes.Length);
		}
		else {
			decoded = RawParseUtils.Decode(bytes);
		}
		try {
			newEntries.AddAll(FromTextRecurse(decoded, depth + 1, line.value));
		}
		catch (ConfigInvalidException e) {
			throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().cannotReadFile, line.value), e);
		}
	}

	private ConfigSnapshot NewState() {
		return new ConfigSnapshot(Collections.EmptyList<ConfigLine>(), BaseState);
	}

	private ConfigSnapshot NewState(List<ConfigLine> entries) {
		return new ConfigSnapshot(Collections.UnmodifiableList<ConfigLine>(entries), BaseState);
	}

	/// <summary>Clear the configuration file</summary>
	public virtual void Clear() {
		state.Set(NewState());
	}

	/// <summary>Check if bytes should be treated as UTF-8 or not.</summary>
	/// <param name="bytes">the bytes to check encoding for.</param>
	/// <returns>true if bytes should be treated as UTF-8, false otherwise.</returns>
	protected internal virtual bool IsUtf8(byte[] bytes) {
		return bytes.Length >= 3 && bytes[0] == unchecked((byte)(0xEF)) && bytes[1] == unchecked((byte)(0xBB)) && bytes[2] == unchecked((byte)(0xBF));
	}

	private static string ReadSectionName(Config.StringReader @in) {
		StringBuilder name = new StringBuilder();
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				throw new ConfigInvalidException(JGitText.Get().unexpectedEndOfConfigFile);
			}
			if (']' == c) {
				@in.Reset();
				break;
			}
			if (' ' == c || '\t' == c) {
				for (; ; ) {
					c = @in.Read();
					if (c < 0) {
						throw new ConfigInvalidException(JGitText.Get().unexpectedEndOfConfigFile);
					}
					if ('"' == c) {
						@in.Reset();
						break;
					}
					if (' ' == c || '\t' == c) {
						continue;
					}
					// Skipped...
					throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().badSectionEntry, name));
				}
				break;
			}
			if (Character.IsLetterOrDigit((char)c) || '.' == c || '-' == c) {
				name.Append((char)c);
			}
			else {
				throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().badSectionEntry, name));
			}
		}
		return name.ToString();
	}

	private static string ReadKeyName(Config.StringReader @in) {
		StringBuilder name = new StringBuilder();
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				throw new ConfigInvalidException(JGitText.Get().unexpectedEndOfConfigFile);
			}
			if ('=' == c) {
				break;
			}
			if (' ' == c || '\t' == c) {
				for (; ; ) {
					c = @in.Read();
					if (c < 0) {
						throw new ConfigInvalidException(JGitText.Get().unexpectedEndOfConfigFile);
					}
					if ('=' == c) {
						break;
					}
					if (';' == c || '#' == c || '\n' == c) {
						@in.Reset();
						break;
					}
					if (' ' == c || '\t' == c) {
						continue;
					}
					// Skipped...
					throw new ConfigInvalidException(JGitText.Get().badEntryDelimiter);
				}
				break;
			}
			if (Character.IsLetterOrDigit((char)c) || c == '-') {
				// From the git-config man page:
				// The variable names are case-insensitive and only
				// alphanumeric characters and - are allowed.
				name.Append((char)c);
			}
			else if ('\n' == c) {
				@in.Reset();
				name.Append((char)c);
				break;
			}
			else {
				throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().badEntryName, name));
			}
		}
		return name.ToString();
	}

	private static string ReadSubsectionName(Config.StringReader @in) {
		StringBuilder r = new StringBuilder();
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				break;
			}
			if (c == 0) {
				throw new ConfigInvalidException(JGitText.Get().configSubsectionContainsNullByte);
			}
			if ('\n' == c) {
				throw new ConfigInvalidException(JGitText.Get().newlineInQuotesNotAllowed);
			}
			if ('\\' == c) {
				c = @in.Read();
				switch (c) {
				case -1:
					throw new ConfigInvalidException(JGitText.Get().endOfFileInEscape);
				case 0:
					throw new ConfigInvalidException(JGitText.Get().configSubsectionContainsNullByte);
				case '\\':
				case '"':
					r.Append((char)c);
					continue;
				default:
					// C git simply drops backslashes if the escape sequence is not
					// recognized.
					r.Append((char)c);
					continue;
				}
			}
			if ('"' == c) {
				break;
			}
			r.Append((char)c);
		}
		return r.ToString();
	}

	private static string ReadValue(Config.StringReader @in) {
		StringBuilder value = new StringBuilder();
		StringBuilder trailingSpaces = null;
		bool quote = false;
		bool inLeadingSpace = true;
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				break;
			}
			if (c == 0) {
				throw new ConfigInvalidException(JGitText.Get().configValueContainsNullByte);
			}
			if ('\n' == c) {
				if (quote) {
					throw new ConfigInvalidException(JGitText.Get().newlineInQuotesNotAllowed);
				}
				@in.Reset();
				break;
			}
			if (!quote && (';' == c || '#' == c)) {
				if (trailingSpaces != null) {
					trailingSpaces.SetLength(0);
				}
				@in.Reset();
				break;
			}
			char cc = (char)c;
			if (Character.IsWhitespace(cc)) {
				if (inLeadingSpace) {
					continue;
				}
				if (trailingSpaces == null) {
					trailingSpaces = new StringBuilder();
				}
				trailingSpaces.Append(cc);
				continue;
			}
			inLeadingSpace = false;
			if (trailingSpaces != null) {
				value.Append(trailingSpaces);
				trailingSpaces.SetLength(0);
			}
			if ('\\' == c) {
				c = @in.Read();
				switch (c) {
				case -1:
					throw new ConfigInvalidException(JGitText.Get().endOfFileInEscape);
				case '\n':
					continue;
				case 't':
					value.Append('\t');
					continue;
				case 'b':
					value.Append('\u0008');
					continue;
				case 'n':
					value.Append('\n');
					continue;
				case '\\':
					value.Append('\\');
					continue;
				case '"':
					value.Append('"');
					continue;
				case '\r':
					{
						int next = @in.Read();
						if (next == '\n') {
							continue;
							// CR-LF
						}
						else if (next >= 0) {
							@in.Reset();
						}
						break;
					}
				case 0:
					throw new ConfigInvalidException(JGitText.Get().configValueContainsNullByte);
				default:
					break;
				}
				throw new ConfigInvalidException(MessageFormat.Format(JGitText.Get().badEscape, Character.IsAlphabetic(c) ? Character.ValueOf(((char)c)) : ToUnicodeLiteral(c)));
			}
			if ('"' == c) {
				quote = !quote;
				continue;
			}
			value.Append(cc);
		}
		return value.Length() > 0 ? value.ToString() : null;
	}

	private static string ReadRestOfLine(Config.StringReader @in) {
		StringBuilder r = new StringBuilder();
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				break;
			}
			if ('\n' == c) {
				@in.Reset();
				break;
			}
			r.Append((char)c);
		}
		return r.ToString();
	}

	private static string ReadLeadingWhitespace(Config.StringReader @in) {
		StringBuilder r = new StringBuilder();
		for (; ; ) {
			int c = @in.Read();
			if (c < 0) {
				break;
			}
			if ('\n' == c || !Character.IsWhitespace((char)c)) {
				@in.Reset();
				break;
			}
			r.Append((char)c);
		}
		return r.ToString();
	}

	private static string ToUnicodeLiteral(int c) {
		return Strings.Format("\\u%04x", Integer.ValueOf(c));
	}

	/// <summary>Parses a section of the configuration into an application model object.</summary>
	/// <typeparam name="T">type of the application model created by the parser.</typeparam>
	/// <remarks>
	/// <para>
	/// Instances must implement hashCode and equals such that model objects can
	/// be cached by using the <c>SectionParser</c> as a key of a HashMap.
	/// </para><para>
	/// As the <c>SectionParser</c> itself is used as the key of the internal
	/// HashMap applications should be careful to ensure the SectionParser key
	/// does not retain unnecessary application state which may cause memory to
	/// be held longer than expected.</para>
	/// </remarks>
	[Sharpen.JavaName("SectionParser")]
	public interface ISectionParser<out T> {
		/// <summary>Create a model object from a configuration.</summary>
		/// <param name="cfg">the configuration to read values from.</param>
		/// <returns>the application model instance.</returns>
		T Parse(Config cfg);
	}

	public sealed class SectionParserLambda<T>(System.Func<Config, T> body) : ISectionParser<T> {
		public T Parse(Config a0) {
			return body(a0);
		}
	}

	internal class StringReader {
		internal readonly char[] buf;

		internal int pos;

		internal StringReader(string @in) {
			buf = @in.ToCharArray();
		}

		internal virtual int Read() {
			if (pos >= buf.Length) {
				return -1;
			}
			return buf[pos++];
		}

		internal virtual void Reset() {
			pos--;
		}
	}

	/// <summary>
	/// Converts enumeration values into configuration options and vice-versa,
	/// allowing to match a config option with an enum value.
	/// </summary>
	[Sharpen.JavaName("ConfigEnum")]
	public interface IConfigEnum {
		/// <summary>Converts enumeration value into a string to be save in config.</summary>
		/// <returns>the enum value as config string</returns>
		string ToConfigValue();

		/// <summary>Checks if the given string matches with enum value.</summary>
		/// <param name="in">the string to match</param>
		/// <returns>true if the given string matches enum value, false otherwise</returns>
		bool MatchConfigValue(string @in);
	}

	/// <summary>Raised where <see cref="AddChangeListener"/> would tell a listener.</summary>
	public event System.Action<ConfigChangedEvent> ConfigChanged {
		add => Sharpen.Events.Add(this, "ConfigChanged", value, () => {
			var listener = new IConfigChangedListener.Handlers { WhenConfigChanged = value };
			return AddChangeListener(listener).Remove;
		});
		remove => Sharpen.Events.Remove(this, "ConfigChanged", value);
	}
}
