/*
 * Copyright (C) 2022 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;

/// <summary>
/// Support for URL translations via git configs <c>url.&lt;base&gt;.insteadOf</c> and
/// <c>url.&lt;base&gt;.pushInsteadOf</c>.
/// </summary>
public class UrlConfig {
	[Sharpen.JavaName("KEY_INSTEADOF")] private const string KeyInsteadof = "insteadof";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_PUSHINSTEADOF")] private const string KeyPushinsteadof = "pushinsteadof";

	//$NON-NLS-1$
	[Sharpen.JavaName("SECTION_URL")] private const string SectionUrl = "url";

	//$NON-NLS-1$
	private readonly Config config;

	private Map<string, string> insteadOf;

	private Map<string, string> pushInsteadOf;

	/// <summary>Creates a new <see cref="UrlConfig"/> instance.</summary>
	/// <param name="config"><see cref="Config"/> to read values from</param>
	public UrlConfig(Config config) {
		this.config = config;
	}

	/// <summary>
	/// Performs replacements as defined by git config
	/// <c>url.&lt;base&gt;.insteadOf</c>. If there is no match, the input is returned
	/// unchanged.
	/// </summary>
	/// <param name="url">to substitute</param>
	/// <returns>the <c>url</c> with substitution applied</returns>
	public virtual string Replace(string url) {
		if (insteadOf == null) {
			insteadOf = Load(KeyInsteadof);
		}
		return Replace(url, insteadOf);
	}

	/// <summary>Tells whether there are push replacements.</summary>
	/// <returns>
	/// <c>true</c> if there are push replacements, <c>false</c>
	///         otherwise
	/// </returns>
	public virtual bool HasPushReplacements() {
		if (pushInsteadOf == null) {
			pushInsteadOf = Load(KeyPushinsteadof);
		}
		return !pushInsteadOf.IsEmpty();
	}

	/// <summary>
	/// Performs replacements as defined by git config
	/// <c>url.&lt;base&gt;.pushInsteadOf</c>. If there is no match, the input is
	/// returned unchanged.
	/// </summary>
	/// <param name="url">to substitute</param>
	/// <returns>the <c>url</c> with substitution applied</returns>
	public virtual string ReplacePush(string url) {
		if (pushInsteadOf == null) {
			pushInsteadOf = Load(KeyPushinsteadof);
		}
		return Replace(url, pushInsteadOf);
	}

	private Map<string, string> Load(string key) {
		Map<string, string> replacements = new HashMap<string, string>();
		foreach (string url in config.GetSubsections(SectionUrl)) {
			foreach (string prefix in config.GetStringList(SectionUrl, url, key)) {
				replacements.Put(prefix, url);
			}
		}
		return replacements;
	}

	private string Replace(string uri, Map<string, string> replacements) {
		Map.Entry<string, string> match = null;
		foreach (Map.Entry<string, string> replacement in replacements.EntrySet()) {
			// Ignore current entry if not longer than previous match
			if (match != null && match.GetKey().Length > replacement.GetKey().Length) {
				continue;
			}
			if (uri.StartsWithOrdinal(replacement.GetKey())) {
				match = replacement;
			}
		}
		if (match != null) {
			return match.GetValue() + uri.Substring(match.GetKey().Length);
		}
		return uri;
	}
}
