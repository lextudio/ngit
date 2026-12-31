/*
 * Copyright (C) 2026 Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using KexProposalOption = NGit.Transport.Sshd.KexProposalOption;

/// <summary>
/// Converts Apache MINA sshd <c>KexProposalOption</c> values into JGit's
/// <see cref="KexProposalOption"/> without exposing Apache MINA sshd types.
/// </summary>
internal sealed class KexProposalOptionConverter {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(KexProposalOptionConverter));

	private KexProposalOptionConverter() {
		// No instantiation
	}

	internal static KexProposalOption FromApache(global::SshdSharp.Common.Kex.KexProposalOption option) {
		switch (option?.Ordinal()) {
		case 0 /* ALGORITHMS */:
			return KexProposalOption.ALGORITHMS;
		case 1 /* SERVERKEYS */:
			return KexProposalOption.SERVERKEYS;
		case 2 /* C2SENC */:
			return KexProposalOption.C2SENC;
		case 3 /* S2CENC */:
			return KexProposalOption.S2CENC;
		case 4 /* C2SMAC */:
			return KexProposalOption.C2SMAC;
		case 5 /* S2CMAC */:
			return KexProposalOption.S2CMAC;
		case 6 /* C2SCOMP */:
			return KexProposalOption.C2SCOMP;
		case 7 /* S2CCOMP */:
			return KexProposalOption.S2CCOMP;
		case 8 /* C2SLANG */:
			return KexProposalOption.C2SLANG;
		case 9 /* S2CLANG */:
			return KexProposalOption.S2CLANG;
		case null:
			return null;
		default:
			{
				LOG.Warn("Unrecognized Apache SSHD KEX proposal option: {}", option);
				return null;
			}
		}
	}

	internal static Map<KexProposalOption, string> FromApacheMap(Map<global::SshdSharp.Common.Kex.KexProposalOption, string> source) {
		if (source == null) {
			return null;
		}
		Map<KexProposalOption, string> mapped = new EnumMap<KexProposalOption, string>(typeof(KexProposalOption));
		source.ForEach(new BiConsumerLambda<global::SshdSharp.Common.Kex.KexProposalOption, string>((key, value) => {
			KexProposalOption option = FromApache(key);
			if (option != null) {
				mapped.Put(option, value);
			}
		}));
		return Collections.UnmodifiableMap<KexProposalOption, string>(mapped);
	}
}
