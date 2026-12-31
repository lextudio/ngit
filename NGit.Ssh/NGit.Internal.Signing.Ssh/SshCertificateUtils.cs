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
using BuiltinSignatures = SshdSharp.Common.Signature.BuiltinSignatures;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using ISignature = SshdSharp.Common.Signature.ISignature;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>Utility methods for working with OpenSSH certificates.</summary>
internal sealed class SshCertificateUtils {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshCertificateUtils));

	/// <summary>
	/// Verifies a certificate: checks that it is a user certificate and has a
	/// valid signature, and if a time is given, that the certificate is valid at
	/// that time.
	/// </summary>
	/// <param name="certificate"><see cref="IOpenSshCertificate"/> to verify</param>
	/// <param name="signatureTime">
	/// <c>Instant</c> to check whether the certificate is valid at
	///            that time; maybe <c>null</c>, in which case the valid-time
	///            check is skipped.
	/// </param>
	/// <returns>
	/// <c>null</c> if the certificate is valid; otherwise a descriptive
	///         message
	/// </returns>
	internal static string Verify(IOpenSshCertificate certificate, Instant signatureTime) {
		if (!IOpenSshCertificate.Type.User.Equals(certificate.GetType())) {
			return MessageFormat.Format(SshdText.Get().signNotUserCertificate, KeyUtils.GetFingerPrint(certificate.CaPubKey));
		}
		string message = VerifySignature(certificate);
		if (message == null && signatureTime != null) {
			message = CheckExpiration(certificate, signatureTime);
		}
		return message;
	}

	/// <summary>Verifies the signature on a certificate.</summary>
	/// <param name="certificate"><see cref="IOpenSshCertificate"/> to verify</param>
	/// <returns>
	/// <c>null</c> if the signature is valid; otherwise a descriptive
	///         message
	/// </returns>
	internal static string VerifySignature(IOpenSshCertificate certificate) {
		// Verify the signature on the certificate.
		//
		// Note that OpenSSH certificates do not support chaining.
		//
		// ssh-keygen refuses to create a certificate for a certificate, so the
		// certified key cannot be another OpenSshCertificate. Additionally,
		// when creating a certificate ssh-keygen loads the CA private key to
		// make the signature and reconstructs the public key that it stores in
		// the certificate from that, so the CA public key also cannot be an
		// OpenSshCertificate.
		PublicKey caKey = certificate.CaPubKey;
		PublicKey certifiedKey = certificate.CertPubKey;
		if (caKey == null || caKey is IOpenSshCertificate || certifiedKey == null || certifiedKey is IOpenSshCertificate) {
			return SshdText.Get().signCertificateInvalid;
		}
		// Verify that key type and algorithm match
		string keyType = KeyUtils.GetKeyType(caKey);
		string certAlgorithm = certificate.SignatureAlgorithm;
		if (!KeyUtils.GetCanonicalKeyType(keyType).Equals(KeyUtils.GetCanonicalKeyType(certAlgorithm))) {
			return MessageFormat.Format(SshdText.Get().signCertAlgorithmMismatch, keyType, KeyUtils.GetFingerPrint(certificate.CaPubKey), certAlgorithm);
		}
		BuiltinSignatures factory = BuiltinSignatures.FromFactoryName(certAlgorithm);
		if (factory == null || !factory.IsSupported) {
			return MessageFormat.Format(SshdText.Get().signCertAlgorithmUnknown, KeyUtils.GetFingerPrint(certificate.CaPubKey), certAlgorithm);
		}
		ISignature signer = factory.Create();
		try {
			signer.InitVerifier(null, caKey);
			signer.Update(null, certificate.Message);
			if (signer.Verify(null, certificate.RawSignature)) {
				return null;
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			Log.Warn("{}", SshdText.Get().signLogFailure, e);
			//$NON-NLS-1$
			return SshdText.Get().signSeeLog;
		}
		return MessageFormat.Format(SshdText.Get().signCertificateInvalid, KeyUtils.GetFingerPrint(certificate.CaPubKey));
	}

	/// <summary>Checks whether a certificate is valid at a given time.</summary>
	/// <param name="certificate"><see cref="IOpenSshCertificate"/> to check</param>
	/// <param name="signatureTime"><c>Instant</c> to check</param>
	/// <returns>
	/// <c>null</c> if the certificate is valid at the given instant;
	///         otherwise a descriptive message
	/// </returns>
	internal static string CheckExpiration(IOpenSshCertificate certificate, Instant signatureTime) {
		long instant = signatureTime.GetEpochSecond();
		if (Long.CompareUnsigned(instant, certificate.ValidAfter) < 0) {
			return MessageFormat.Format(SshdText.Get().signCertificateTooEarly, KeyUtils.GetFingerPrint(certificate.CaPubKey));
		}
		else if (Long.CompareUnsigned(instant, certificate.ValidBefore) > 0) {
			return MessageFormat.Format(SshdText.Get().signCertificateExpired, KeyUtils.GetFingerPrint(certificate.CaPubKey));
		}
		return null;
	}
}
