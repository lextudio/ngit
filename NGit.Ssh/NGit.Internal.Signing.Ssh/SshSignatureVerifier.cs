/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using Base64 = NGit.Util.Base64;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using BuiltinSignatures = SshdSharp.Common.Signature.BuiltinSignatures;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using GpgConfig = NGit.GpgConfig;
using ICachingSigningKeyDatabase = NGit.Signing.Ssh.ICachingSigningKeyDatabase;
using IKeyPairProvider = SshdSharp.Common.Keyprovider.IKeyPairProvider;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using ISignature = SshdSharp.Common.Signature.ISignature;
using ISignatureVerifier = NGit.ISignatureVerifier;
using ISigningKeyDatabase = NGit.Signing.Ssh.ISigningKeyDatabase;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using Repository = NGit.Repository;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using VerificationException = NGit.Signing.Ssh.VerificationException;

/// <summary>A <see cref="ISignatureVerifier"/> for SSH signatures.</summary>
public class SshSignatureVerifier : ISignatureVerifier {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshSignatureVerifier));

	private static readonly byte[] OBJECT = new byte[] { unchecked((byte)('o')), unchecked((byte)('b')), unchecked((byte)('j')), unchecked((byte)('e')), unchecked((byte)('c')), unchecked((byte)('t')), unchecked((byte)(' ')) };

	[Sharpen.JavaName("TREE")] private static readonly byte[] Tree = new byte[] { unchecked((byte)('t')), unchecked((byte)('r')), unchecked((byte)('e')), unchecked((byte)('e')), unchecked((byte)(' ')) };

	[Sharpen.JavaName("TYPE")] private static readonly byte[] Type = new byte[] { unchecked((byte)('t')), unchecked((byte)('y')), unchecked((byte)('p')), unchecked((byte)('e')), unchecked((byte)(' ')) };

	public virtual string Name {
		get {
			return "ssh";
			//$NON-NLS-1$
		}
	}

	public virtual ISignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signatureData) {
		// This is a bit stupid. SSH signatures do not store a signer, nor a
		// time the signature was created. So we must use the committer's or
		// tagger's PersonIdent, but here we have neither. But... if we see
		// that the data is a commit or tag, then we can parse the PersonIdent
		// from the data.
		//
		// Note: we cannot assume that absent a principal recorded in the
		// allowedSignersFile or on a certificate that the key used to sign the
		// commit belonged to the committer.
		PersonIdent gitIdentity = GetGitIdentity(data);
		Date signatureDate = null;
		Instant signatureInstant = null;
		if (gitIdentity != null) {
			signatureInstant = gitIdentity.WhenAsInstant;
			signatureDate = Date.From(signatureInstant);
		}
		ISignatureVerifier.TrustLevel trust = ISignatureVerifier.TrustLevel.Never;
		byte[] decodedSignature;
		try {
			decodedSignature = Dearmor(signatureData);
		}
		catch (System.ArgumentException e) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, null, null, false, false, trust, MessageFormat.Format(SshdText.Get().signInvalidSignature, e.Message));
		}
		int start = RawParseUtils.Match(decodedSignature, 0, SshSignatureConstants.Magic);
		if (start < 0) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, null, null, false, false, trust, SshdText.Get().signInvalidMagic);
		}
		ByteArrayBuffer signature = new ByteArrayBuffer(decodedSignature, start, decodedSignature.Length - start);
		long version = signature.GetUInt();
		if (version != SshSignatureConstants.Version) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, null, null, false, false, trust, MessageFormat.Format(SshdText.Get().signInvalidVersion, Long.ToString(version)));
		}
		PublicKey key = signature.GetPublicKey();
		string fingerprint;
		if (key is IOpenSshCertificate cert) {
			fingerprint = KeyUtils.GetFingerPrint(cert.CertPubKey);
			string message = SshCertificateUtils.Verify(cert, signatureInstant);
			if (message != null) {
				return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, message);
			}
		}
		else {
			fingerprint = KeyUtils.GetFingerPrint(key);
		}
		string @namespace = signature.GetString();
		if (!SshSignatureConstants.Namespace.Equals(@namespace)) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, MessageFormat.Format(SshdText.Get().signInvalidNamespace, @namespace));
		}
		signature.GetString();
		// Skip the reserved field
		string hashAlgorithm = signature.GetString();
		byte[] hash;
		try {
			hash = MessageDigest.GetInstance(hashAlgorithm.ToUpperCase(Locale.ROOT)).Digest(data);
		}
		catch (NoSuchAlgorithmException e) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, MessageFormat.Format(SshdText.Get().signUnknownHashAlgorithm, hashAlgorithm));
		}
		ByteArrayBuffer rawSignature = new ByteArrayBuffer(signature.GetBytes());
		if (signature.Available() > 0) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, SshdText.Get().signGarbageAtEnd);
		}
		string signatureAlgorithm = rawSignature.GetString();
		switch (signatureAlgorithm) {
		case IKeyPairProvider.SshDss:
		case IKeyPairProvider.SshDssCert:
		case IKeyPairProvider.SshRsa:
		case IKeyPairProvider.SshRsaCert:
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, MessageFormat.Format(SshdText.Get().signInvalidAlgorithm, signatureAlgorithm));
		}
		string keyType = KeyUtils.GetSignatureAlgorithm(KeyUtils.GetKeyType(key), key);
		if (!KeyUtils.GetCanonicalKeyType(keyType).Equals(KeyUtils.GetCanonicalKeyType(signatureAlgorithm))) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, MessageFormat.Format(SshdText.Get().signMismatchedSignatureAlgorithm, keyType, signatureAlgorithm));
		}
		BuiltinSignatures factory = BuiltinSignatures.FromFactoryName(signatureAlgorithm);
		if (factory == null || !factory.IsSupported) {
			return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, null, false, false, trust, MessageFormat.Format(SshdText.Get().signUnknownSignatureAlgorithm, signatureAlgorithm));
		}
		bool valid;
		string message_1 = null;
		try {
			ISignature verifier = factory.Create();
			verifier.InitVerifier(null, key is IOpenSshCertificate cert_1 ? cert_1.CertPubKey : key);
			// Feed it the data
			Buffer toSign = new ByteArrayBuffer();
			toSign.PutRawBytes(SshSignatureConstants.Magic);
			toSign.PutString(SshSignatureConstants.Namespace);
			toSign.PutUInt(0);
			// reserved: zero-length string
			toSign.PutString(hashAlgorithm);
			toSign.PutBytes(hash);
			verifier.Update(null, toSign.CompactData);
			valid = verifier.Verify(null, rawSignature.GetBytes());
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			Log.Warn("{}", SshdText.Get().signLogFailure, e);
			//$NON-NLS-1$
			valid = false;
			message_1 = SshdText.Get().signSeeLog;
		}
		bool expired = false;
		string principal = null;
		if (valid) {
			if (rawSignature.Available() > 0) {
				valid = false;
				message_1 = SshdText.Get().signGarbageAtEnd;
			}
			else {
				ISigningKeyDatabase database = ISigningKeyDatabase.GetInstance();
				if (database.IsRevoked(repository, config, key)) {
					valid = false;
					if (key is IOpenSshCertificate certificate) {
						message_1 = MessageFormat.Format(SshdText.Get().signCertificateRevoked, KeyUtils.GetFingerPrint(certificate.CaPubKey));
					}
					else {
						message_1 = SshdText.Get().signKeyRevoked;
					}
				}
				else {
					// This may turn a positive verification into a failed one.
					try {
						principal = database.IsAllowed(repository, config, key, SshSignatureConstants.Namespace, gitIdentity);
						if (!StringUtils.IsEmptyOrNull(principal)) {
							trust = ISignatureVerifier.TrustLevel.Full;
						}
						else {
							valid = false;
							message_1 = SshdText.Get().signNoPrincipalMatched;
							trust = ISignatureVerifier.TrustLevel.Unknown;
						}
					}
					catch (VerificationException e) {
						valid = false;
						message_1 = e.Message;
						expired = e.IsExpired;
					}
					catch (System.IO.IOException e) {
						Log.Warn("{}", SshdText.Get().signLogFailure, e);
						//$NON-NLS-1$
						valid = false;
						message_1 = SshdText.Get().signSeeLog;
					}
				}
			}
		}
		return new ISignatureVerifier.SignatureVerification(Name, signatureDate, null, fingerprint, principal, valid, expired, trust, message_1);
	}

	private static PersonIdent GetGitIdentity(byte[] rawObject) {
		// Data from a commit will start with "tree ID\n".
		int i = RawParseUtils.Match(rawObject, 0, Tree);
		if (i > 0) {
			i = RawParseUtils.Committer(rawObject, 0);
			if (i < 0) {
				return null;
			}
			return RawParseUtils.ParsePersonIdent(rawObject, i);
		}
		// Data from a tag will start with "object ID\ntype ".
		i = RawParseUtils.Match(rawObject, 0, OBJECT);
		if (i > 0) {
			i = RawParseUtils.NextLF(rawObject, i);
			i = RawParseUtils.Match(rawObject, i, Type);
			if (i > 0) {
				i = RawParseUtils.Tagger(rawObject, 0);
				if (i < 0) {
					return null;
				}
				return RawParseUtils.ParsePersonIdent(rawObject, i);
			}
		}
		return null;
	}

	private static byte[] Dearmor(byte[] data) {
		int start = RawParseUtils.Match(data, 0, SshSignatureConstants.ArmorHead);
		if (start > 0) {
			if (data[start] == '\r') {
				start++;
			}
			if (data[start] == '\n') {
				start++;
			}
		}
		int end = data.Length;
		if (end > start + 1 && data[end - 1] == '\n') {
			end--;
			if (end > start + 1 && data[end - 1] == '\r') {
				end--;
			}
		}
		end = end - SshSignatureConstants.ArmorEnd.Length;
		if (end >= 0 && end >= start && RawParseUtils.Match(data, end, SshSignatureConstants.ArmorEnd) >= 0) {
			// end is fine: on the first the character of the end marker
		}
		else {
			// No end marker.
			end = data.Length;
		}
		if (start < 0) {
			start = 0;
		}
		return Base64.Decode(data, start, end - start);
	}

	public virtual void Clear() {
		ISigningKeyDatabase database = ISigningKeyDatabase.GetInstance();
		if (database is ICachingSigningKeyDatabase caching) {
			caching.ClearCache();
		}
	}
}
