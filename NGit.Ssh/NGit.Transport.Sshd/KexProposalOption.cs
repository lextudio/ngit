/*
 * Copyright (C) 2026 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>
/// Key-exchange proposal categories defined by RFC 4253 section 7.1, matching
/// Apache MINA sshd's <c>KexProposalOption</c>.
/// </summary>
public class KexProposalOption : Sharpen.Enum {
	/// <summary>Key-exchange algorithms (<c>kex_algorithms</c>).</summary>
	public static readonly KexProposalOption ALGORITHMS = (KexProposalOption)new KexProposalOption().Init("ALGORITHMS", 0);

	/// <summary>Server host key algorithms (<c>server_host_key_algorithms</c>).</summary>
	public static readonly KexProposalOption SERVERKEYS = (KexProposalOption)new KexProposalOption().Init("SERVERKEYS", 1);

	/// <summary>
	/// Client-to-server ciphers
	/// (<c>encryption_algorithms_client_to_server</c>).
	/// </summary>
	public static readonly KexProposalOption C2SENC = (KexProposalOption)new KexProposalOption().Init("C2SENC", 2);

	/// <summary>
	/// Server-to-client ciphers
	/// (<c>encryption_algorithms_server_to_client</c>).
	/// </summary>
	public static readonly KexProposalOption S2CENC = (KexProposalOption)new KexProposalOption().Init("S2CENC", 3);

	/// <summary>Client-to-server MACs (<c>mac_algorithms_client_to_server</c>).</summary>
	public static readonly KexProposalOption C2SMAC = (KexProposalOption)new KexProposalOption().Init("C2SMAC", 4);

	/// <summary>Server-to-client MACs (<c>mac_algorithms_server_to_client</c>).</summary>
	public static readonly KexProposalOption S2CMAC = (KexProposalOption)new KexProposalOption().Init("S2CMAC", 5);

	/// <summary>
	/// Client-to-server compression
	/// (<c>compression_algorithms_client_to_server</c>).
	/// </summary>
	public static readonly KexProposalOption C2SCOMP = (KexProposalOption)new KexProposalOption().Init("C2SCOMP", 6);

	/// <summary>
	/// Server-to-client compression
	/// (<c>compression_algorithms_server_to_client</c>).
	/// </summary>
	public static readonly KexProposalOption S2CCOMP = (KexProposalOption)new KexProposalOption().Init("S2CCOMP", 7);

	/// <summary>Client-to-server languages (<c>languages_client_to_server</c>).</summary>
	public static readonly KexProposalOption C2SLANG = (KexProposalOption)new KexProposalOption().Init("C2SLANG", 8);

	/// <summary>Server-to-client languages (<c>languages_server_to_client</c>).</summary>
	public static readonly KexProposalOption S2CLANG = (KexProposalOption)new KexProposalOption().Init("S2CLANG", 9);

	private static readonly KexProposalOption[] values_ = { ALGORITHMS, SERVERKEYS, C2SENC, S2CENC, C2SMAC, S2CMAC, C2SCOMP, S2CCOMP, C2SLANG, S2CLANG };

	public static KexProposalOption[] Values() {
		return (KexProposalOption[])values_.Clone();
	}

	public static KexProposalOption ValueOf(string name) {
		return (KexProposalOption)Sharpen.Enum.ValueOf(typeof(KexProposalOption), name);
	}
}
