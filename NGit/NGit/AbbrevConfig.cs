/*
 * Copyright (C) 2022,  Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using InvalidConfigurationException = NGit.Api.Errors.InvalidConfigurationException;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Git configuration option <see href="https://git-scm.com/docs/git-config#Documentation/git-config.txt-coreabbrev">
/// core.abbrev</see>
/// </summary>
public sealed class AbbrevConfig {
	[Sharpen.JavaName("VALUE_NO")] private const string ValueNo = "no";

	//$NON-NLS-1$
	[Sharpen.JavaName("VALUE_AUTO")] private const string ValueAuto = "auto";

	//$NON-NLS-1$
	/// <summary>The minimum value of abbrev</summary>
	[Sharpen.JavaName("MIN_ABBREV")] public const int MinAbbrev = 4;

	/// <summary>
	/// Cap configured core.abbrev to range between minimum of 4 and number of
	/// hex-digits of a full object id.
	/// </summary>
	/// <param name="len">configured number of hex-digits to abbreviate object ids to</param>
	/// <returns>
	/// core.abbrev capped to range between minimum of 4 and number of
	///         hex-digits of a full object id
	/// </returns>
	public static int CapAbbrev(int len) {
		return JavaMath.Min(JavaMath.Max(MinAbbrev, len), Constants.ObjectIdStringLength);
	}

	/// <summary>No abbreviation</summary>
	[Sharpen.JavaName("NO")] public static readonly AbbrevConfig No = new AbbrevConfig(Constants.ObjectIdStringLength);

	/// <summary>Parse string value of core.abbrev git option for a given repository</summary>
	/// <param name="repo">repository</param>
	/// <returns>the parsed AbbrevConfig</returns>
	/// <exception cref="InvalidConfigurationException">if value of core.abbrev is invalid</exception>
	public static AbbrevConfig ParseFromConfig(Repository repo) {
		Config config = repo.GetConfig();
		string value = config.GetString(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyAbbrev);
		if (value == null || value.EqualsIgnoreCase(ValueAuto)) {
			return Auto(repo);
		}
		if (value.EqualsIgnoreCase(ValueNo)) {
			return No;
		}
		try {
			int len = config.GetIntInRange(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyAbbrev, MinAbbrev, Constants.ObjectIdStringLength, ITypedConfigGetter.UnsetInt);
			if (len == ITypedConfigGetter.UnsetInt) {
				// Unset was checked above. If we get UNSET_INT here, then
				// either the value was UNSET_INT, or it was an invalid value
				// (not an integer, or out of range), and EGit's
				// ReportingTypedGetter caught the exception and has logged a
				// warning. In either case we should fall back to some sane
				// default.
				len = Constants.ObjectIdAbbrevStringLength;
			}
			return new AbbrevConfig(len);
		}
		catch (System.ArgumentException e) {
			throw new InvalidConfigurationException(MessageFormat.Format(JGitText.Get().invalidCoreAbbrev, value), e);
		}
	}

	/// <summary>
	/// An appropriate value is computed based on the approximate number of
	/// packed objects in a repository, which hopefully is enough for abbreviated
	/// object names to stay unique for some time.
	/// </summary>
	/// <param name="repo">the repository the AbbrevConfig shall be computed for</param>
	/// <returns>
	/// appropriate value computed based on the approximate number of
	///         packed objects in a repository
	/// </returns>
	private static AbbrevConfig Auto(Repository repo) {
		long count = repo.ObjectDatabase.ApproximateObjectCount;
		if (count == -1) {
			return new AbbrevConfig(Constants.ObjectIdAbbrevStringLength);
		}
		// find msb, round to next power of 2
		int len = 63 - Long.NumberOfLeadingZeros(count) + 1;
		// With the order of 2^len objects, we expect a collision at
		// 2^(len/2). But we also care about hex chars, not bits, and
		// there are 4 bits per hex. So all together we need to divide
		// by 2; but we also want to round odd numbers up, hence adding
		// one before dividing.
		len = (len + 1) / 2;
		// for small repos use at least fallback length
		return new AbbrevConfig(JavaMath.Max(len, Constants.ObjectIdAbbrevStringLength));
	}

	/// <summary>
	/// All other possible abbreviation lengths. Valid range 4 to number of
	/// hex-digits of an unabbreviated object id (40 for SHA1 object ids, jgit
	/// doesn't support SHA256 yet).
	/// </summary>
	private int abbrev;

	/// <summary>Create an <c>AbbrevConfig</c></summary>
	/// <param name="abbrev">abbreviation length</param>
	private AbbrevConfig(int abbrev) {
		this.abbrev = CapAbbrev(abbrev);
	}

	/// <summary>Get the configured abbreviation length for object ids.</summary>
	/// <returns>the configured abbreviation length for object ids</returns>
	public int Get() {
		return abbrev;
	}

	public override string ToString() {
		return Integer.ToString(abbrev);
	}
}
