/*
 * Copyright (C) 2017, 2020 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using FS = NGit.Util.FS;
using RefSpec = NGit.Transport.RefSpec;

/// <summary>
/// Something that knows how to convert plain strings from a git <see cref="Config"/>
/// to typed values.
/// </summary>
[Sharpen.JavaName("TypedConfigGetter")]
public interface ITypedConfigGetter {
	/// <summary>Use <c>Integer#MIN_VALUE</c> as unset int value</summary>
	[Sharpen.JavaName("UNSET_INT")] public const int UnsetInt = Integer.MIN_VALUE;

	/// <summary>Get a boolean value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>
	/// true if any value or defaultValue is true, false for missing or
	///         explicit false
	/// </returns>
	/// <remarks>
	/// Deprecated. use
	///             <see cref="ITypedConfigGetter.GetBoolean"/>
	///             instead
	/// </remarks>
	bool GetBoolean(Config config, string section, string subsection, string name, bool defaultValue);

	/// <summary>Get a boolean value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>
	/// true if any value or defaultValue is true, false for missing or
	///         explicit false
	/// </returns>
	bool? GetBoolean(Config config, string section, string subsection, string name, bool? defaultValue);

	/// <summary>Parse an enumeration from a git <see cref="Config"/>.</summary>
	/// <typeparam name="T">type of the enum</typeparam>
	/// <param name="config">to get the value from</param>
	/// <param name="all">
	/// all possible values in the enumeration which should be
	///            recognized. Typically <c>EnumType.values()</c>.
	/// </param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>the selected enumeration value, or <c>defaultValue</c>.</returns>
	T GetEnum<T>(Config config, T[] all, string section, string subsection, string name, T defaultValue) where T : Sharpen.Enum;

	/// <summary>Obtain an integer value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	/// <remarks>
	/// Deprecated. use <see cref="ITypedConfigGetter.GetInt"/>
	///             instead
	/// </remarks>
	int GetInt(Config config, string section, string subsection, string name, int defaultValue);

	/// <summary>Obtain an integer value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>an integer value from the configuration, or defaultValue.</returns>
	int? GetInt(Config config, string section, string subsection, string name, int? defaultValue);

	/// <summary>
	/// Obtain an integer value from a git <see cref="Config"/> which must be in given
	/// range.
	/// </summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimal value</param>
	/// <param name="maxValue">maximum value</param>
	/// <param name="defaultValue">
	/// default value to return if no value was present. Use
	///            <c>#UNSET_INT</c> to set the default to unset.
	/// </param>
	/// <returns>
	/// an integer value from the configuration, or defaultValue.
	///         <c>#UNSET_INT</c> if unset.
	/// </returns>
	/// <remarks>
	/// Deprecated. use
	///             <see cref="ITypedConfigGetter.GetIntInRange"/>
	///             instead
	/// </remarks>
	int GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int defaultValue);

	/// <summary>
	/// Obtain an integer value from a git <see cref="Config"/> which must be in given
	/// range.
	/// </summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="minValue">minimal value</param>
	/// <param name="maxValue">maximum value</param>
	/// <param name="defaultValue">
	/// default value to return if no value was present. Use
	///            <c>#UNSET_INT</c> to set the default to unset.
	/// </param>
	/// <returns>
	/// an integer value from the configuration, or defaultValue.
	///         <c>#UNSET_INT</c> if unset.
	/// </returns>
	int? GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int? defaultValue);

	/// <summary>Obtain a long value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>a long value from the configuration, or defaultValue.</returns>
	/// <remarks>
	/// Deprecated. use <see cref="ITypedConfigGetter.GetLong"/>
	///             instead
	/// </remarks>
	long GetLong(Config config, string section, string subsection, string name, long defaultValue);

	/// <summary>Obtain a long value from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the value from</param>
	/// <param name="section">section the key is grouped within.</param>
	/// <param name="subsection">subsection name, such a remote or branch name.</param>
	/// <param name="name">name of the key to get.</param>
	/// <param name="defaultValue">default value to return if no value was present.</param>
	/// <returns>a long value from the configuration, or defaultValue.</returns>
	long? GetLong(Config config, string section, string subsection, string name, long? defaultValue);

	/// <summary>
	/// Parse a numerical time unit, such as "1 minute", from a git
	/// <see cref="Config"/>.
	/// </summary>
	/// <param name="config">to get the value from</param>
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
	/// <exception cref="System.ArgumentException">if the value cannot be parsed.</exception>
	/// <remarks>
	/// Deprecated. use
	///             <see cref="ITypedConfigGetter.GetTimeUnit"/>
	///             instead
	/// </remarks>
	long GetTimeUnit(Config config, string section, string subsection, string name, long defaultValue, TimeUnit wantUnit);

	/// <summary>
	/// Parse a numerical time unit, such as "1 minute", from a git
	/// <see cref="Config"/>.
	/// </summary>
	/// <param name="config">to get the value from</param>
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
	/// <exception cref="System.ArgumentException">if the value cannot be parsed.</exception>
	long? GetTimeUnit(Config config, string section, string subsection, string name, long? defaultValue, TimeUnit wantUnit);

	/// <summary>
	/// Parse a string value from a git <see cref="Config"/> and treat it as a file
	/// path, replacing a ~/ prefix by the user's home directory.
	/// </summary>
	/// <param name="config">to get the path from.</param>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <param name="fs">to use to convert the string into a path.</param>
	/// <param name="resolveAgainst">
	/// directory to resolve the path against if it is a relative
	///            path.
	/// </param>
	/// <param name="defaultValue">to return if no value was present</param>
	/// <returns>the <c>Path</c>, or <c>defaultValue</c> if not set</returns>
	/// <remarks>
	/// Note: this may throw <c>InvalidPathException</c> if the string is
	/// not a valid path.
	/// </remarks>
	Path GetPath(Config config, string section, string subsection, string name, FS fs, File resolveAgainst, Path defaultValue) {
		string value = config.GetString(section, subsection, name);
		if (value == null) {
			return defaultValue;
		}
		File file;
		if (value.StartsWithOrdinal("~/")) {
			//$NON-NLS-1$
			file = fs.Resolve(fs.UserHome(), value.Substring(2));
		}
		else {
			file = fs.Resolve(resolveAgainst, value);
		}
		return file.ToPath();
	}

	/// <summary>Parse a list of <see cref="RefSpec"/>s from a git <see cref="Config"/>.</summary>
	/// <param name="config">to get the list from</param>
	/// <param name="section">section the key is in.</param>
	/// <param name="subsection">subsection the key is in, or null if not in a subsection.</param>
	/// <param name="name">the key name.</param>
	/// <returns>
	/// a possibly empty list of
	///         <see cref="RefSpec"/>s
	/// </returns>
	List<RefSpec> GetRefSpecs(Config config, string section, string subsection, string name);
}
