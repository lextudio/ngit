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

/*
 * Key-exchange proposal categories defined by RFC 4253 section 7.1, matching
 * Apache MINA sshd's {@code KexProposalOption}.
 *
 * @since 8.1
 */
public class KexProposalOption : Sharpen.Enum {
	/* Key-exchange algorithms ({@code kex_algorithms}). */
	public static readonly KexProposalOption ALGORITHMS = (KexProposalOption)new KexProposalOption().Init("ALGORITHMS", 0);

	/* Server host key algorithms ({@code server_host_key_algorithms}). */
	public static readonly KexProposalOption SERVERKEYS = (KexProposalOption)new KexProposalOption().Init("SERVERKEYS", 1);

	/*
	 * Client-to-server ciphers
	 * ({@code encryption_algorithms_client_to_server}).
	 */
	public static readonly KexProposalOption C2SENC = (KexProposalOption)new KexProposalOption().Init("C2SENC", 2);

	/*
	 * Server-to-client ciphers
	 * ({@code encryption_algorithms_server_to_client}).
	 */
	public static readonly KexProposalOption S2CENC = (KexProposalOption)new KexProposalOption().Init("S2CENC", 3);

	/* Client-to-server MACs ({@code mac_algorithms_client_to_server}). */
	public static readonly KexProposalOption C2SMAC = (KexProposalOption)new KexProposalOption().Init("C2SMAC", 4);

	/* Server-to-client MACs ({@code mac_algorithms_server_to_client}). */
	public static readonly KexProposalOption S2CMAC = (KexProposalOption)new KexProposalOption().Init("S2CMAC", 5);

	/*
	 * Client-to-server compression
	 * ({@code compression_algorithms_client_to_server}).
	 */
	public static readonly KexProposalOption C2SCOMP = (KexProposalOption)new KexProposalOption().Init("C2SCOMP", 6);

	/*
	 * Server-to-client compression
	 * ({@code compression_algorithms_server_to_client}).
	 */
	public static readonly KexProposalOption S2CCOMP = (KexProposalOption)new KexProposalOption().Init("S2CCOMP", 7);

	/*
	 * Client-to-server languages ({@code languages_client_to_server}).
	 */
	public static readonly KexProposalOption C2SLANG = (KexProposalOption)new KexProposalOption().Init("C2SLANG", 8);

	/*
	 * Server-to-client languages ({@code languages_server_to_client}).
	 */
	public static readonly KexProposalOption S2CLANG = (KexProposalOption)new KexProposalOption().Init("S2CLANG", 9);

	private static readonly KexProposalOption[] values_ = { ALGORITHMS, SERVERKEYS, C2SENC, S2CENC, C2SMAC, S2CMAC, C2SCOMP, S2CCOMP, C2SLANG, S2CLANG };

	public static KexProposalOption[] Values() {
		return (KexProposalOption[])values_.Clone();
	}

	public static KexProposalOption ValueOf(string name) {
		return (KexProposalOption)Sharpen.Enum.ValueOf(typeof(KexProposalOption), name);
	}
}
