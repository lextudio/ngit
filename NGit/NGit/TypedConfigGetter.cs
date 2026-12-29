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

/*
 * Something that knows how to convert plain strings from a git {@link Config}
 * to typed values.
 *
 * @since 4.9
 */
public interface TypedConfigGetter {
	/*
	 * Use {@code Integer#MIN_VALUE} as unset int value
	 *
	 * @since 6.1
	 */
	public const int UNSET_INT = Integer.MIN_VALUE;

	/*
	 * Get a boolean value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return true if any value or defaultValue is true, false for missing or
	 *         explicit false
	 * @deprecated use
	 *             {@link #getBoolean(Config, String, String, String, Boolean)}
	 *             instead
	 */
	bool GetBoolean(Config config, string section, string subsection, string name, bool defaultValue);

	/*
	 * Get a boolean value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return true if any value or defaultValue is true, false for missing or
	 *         explicit false
	 * @since 7.2
	 */
	bool? GetBoolean(Config config, string section, string subsection, string name, bool? defaultValue);

	/*
	 * Parse an enumeration from a git {@link Config}.
	 *
	 * @param <T>
	 *            type of the enum
	 * @param config
	 *            to get the value from
	 * @param all
	 *            all possible values in the enumeration which should be
	 *            recognized. Typically {@code EnumType.values()}.
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return the selected enumeration value, or {@code defaultValue}.
	 */
	T GetEnum<T>(Config config, T[] all, string section, string subsection, string name, T defaultValue) where T : Sharpen.Enum;

	/*
	 * Obtain an integer value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return an integer value from the configuration, or defaultValue.
	 * @deprecated use {@link #getInt(Config, String, String, String, Integer)}
	 *             instead
	 */
	int GetInt(Config config, string section, string subsection, string name, int defaultValue);

	/*
	 * Obtain an integer value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return an integer value from the configuration, or defaultValue.
	 * @since 7.2
	 */
	int? GetInt(Config config, string section, string subsection, string name, int? defaultValue);

	/*
	 * Obtain an integer value from a git {@link Config} which must be in given
	 * range.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param minValue
	 *            minimal value
	 * @param maxValue
	 *            maximum value
	 * @param defaultValue
	 *            default value to return if no value was present. Use
	 *            {@code #UNSET_INT} to set the default to unset.
	 * @return an integer value from the configuration, or defaultValue.
	 *         {@code #UNSET_INT} if unset.
	 * @since 6.1
	 * @deprecated use
	 *             {@link #getIntInRange(Config, String, String, String, int, int, Integer)}
	 *             instead
	 */
	int GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int defaultValue);

	/*
	 * Obtain an integer value from a git {@link Config} which must be in given
	 * range.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param minValue
	 *            minimal value
	 * @param maxValue
	 *            maximum value
	 * @param defaultValue
	 *            default value to return if no value was present. Use
	 *            {@code #UNSET_INT} to set the default to unset.
	 * @return an integer value from the configuration, or defaultValue.
	 *         {@code #UNSET_INT} if unset.
	 * @since 7.2
	 */
	int? GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int? defaultValue);

	/*
	 * Obtain a long value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return a long value from the configuration, or defaultValue.
	 * @deprecated use {@link #getLong(Config, String, String, String, Long)}
	 *             instead
	 */
	long GetLong(Config config, string section, string subsection, string name, long defaultValue);

	/*
	 * Obtain a long value from a git {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is grouped within.
	 * @param subsection
	 *            subsection name, such a remote or branch name.
	 * @param name
	 *            name of the key to get.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @return a long value from the configuration, or defaultValue.
	 * @since 7.2
	 */
	long? GetLong(Config config, string section, string subsection, string name, long? defaultValue);

	/*
	 * Parse a numerical time unit, such as "1 minute", from a git
	 * {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is in.
	 * @param subsection
	 *            subsection the key is in, or null if not in a subsection.
	 * @param name
	 *            the key name.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @param wantUnit
	 *            the units of {@code defaultValue} and the return value, as
	 *            well as the units to assume if the value does not contain an
	 *            indication of the units.
	 * @return the value, or {@code defaultValue} if not set, expressed in
	 *         {@code units}.
	 * @throws IllegalArgumentException
	 *             if the value cannot be parsed.
	 * @deprecated use
	 *             {@link #getTimeUnit(Config, String, String, String, Long, TimeUnit)}
	 *             instead
	 */
	long GetTimeUnit(Config config, string section, string subsection, string name, long defaultValue, TimeUnit wantUnit);

	/*
	 * Parse a numerical time unit, such as "1 minute", from a git
	 * {@link Config}.
	 *
	 * @param config
	 *            to get the value from
	 * @param section
	 *            section the key is in.
	 * @param subsection
	 *            subsection the key is in, or null if not in a subsection.
	 * @param name
	 *            the key name.
	 * @param defaultValue
	 *            default value to return if no value was present.
	 * @param wantUnit
	 *            the units of {@code defaultValue} and the return value, as
	 *            well as the units to assume if the value does not contain an
	 *            indication of the units.
	 * @return the value, or {@code defaultValue} if not set, expressed in
	 *         {@code units}.
	 * @throws IllegalArgumentException
	 *             if the value cannot be parsed.
	 * @since 7.2
	 */
	long? GetTimeUnit(Config config, string section, string subsection, string name, long? defaultValue, TimeUnit wantUnit);

	/*
	 * Parse a string value from a git {@link Config} and treat it as a file
	 * path, replacing a ~/ prefix by the user's home directory.
	 * <p>
	 * <b>Note:</b> this may throw {@link InvalidPathException} if the string is
	 * not a valid path.
	 * </p>
	 *
	 * @param config
	 *            to get the path from.
	 * @param section
	 *            section the key is in.
	 * @param subsection
	 *            subsection the key is in, or null if not in a subsection.
	 * @param name
	 *            the key name.
	 * @param fs
	 *            to use to convert the string into a path.
	 * @param resolveAgainst
	 *            directory to resolve the path against if it is a relative
	 *            path.
	 * @param defaultValue
	 *            to return if no value was present
	 * @return the {@link Path}, or {@code defaultValue} if not set
	 * @since 5.10
	 */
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

	/*
	 * Parse a list of {@link RefSpec}s from a git {@link Config}.
	 *
	 * @param config
	 *            to get the list from
	 * @param section
	 *            section the key is in.
	 * @param subsection
	 *            subsection the key is in, or null if not in a subsection.
	 * @param name
	 *            the key name.
	 * @return a possibly empty list of
	 *         {@link org.eclipse.jgit.transport.RefSpec}s
	 */
	List<RefSpec> GetRefSpecs(Config config, string section, string subsection, string name);
}
