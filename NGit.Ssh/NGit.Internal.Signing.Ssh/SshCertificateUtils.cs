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
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using OpenSshCertificate = SshdSharp.Common.Config.Keys.OpenSshCertificate;
using Signature = SshdSharp.Common.Signature.Signature;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/*
 * Utility methods for working with OpenSSH certificates.
 */
internal sealed class SshCertificateUtils {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(SshCertificateUtils));

	/*
	 * Verifies a certificate: checks that it is a user certificate and has a
	 * valid signature, and if a time is given, that the certificate is valid at
	 * that time.
	 *
	 * @param certificate
	 *            {@link OpenSshCertificate} to verify
	 * @param signatureTime
	 *            {@link Instant} to check whether the certificate is valid at
	 *            that time; maybe {@code null}, in which case the valid-time
	 *            check is skipped.
	 * @return {@code null} if the certificate is valid; otherwise a descriptive
	 *         message
	 */
	internal static string Verify(OpenSshCertificate certificate, Instant signatureTime) {
		if (!OpenSshCertificate.Type.USER.Equals(certificate.GetType())) {
			return MessageFormat.Format(SshdText.Get().signNotUserCertificate, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()));
		}
		string message = VerifySignature(certificate);
		if (message == null && signatureTime != null) {
			message = CheckExpiration(certificate, signatureTime);
		}
		return message;
	}

	/*
	 * Verifies the signature on a certificate.
	 *
	 * @param certificate
	 *            {@link OpenSshCertificate} to verify
	 * @return {@code null} if the signature is valid; otherwise a descriptive
	 *         message
	 */
	internal static string VerifySignature(OpenSshCertificate certificate) {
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
		PublicKey caKey = certificate.GetCaPubKey();
		PublicKey certifiedKey = certificate.GetCertPubKey();
		if (caKey == null || caKey is OpenSshCertificate || certifiedKey == null || certifiedKey is OpenSshCertificate) {
			return SshdText.Get().signCertificateInvalid;
		}
		// Verify that key type and algorithm match
		string keyType = KeyUtils.GetKeyType(caKey);
		string certAlgorithm = certificate.GetSignatureAlgorithm();
		if (!KeyUtils.GetCanonicalKeyType(keyType).Equals(KeyUtils.GetCanonicalKeyType(certAlgorithm))) {
			return MessageFormat.Format(SshdText.Get().signCertAlgorithmMismatch, keyType, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()), certAlgorithm);
		}
		BuiltinSignatures factory = BuiltinSignatures.FromFactoryName(certAlgorithm);
		if (factory == null || !factory.IsSupported()) {
			return MessageFormat.Format(SshdText.Get().signCertAlgorithmUnknown, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()), certAlgorithm);
		}
		Signature signer = factory.Create();
		try {
			signer.InitVerifier(null, caKey);
			signer.Update(null, certificate.GetMessage());
			if (signer.Verify(null, certificate.GetRawSignature())) {
				return null;
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			LOG.Warn("{}", SshdText.Get().signLogFailure, e);
			//$NON-NLS-1$
			return SshdText.Get().signSeeLog;
		}
		return MessageFormat.Format(SshdText.Get().signCertificateInvalid, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()));
	}

	/*
	 * Checks whether a certificate is valid at a given time.
	 *
	 * @param certificate
	 *            {@link OpenSshCertificate} to check
	 * @param signatureTime
	 *            {@link Instant} to check
	 * @return {@code null} if the certificate is valid at the given instant;
	 *         otherwise a descriptive message
	 */
	internal static string CheckExpiration(OpenSshCertificate certificate, Instant signatureTime) {
		long instant = signatureTime.GetEpochSecond();
		if (Long.CompareUnsigned(instant, certificate.GetValidAfter()) < 0) {
			return MessageFormat.Format(SshdText.Get().signCertificateTooEarly, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()));
		}
		else if (Long.CompareUnsigned(instant, certificate.GetValidBefore()) > 0) {
			return MessageFormat.Format(SshdText.Get().signCertificateExpired, KeyUtils.GetFingerPrint(certificate.GetCaPubKey()));
		}
		return null;
	}
}
