/*
 * Copyright (C) 2018, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Parser;

using Sharpen;

/// <summary>
/// In a push, the client sends a list of commands. The first command
/// is special, as it can include a list of capabilities at its end.
/// </summary>
/// <remarks>
/// <para>
/// For example:
/// "oid oid name\0cap1 cap cap3"
/// </para><para>
/// Not to be confused with <see cref="FirstWant"/>, nor with the first line
/// of the reference advertisement parsed by
/// <c>BasePackConnection.readAdvertisedRefs</c>.
/// </para><para>
/// This class parses the inputted command line and holds the results:
/// the actual command line and the capabilities.</para>
/// </remarks>
public sealed class FirstCommand {
	private readonly string line;

	private readonly Map<string, string> capabilities;

	/// <summary>Parse the first line of a receive-pack request.</summary>
	/// <param name="line">line from the client.</param>
	/// <returns>an instance of FirstCommand with capabilities parsed out</returns>
	public static FirstCommand FromLine(string line) {
		int nul = line.IndexOfOrdinal('\u0000');
		if (nul < 0) {
			return new FirstCommand(line, Collections.EmptyMap<string, string>());
		}
		string[] splitCapablities = line.Substring(nul + 1).SplitRegex(" ");
		//$NON-NLS-1$
		Map<string, string> options = new HashMap<string, string>();
		foreach (string c in splitCapablities) {
			int i = c.IndexOfOrdinal("=");
			//$NON-NLS-1$
			if (i != -1) {
				options.Put(c.SubstringTo(0, i), c.Substring(i + 1));
			}
			else {
				options.Put(c, null);
			}
		}
		return new FirstCommand(line.SubstringTo(0, nul), Collections.UnmodifiableMap<string, string>(options));
	}

	private FirstCommand(string line, Map<string, string> capabilities) {
		this.line = line;
		this.capabilities = capabilities;
	}

	/// <summary>Get line</summary>
	/// <value>non-capabilities part of the line.</value>
	public string Line => line;

	/// <summary>Get capabilities</summary>
	/// <value>capabilities parsed from the line, as an immutable map.</value>
	public Map<string, string> Capabilities => capabilities;
}
