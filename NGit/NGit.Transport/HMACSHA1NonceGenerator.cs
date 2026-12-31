/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Repository = NGit.Repository;

/// <summary>The nonce generator which was first introduced to git-core.</summary>
public class HMACSHA1NonceGenerator : INonceGenerator {
	private Mac mac;

	/// <summary>Constructor for HMACSHA1NonceGenerator.</summary>
	/// <param name="seed">seed the generator</param>
	public HMACSHA1NonceGenerator(string seed) {
		try {
			byte[] keyBytes = seed.GetBytes(StandardCharsets.ISO_8859_1);
			SecretKeySpec signingKey = new SecretKeySpec(keyBytes, "HmacSHA1");
			//$NON-NLS-1$
			mac = Mac.GetInstance("HmacSHA1");
			//$NON-NLS-1$
			mac.Init(signingKey);
		}
		catch (InvalidKeyException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
		catch (NoSuchAlgorithmException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
	}

	public virtual string CreateNonce(Repository repo, long timestamp) {
		lock (this) {
			string input = repo.Identifier + ":" + Strings.ValueOf(timestamp);
			//$NON-NLS-1$
			byte[] rawHmac = mac.DoFinal(input.GetBytes(StandardCharsets.UTF_8));
			return Long.ToString(timestamp) + "-" + ToHex(rawHmac);
			//$NON-NLS-1$
		}
	}

	public virtual PushCertificate.NonceStatus Verify(string received, string sent, Repository db, bool allowSlop, int slop) {
		if (received.IsEmpty()) {
			return PushCertificate.NonceStatus.Missing;
		}
		else if (sent.IsEmpty()) {
			return PushCertificate.NonceStatus.Unsolicited;
		}
		else if (received.Equals(sent)) {
			return PushCertificate.NonceStatus.Ok;
		}
		if (!allowSlop) {
			return PushCertificate.NonceStatus.Bad;
		}
		/* nonce is concat(<seconds-since-epoch>, "-", <hmac>) */
		int idxSent = sent.IndexOfOrdinal('-');
		int idxRecv = received.IndexOfOrdinal('-');
		if (idxSent == -1 || idxRecv == -1) {
			return PushCertificate.NonceStatus.Bad;
		}
		string signedStampStr = received.SubstringTo(0, idxRecv);
		string advertisedStampStr = sent.SubstringTo(0, idxSent);
		long signedStamp;
		long advertisedStamp;
		try {
			signedStamp = Long.ParseLong(signedStampStr);
			advertisedStamp = Long.ParseLong(advertisedStampStr);
		}
		catch (System.ArgumentException e) {
			return PushCertificate.NonceStatus.Bad;
		}
		// what we would have signed earlier
		string expect = CreateNonce(db, signedStamp);
		if (!expect.Equals(received)) {
			return PushCertificate.NonceStatus.Bad;
		}
		long nonceStampSlop = JavaMath.Abs(advertisedStamp - signedStamp);
		if (nonceStampSlop <= slop) {
			return PushCertificate.NonceStatus.Ok;
		}
		return PushCertificate.NonceStatus.Slop;
	}

	[Sharpen.JavaName("HEX")] private const string Hex = "0123456789ABCDEF";

	//$NON-NLS-1$
	private static string ToHex(byte[] bytes) {
		StringBuilder builder = new StringBuilder(2 * bytes.Length);
		foreach (byte b in bytes) {
			builder.Append(Hex[(b & 0xF0) >> 4]);
			builder.Append(Hex[b & 0xF]);
		}
		return builder.ToString();
	}
}
