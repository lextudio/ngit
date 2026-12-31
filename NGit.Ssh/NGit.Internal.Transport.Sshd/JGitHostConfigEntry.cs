/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using HostConfigEntry = SshdSharp.Client.Config.Hosts.HostConfigEntry;

/// <summary>
/// A <see cref="HostConfigEntry"/> that provides access to the multi-valued keys as
/// lists of strings. The super class treats them as single strings containing
/// comma-separated lists.
/// </summary>
public class JGitHostConfigEntry : HostConfigEntry {
	private Map<string, List<string>> multiValuedOptions;

	/// <summary>Retrieves all multi-valued options.</summary>
	/// <value>an unmodifiable map</value>
	public virtual Map<string, List<string>> MultiValuedOptions {
		get {
			Map<string, List<string>> options = multiValuedOptions;
			if (options == null) {
				return Collections.EmptyMap<string, List<string>>();
			}
			return Collections.UnmodifiableMap<string, List<string>>(options);
		}
		set {
			multiValuedOptions = value;
		}
	}
}
