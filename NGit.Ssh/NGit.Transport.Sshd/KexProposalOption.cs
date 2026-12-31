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
	[Sharpen.JavaName("ALGORITHMS")] public static readonly KexProposalOption Algorithms = (KexProposalOption)new KexProposalOption().Init("ALGORITHMS", 0);

	/// <summary>Server host key algorithms (<c>server_host_key_algorithms</c>).</summary>
	[Sharpen.JavaName("SERVERKEYS")] public static readonly KexProposalOption Serverkeys = (KexProposalOption)new KexProposalOption().Init("SERVERKEYS", 1);

	/// <summary>
	/// Client-to-server ciphers
	/// (<c>encryption_algorithms_client_to_server</c>).
	/// </summary>
	[Sharpen.JavaName("C2SENC")] public static readonly KexProposalOption C2senc = (KexProposalOption)new KexProposalOption().Init("C2SENC", 2);

	/// <summary>
	/// Server-to-client ciphers
	/// (<c>encryption_algorithms_server_to_client</c>).
	/// </summary>
	[Sharpen.JavaName("S2CENC")] public static readonly KexProposalOption S2cenc = (KexProposalOption)new KexProposalOption().Init("S2CENC", 3);

	/// <summary>Client-to-server MACs (<c>mac_algorithms_client_to_server</c>).</summary>
	[Sharpen.JavaName("C2SMAC")] public static readonly KexProposalOption C2smac = (KexProposalOption)new KexProposalOption().Init("C2SMAC", 4);

	/// <summary>Server-to-client MACs (<c>mac_algorithms_server_to_client</c>).</summary>
	[Sharpen.JavaName("S2CMAC")] public static readonly KexProposalOption S2cmac = (KexProposalOption)new KexProposalOption().Init("S2CMAC", 5);

	/// <summary>
	/// Client-to-server compression
	/// (<c>compression_algorithms_client_to_server</c>).
	/// </summary>
	[Sharpen.JavaName("C2SCOMP")] public static readonly KexProposalOption C2scomp = (KexProposalOption)new KexProposalOption().Init("C2SCOMP", 6);

	/// <summary>
	/// Server-to-client compression
	/// (<c>compression_algorithms_server_to_client</c>).
	/// </summary>
	[Sharpen.JavaName("S2CCOMP")] public static readonly KexProposalOption S2ccomp = (KexProposalOption)new KexProposalOption().Init("S2CCOMP", 7);

	/// <summary>Client-to-server languages (<c>languages_client_to_server</c>).</summary>
	[Sharpen.JavaName("C2SLANG")] public static readonly KexProposalOption C2slang = (KexProposalOption)new KexProposalOption().Init("C2SLANG", 8);

	/// <summary>Server-to-client languages (<c>languages_server_to_client</c>).</summary>
	[Sharpen.JavaName("S2CLANG")] public static readonly KexProposalOption S2clang = (KexProposalOption)new KexProposalOption().Init("S2CLANG", 9);

	private static readonly KexProposalOption[] values_ = { Algorithms, Serverkeys, C2senc, S2cenc, C2smac, S2cmac, C2scomp, S2ccomp, C2slang, S2clang };

	public static KexProposalOption[] Values() {
		return (KexProposalOption[])values_.Clone();
	}

	public static KexProposalOption ValueOf(string name) {
		return (KexProposalOption)Sharpen.Enum.ValueOf(typeof(KexProposalOption), name);
	}
}
