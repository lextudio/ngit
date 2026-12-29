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

/*
 * Support for URL translations via git configs {@code url.<base>.insteadOf} and
 * {@code url.<base>.pushInsteadOf}.
 *
 * @since 6.2
 */
public class UrlConfig {
	private const string KEY_INSTEADOF = "insteadof";

	//$NON-NLS-1$
	private const string KEY_PUSHINSTEADOF = "pushinsteadof";

	//$NON-NLS-1$
	private const string SECTION_URL = "url";

	//$NON-NLS-1$
	private readonly Config config;

	private Map<string, string> insteadOf;

	private Map<string, string> pushInsteadOf;

	/*
	 * Creates a new {@link UrlConfig} instance.
	 *
	 * @param config
	 *            {@link Config} to read values from
	 */
	public UrlConfig(Config config) {
		this.config = config;
	}

	/*
	 * Performs replacements as defined by git config
	 * {@code url.<base>.insteadOf}. If there is no match, the input is returned
	 * unchanged.
	 *
	 * @param url
	 *            to substitute
	 * @return the {@code url} with substitution applied
	 */
	public virtual string Replace(string url) {
		if (insteadOf == null) {
			insteadOf = Load(KEY_INSTEADOF);
		}
		return Replace(url, insteadOf);
	}

	/*
	 * Tells whether there are push replacements.
	 *
	 * @return {@code true} if there are push replacements, {@code false}
	 *         otherwise
	 */
	public virtual bool HasPushReplacements() {
		if (pushInsteadOf == null) {
			pushInsteadOf = Load(KEY_PUSHINSTEADOF);
		}
		return !pushInsteadOf.IsEmpty();
	}

	/*
	 * Performs replacements as defined by git config
	 * {@code url.<base>.pushInsteadOf}. If there is no match, the input is
	 * returned unchanged.
	 *
	 * @param url
	 *            to substitute
	 * @return the {@code url} with substitution applied
	 */
	public virtual string ReplacePush(string url) {
		if (pushInsteadOf == null) {
			pushInsteadOf = Load(KEY_PUSHINSTEADOF);
		}
		return Replace(url, pushInsteadOf);
	}

	private Map<string, string> Load(string key) {
		Map<string, string> replacements = new HashMap<string, string>();
		foreach (string url in config.GetSubsections(SECTION_URL)) {
			foreach (string prefix in config.GetStringList(SECTION_URL, url, key)) {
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
