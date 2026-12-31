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
using JGitText = NGit.Internal.JGitText;
using PackProtocolException = NGit.Errors.PackProtocolException;

/// <summary>
/// In the pack negotiation phase (protocol v0/v1), the client sends a list of
/// wants. The first "want" line is special, as it (can) have a list of
/// capabilities appended.
///
/// E.g. "want oid cap1 cap2 cap3"
///
/// Do not confuse this line with the first one in the reference advertisement,
/// which is sent by the server, looks like
/// "b8f7c471373b8583ced0025cfad8c9916c484b76 HEAD\0 cap1 cap2 cap3" and is
/// parsed by the BasePackConnection.readAdvertisedRefs method.
///
/// This class parses the input want line and holds the results: the actual want
/// line and the capabilities.
/// </summary>
public class FirstWant {
	private readonly string line;

	private readonly Set<string> capabilities;

	private readonly string agent;

	private readonly string clientSID;

	[Sharpen.JavaName("AGENT_PREFIX")] private const string AgentPrefix = "agent=";

	[Sharpen.JavaName("SESSION_ID_PREFIX")] private const string SessionIdPrefix = "session-id=";

	/// <summary>Parse the first want line in the protocol v0/v1 pack negotiation.</summary>
	/// <param name="line">line from the client.</param>
	/// <returns>an instance of FirstWant</returns>
	/// <exception cref="PackProtocolException">if the line doesn't follow the protocol format.</exception>
	public static FirstWant FromLine(string line) {
		string wantLine;
		Set<string> capabilities;
		string agent = null;
		string clientSID = null;
		if (line.Length > 45) {
			string opt = line.Substring(45);
			if (!opt.StartsWithOrdinal(" ")) {
				//$NON-NLS-1$
				throw new PackProtocolException(JGitText.Get().wantNoSpaceWithCapabilities);
			}
			opt = opt.Substring(1);
			HashSet<string> opts = new HashSet<string>();
			foreach (string clientCapability in opt.SplitRegex(" ")) {
				//$NON-NLS-1$
				if (clientCapability.StartsWithOrdinal(AgentPrefix)) {
					agent = clientCapability.Substring(AgentPrefix.Length);
				}
				else if (clientCapability.StartsWithOrdinal(SessionIdPrefix)) {
					clientSID = clientCapability.Substring(SessionIdPrefix.Length);
				}
				else {
					opts.Add(clientCapability);
				}
			}
			wantLine = line.SubstringTo(0, 45);
			capabilities = Collections.UnmodifiableSet<string>(opts);
		}
		else {
			wantLine = line;
			capabilities = Collections.EmptySet<string>();
		}
		return new FirstWant(wantLine, capabilities, agent, clientSID);
	}

	private FirstWant(string line, Set<string> capabilities, string agent, string clientSID) {
		this.line = line;
		this.capabilities = capabilities;
		this.agent = agent;
		this.clientSID = clientSID;
	}

	/// <summary>Get line</summary>
	/// <value>non-capabilities part of the line.</value>
	public virtual string Line => line;

	/// <summary>Get capabilities</summary>
	/// <value>
	/// capabilities parsed from the line as an immutable set (excluding
	///         agent and session-id).
	/// </value>
	public virtual Set<string> Capabilities => capabilities;

	/// <summary>Get agent</summary>
	/// <value>client user agent parsed from the line.</value>
	public virtual string Agent => agent;

	/// <summary>Get client session-id</summary>
	/// <value>client session-id parsed from the line.</value>
	public virtual string ClientSID => clientSID;
}
