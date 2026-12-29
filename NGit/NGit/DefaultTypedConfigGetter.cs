/*
 * Copyright (C) 2017, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RefSpec = NGit.Transport.RefSpec;
using StringUtils = NGit.Util.StringUtils;

/*
 * An {@link org.eclipse.jgit.lib.TypedConfigGetter} that throws
 * {@link java.lang.IllegalArgumentException} on invalid values.
 *
 * @since 4.9
 */
public class DefaultTypedConfigGetter : TypedConfigGetter {
	public virtual bool GetBoolean(Config config, string section, string subsection, string name, bool defaultValue) {
		return NeverNull<bool?>(GetBoolean(config, section, subsection, name, Boolean.ValueOf(defaultValue))).Value;
	}

	public virtual bool? GetBoolean(Config config, string section, string subsection, string name, bool? defaultValue) {
		string n = config.GetString(section, subsection, name);
		if (n == null) {
			return defaultValue;
		}
		if (Config.IsMissing(n)) {
			return Boolean.TRUE;
		}
		try {
			return Boolean.ValueOf(StringUtils.ToBoolean(n));
		}
		catch (System.ArgumentException err) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidBooleanValue, section, name, n), err);
		}
	}

	public virtual T GetEnum<T>(Config config, T[] all, string section, string subsection, string name, T defaultValue) where T : Sharpen.Enum {
		string value = config.GetString(section, subsection, name);
		if (value == null) {
			return defaultValue;
		}
		if (all[0] is Config.ConfigEnum) {
			foreach (T t in all) {
				if (((Config.ConfigEnum)(object)t).MatchConfigValue(value)) {
					return t;
				}
			}
		}
		string n = value.Replace(' ', '_');
		// Because of c98abc9c0586c73ef7df4172644b7dd21c979e9d being used in
		// the real world before its breakage was fully understood, we must
		// also accept '-' as though it were ' '.
		n = n.Replace('-', '_');
		T trueState = default;
		T falseState = default;
		foreach (T e in all) {
			if (StringUtils.EqualsIgnoreCase(e.Name(), n)) {
				return e;
			}
			else if (StringUtils.EqualsIgnoreCase(e.Name(), "TRUE")) {
				//$NON-NLS-1$
				trueState = e;
			}
			else if (StringUtils.EqualsIgnoreCase(e.Name(), "FALSE")) {
				//$NON-NLS-1$
				falseState = e;
			}
		}
		// This is an odd little fallback. C Git sometimes allows boolean
		// values in a tri-state with other things. If we have both a true
		// and a false value in our enumeration, assume its one of those.
		//
		if (trueState != null && falseState != null) {
			try {
				return StringUtils.ToBoolean(n) ? trueState : falseState;
			}
			catch (System.ArgumentException err) {
				// Fall through and use our custom error below.
			}
		}
		if (subsection != null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported3, section, subsection, name, value));
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported2, section, name, value));
	}

	public virtual int GetInt(Config config, string section, string subsection, string name, int defaultValue) {
		return NeverNull<int?>(GetInt(config, section, subsection, name, Integer.ValueOf(defaultValue))).Value;
	}

	public virtual int? GetInt(Config config, string section, string subsection, string name, int? defaultValue) {
		long? longDefault = defaultValue != null ? Long.ValueOf(defaultValue.LongValue()) : null;
		long? val = config.GetLong(section, subsection, name);
		if (val == null) {
			val = longDefault;
		}
		if (val == null) {
			return null;
		}
		if (Integer.MIN_VALUE <= val.Value && val.Value <= Integer.MAX_VALUE) {
			return Integer.ValueOf(JavaMath.ToIntExact(val.Value));
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().integerValueOutOfRange, section, name));
	}

	public virtual int GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int defaultValue) {
		return NeverNull<int?>(GetIntInRange(config, section, subsection, name, minValue, maxValue, Integer.ValueOf(defaultValue))).Value;
	}

	public virtual int? GetIntInRange(Config config, string section, string subsection, string name, int minValue, int maxValue, int? defaultValue) {
		int? val = GetInt(config, section, subsection, name, defaultValue);
		if (val == null) {
			return null;
		}
		if ((val.Value >= minValue && val.Value <= maxValue) || val.Value == TypedConfigGetter.UNSET_INT) {
			return val;
		}
		if (subsection == null) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().integerValueNotInRange, section, name, val, minValue, maxValue));
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().integerValueNotInRangeSubSection, section, subsection, name, val, minValue, maxValue));
	}

	public virtual long GetLong(Config config, string section, string subsection, string name, long defaultValue) {
		return NeverNull<long?>(GetLong(config, section, subsection, name, Long.ValueOf(defaultValue))).Value;
	}

	public virtual long? GetLong(Config config, string section, string subsection, string name, long? defaultValue) {
		string str = config.GetString(section, subsection, name);
		if (str == null) {
			return defaultValue;
		}
		try {
			return Long.ValueOf(StringUtils.ParseLongWithSuffix(str, false));
		}
		catch (System.IndexOutOfRangeException e) {
			// Empty
			return defaultValue;
		}
		catch (NumberFormatException nfe) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidIntegerValue, section, name, str), nfe);
		}
	}

	public virtual long GetTimeUnit(Config config, string section, string subsection, string name, long defaultValue, TimeUnit wantUnit) {
		return NeverNull<long?>(GetTimeUnit(config, section, subsection, name, Long.ValueOf(defaultValue), wantUnit)).Value;
	}

	public virtual long? GetTimeUnit(Config config, string section, string subsection, string name, long? defaultValue, TimeUnit wantUnit) {
		string valueString = config.GetString(section, subsection, name);
		if (valueString == null) {
			return defaultValue;
		}
		string s = valueString.TrimAscii();
		if (s.Length == 0) {
			return defaultValue;
		}
		if (s.StartsWithOrdinal("-")) {
			//$NON-NLS-1$
			throw NotTimeUnit(section, subsection, name, valueString);
		}
		Matcher m = Pattern.Compile("^(0|[1-9][0-9]*)\\s*(.*)$").Matcher(Strings.Chars(s));
		if (!m.Matches()) {
			throw NotTimeUnit(section, subsection, name, valueString);
		}
		string digits = m.Group(1);
		string unitName = m.Group(2).TrimAscii();
		TimeUnit inputUnit;
		int inputMul;
		if (unitName.IsEmpty()) {
			inputUnit = wantUnit;
			inputMul = 1;
		}
		else if (Match(unitName, "ns", "nanoseconds")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			inputUnit = TimeUnit.NANOSECONDS;
			inputMul = 1;
		}
		else if (Match(unitName, "us", "microseconds")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			inputUnit = TimeUnit.MICROSECONDS;
			inputMul = 1;
		}
		else if (Match(unitName, "ms", "milliseconds")) {
			//$NON-NLS-1$ //$NON-NLS-2$
			inputUnit = TimeUnit.MILLISECONDS;
			inputMul = 1;
		}
		else if (Match(unitName, "s", "sec", "second", "seconds")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$ //$NON-NLS-4$
			inputUnit = TimeUnit.SECONDS;
			inputMul = 1;
		}
		else if (Match(unitName, "m", "min", "minute", "minutes")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$ //$NON-NLS-4$
			inputUnit = TimeUnit.MINUTES;
			inputMul = 1;
		}
		else if (Match(unitName, "h", "hr", "hour", "hours")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$ //$NON-NLS-4$
			inputUnit = TimeUnit.HOURS;
			inputMul = 1;
		}
		else if (Match(unitName, "d", "day", "days")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
			inputUnit = TimeUnit.DAYS;
			inputMul = 1;
		}
		else if (Match(unitName, "w", "week", "weeks")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
			inputUnit = TimeUnit.DAYS;
			inputMul = 7;
		}
		else if (Match(unitName, "mon", "month", "months")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
			inputUnit = TimeUnit.DAYS;
			inputMul = 30;
		}
		else if (Match(unitName, "y", "year", "years")) {
			//$NON-NLS-1$ //$NON-NLS-2$ //$NON-NLS-3$
			inputUnit = TimeUnit.DAYS;
			inputMul = 365;
		}
		else {
			throw NotTimeUnit(section, subsection, name, valueString);
		}
		try {
			return Long.ValueOf(wantUnit.Convert(Long.ParseLong(digits) * inputMul, inputUnit));
		}
		catch (NumberFormatException nfe) {
			System.ArgumentException iae = NotTimeUnit(section, subsection, unitName, valueString);
			iae.InitCause(nfe);
			throw iae;
		}
	}

	private static bool Match(string a, params string[] cases) {
		foreach (string b in cases) {
			if (b != null && b.EqualsIgnoreCase(a)) {
				return true;
			}
		}
		return false;
	}

	private static System.ArgumentException NotTimeUnit(string section, string subsection, string name, string valueString) {
		if (subsection != null) {
			return new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeUnitValue3, section, subsection, name, valueString));
		}
		return new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTimeUnitValue2, section, name, valueString));
	}

	public virtual List<RefSpec> GetRefSpecs(Config config, string section, string subsection, string name) {
		string[] values = config.GetStringList(section, subsection, name);
		List<RefSpec> result = new ArrayList<RefSpec>(values.Length);
		foreach (string spec in values) {
			result.Add(new RefSpec(spec));
		}
		return result;
	}

	// Trick for the checkers. When we use this, one is never null, but
	// they don't know.
	private static T NeverNull<T>(T one) {
		if (one == null) {
			throw new System.ArgumentException();
		}
		return one;
	}
}
