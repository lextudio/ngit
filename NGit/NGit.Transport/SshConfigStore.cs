/*
 * Copyright (C) 2020, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>An abstraction for a SSH config storage, like the OpenSSH ~/.ssh/config file.</summary>
[Sharpen.JavaName("SshConfigStore")]
public interface ISshConfigStore {
	/// <summary>Locate the configuration for a specific host request.</summary>
	/// <param name="hostName">to look up</param>
	/// <param name="port">the user supplied; &lt;= 0 if none</param>
	/// <param name="userName">the user supplied, may be <c>null</c> or empty if none given</param>
	/// <returns>the configuration for the requested name.</returns>
	ISshConfigStore.IHostConfig Lookup(string hostName, int port, string userName);

	/// <summary>
	/// Locate the configuration for a specific host request and if the
	/// configuration has no values for <see cref="SshConstants.HostName"/>,
	/// <see cref="SshConstants.Port"/>, <see cref="SshConstants.User"/>, or
	/// <see cref="SshConstants.ConnectionAttempts"/>, fill those values with defaults
	/// from the arguments:
	/// </summary>
	/// <param name="hostName">host name to look up</param>
	/// <param name="port">port number; &lt;= 0 if none</param>
	/// <param name="userName">the user name, may be <c>null</c> or empty if none given</param>
	/// <returns>the configuration for the requested name.</returns>
	/// <remarks>
	/// Description of arguments
	///
	/// ssh config key
	/// value from argument
	///
	/// <c>HostName</c>
	/// <c>hostName</c>
	///
	/// <c>Port</c>
	/// <c>port &gt; 0 ? port : 22</c>
	///
	/// <c>User</c>
	/// <c>userName</c>
	///
	/// <c>ConnectionAttempts</c>
	/// <c>1</c>
	/// </remarks>
	ISshConfigStore.IHostConfig LookupDefault(string hostName, int port, string userName);

	/// <summary>
	/// A host entry from the ssh config. Any merging of global values and of
	/// several matching host entries, %-substitutions, and ~ replacement have
	/// all been done.
	/// </summary>
	[Sharpen.JavaName("HostConfig")]
	public interface IHostConfig {
		/// <summary>
		/// Retrieves the value of a single-valued key, or the first if the key
		/// has multiple values. Keys are case-insensitive, so
		/// <c>getValue("HostName") == getValue("HOSTNAME")</c>.
		/// </summary>
		/// <param name="key">to get the value of</param>
		/// <returns>the value, or <c>null</c> if none</returns>
		string GetValue(string key);

		/// <summary>
		/// Retrieves the values of a multi- or list-valued key. Keys are
		/// case-insensitive, so
		/// <c>getValue("HostName") == getValue("HOSTNAME")</c>.
		/// </summary>
		/// <param name="key">to get the values of</param>
		/// <returns>a possibly empty list of values</returns>
		List<string> GetValues(string key);

		/// <summary>
		/// Retrieves an unmodifiable map of all single-valued options, with
		/// case-insensitive lookup by keys.
		/// </summary>
		/// <value>all single-valued options</value>
		Map<string, string> Options { get; }

		/// <summary>
		/// Retrieves an unmodifiable map of all multi- or list-valued options,
		/// with case-insensitive lookup by keys.
		/// </summary>
		/// <value>all multi-valued options</value>
		Map<string, List<string>> MultiValuedOptions { get; }
	}

	internal sealed class HostConfig_1 : ISshConfigStore.IHostConfig {
		internal HostConfig_1() {
		}

		public string GetValue(string key) {
			return null;
		}

		public List<string> GetValues(string key) {
			return Collections.EmptyList<string>();
		}

		public Map<string, string> Options => Collections.EmptyMap<string, string>();

		public Map<string, List<string>> MultiValuedOptions => Collections.EmptyMap<string, List<string>>();
	}

	/// <summary>An empty <see cref="ISshConfigStore.IHostConfig"/>.</summary>
	[Sharpen.JavaName("EMPTY_CONFIG")] public static readonly ISshConfigStore.IHostConfig EmptyConfig = new HostConfig_1();
}
