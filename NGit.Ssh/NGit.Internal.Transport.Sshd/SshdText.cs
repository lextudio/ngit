/*
 * Copyright (C) 2018, 2025 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd;

using Sharpen;
using NLS = NGit.Nls.NLS;
using TranslationBundle = NGit.Nls.TranslationBundle;

/*
 * Externalized text messages for localization.
 */
public sealed class SshdText : TranslationBundle {
	/*
	 * Get an instance of this translation bundle.
	 *
	 * @return an instance of this translation bundle
	 */
	public static SshdText Get() {
		return NLS.GetBundleFor<SshdText>(typeof(SshdText));
	}

	// @formatter:off
	/**/
	public string authenticationCanceled;

	/**/
	public string authenticationOnClosedSession;

	/**/
	public string authGssApiAttempt;

	/**/
	public string authGssApiExhausted;

	/**/
	public string authGssApiFailure;

	/**/
	public string authGssApiNotTried;

	/**/
	public string authGssApiPartialSuccess;

	/**/
	public string authPasswordAttempt;

	/**/
	public string authPasswordChangeAttempt;

	/**/
	public string authPasswordExhausted;

	/**/
	public string authPasswordFailure;

	/**/
	public string authPasswordNotTried;

	/**/
	public string authPasswordPartialSuccess;

	/**/
	public string authPubkeyAttempt;

	/**/
	public string authPubkeyAttemptAgent;

	/**/
	public string authPubkeyExhausted;

	/**/
	public string authPubkeyFailure;

	/**/
	public string authPubkeyNoKeys;

	/**/
	public string authPubkeyPartialSuccess;

	/**/
	public string closeListenerFailed;

	/**/
	public string cannotReadPublicKey;

	/**/
	public string configInvalidPath;

	/**/
	public string configInvalidPattern;

	/**/
	public string configInvalidPositive;

	/**/
	public string configInvalidProxyJump;

	/**/
	public string configNoKnownAlgorithms;

	/**/
	public string configProxyJumpNotSsh;

	/**/
	public string configProxyJumpWithPath;

	/**/
	public string configUnknownAlgorithm;

	/**/
	public string ftpCloseFailed;

	/**/
	public string gssapiFailure;

	/**/
	public string gssapiInitFailure;

	/**/
	public string gssapiUnexpectedMechanism;

	/**/
	public string gssapiUnexpectedMessage;

	/**/
	public string identityFileCannotDecrypt;

	/**/
	public string identityFileNoKey;

	/**/
	public string identityFileMultipleKeys;

	/**/
	public string identityFileNotFound;

	/**/
	public string identityFileUnsupportedFormat;

	/**/
	public string invalidSignatureAlgorithm;

	/**/
	public string kexServerKeyInvalid;

	/**/
	public string keyEncryptedMsg;

	/**/
	public string keyEncryptedPrompt;

	/**/
	public string keyEncryptedRetry;

	/**/
	public string keyLoadFailed;

	/**/
	public string knownHostsCouldNotUpdate;

	/**/
	public string knownHostsFileLockedUpdate;

	/**/
	public string knownHostsFileReadFailed;

	/**/
	public string knownHostsInvalidLine;

	/**/
	public string knownHostsInvalidPath;

	/**/
	public string knownHostsKeyFingerprints;

	/**/
	public string knownHostsModifiedKeyAcceptPrompt;

	/**/
	public string knownHostsModifiedKeyDenyMsg;

	/**/
	public string knownHostsModifiedKeyStorePrompt;

	/**/
	public string knownHostsModifiedKeyWarning;

	/**/
	public string knownHostsRevokedCertificateMsg;

	/**/
	public string knownHostsRevokedKeyMsg;

	/**/
	public string knownHostsUnknownKeyMsg;

	/**/
	public string knownHostsUnknownKeyPrompt;

	/**/
	public string knownHostsUnknownKeyType;

	/**/
	public string knownHostsUserAskCreationMsg;

	/**/
	public string knownHostsUserAskCreationPrompt;

	/**/
	public string loginDenied;

	/**/
	public string noExplicitKeys;

	/**/
	public string passwordPrompt;

	/**/
	public string pkcs11Error;

	/**/
	public string pkcs11FailedInstantiation;

	/**/
	public string pkcs11GeneralMessage;

	/**/
	public string pkcs11NoKeys;

	/**/
	public string pkcs11NonExisting;

	/**/
	public string pkcs11NotAbsolute;

	/**/
	public string pkcs11Unsupported;

	/**/
	public string pkcs11Warning;

	/**/
	public string proxyCannotAuthenticate;

	/**/
	public string proxyHttpFailure;

	/**/
	public string proxyHttpHeadersTooLong;

	/**/
	public string proxyHttpInvalidUserName;

	/**/
	public string proxyHttpMessageTooLong;

	/**/
	public string proxyHttpUnexpectedReply;

	/**/
	public string proxyHttpUnspecifiedFailureReason;

	/**/
	public string proxyJumpAbort;

	/**/
	public string proxyPasswordPrompt;

	/**/
	public string proxySocksAuthenticationFailed;

	/**/
	public string proxySocksFailureForbidden;

	/**/
	public string proxySocksFailureGeneral;

	/**/
	public string proxySocksFailureHostUnreachable;

	/**/
	public string proxySocksFailureNetworkUnreachable;

	/**/
	public string proxySocksFailureRefused;

	/**/
	public string proxySocksFailureTTL;

	/**/
	public string proxySocksFailureUnspecified;

	/**/
	public string proxySocksFailureUnsupportedAddress;

	/**/
	public string proxySocksFailureUnsupportedCommand;

	/**/
	public string proxySocksGssApiFailure;

	/**/
	public string proxySocksGssApiMessageTooShort;

	/**/
	public string proxySocksGssApiUnknownMessage;

	/**/
	public string proxySocksGssApiVersionMismatch;

	/**/
	public string proxySocksNoRemoteHostName;

	/**/
	public string proxySocksPasswordTooLong;

	/**/
	public string proxySocksUnexpectedMessage;

	/**/
	public string proxySocksUnexpectedVersion;

	/**/
	public string proxySocksUsernameTooLong;

	/**/
	public string pubkeyAuthAddKeyToAgentError;

	/**/
	public string pubkeyAuthAddKeyToAgentQuestion;

	/**/
	public string pubkeyAuthWrongCommand;

	/**/
	public string pubkeyAuthWrongKey;

	/**/
	public string pubkeyAuthWrongSignatureAlgorithm;

	/**/
	public string serverIdNotReceived;

	/**/
	public string serverIdTooLong;

	/**/
	public string serverIdWithNul;

	/**/
	public string sessionCloseFailed;

	/**/
	public string sessionWithoutUsername;

	/**/
	public string sshAgentEdDSAFormatError;

	/**/
	public string sshAgentPayloadLengthError;

	/**/
	public string sshAgentReplyLengthError;

	/**/
	public string sshAgentReplyUnexpected;

	/**/
	public string sshAgentShortReadBuffer;

	/**/
	public string sshAgentUnknownKey;

	/**/
	public string sshAgentWrongKeyLength;

	/**/
	public string sshAgentWrongNumberOfKeys;

	/**/
	public string sshClosingDown;

	/**/
	public string sshCommandTimeout;

	/**/
	public string sshProcessStillRunning;

	/**/
	public string sshProxySessionCloseFailed;

	/**/
	public string signAllowedSignersCertAuthorityError;

	/**/
	public string signAllowedSignersEmptyIdentity;

	/**/
	public string signAllowedSignersEmptyNamespaces;

	/**/
	public string signAllowedSignersFormatError;

	/**/
	public string signAllowedSignersInvalidDate;

	/**/
	public string signAllowedSignersLineFormat;

	/**/
	public string signAllowedSignersMultiple;

	/**/
	public string signAllowedSignersNoIdentities;

	/**/
	public string signAllowedSignersPublicKeyParsing;

	/**/
	public string signAllowedSignersUnterminatedQuote;

	/**/
	public string signCertAlgorithmMismatch;

	/**/
	public string signCertAlgorithmUnknown;

	/**/
	public string signCertificateExpired;

	/**/
	public string signCertificateInvalid;

	/**/
	public string signCertificateNotForName;

	/**/
	public string signCertificateRevoked;

	/**/
	public string signCertificateTooEarly;

	/**/
	public string signCertificateWithoutPrincipals;

	/**/
	public string signDefaultKeyEmpty;

	/**/
	public string signDefaultKeyFailed;

	/**/
	public string signDefaultKeyInterrupted;

	/**/
	public string signGarbageAtEnd;

	/**/
	public string signInvalidAlgorithm;

	/**/
	public string signInvalidKeyDSA;

	/**/
	public string signInvalidMagic;

	/**/
	public string signInvalidNamespace;

	/**/
	public string signInvalidSignature;

	/**/
	public string signInvalidVersion;

	/**/
	public string signKeyExpired;

	/**/
	public string signKeyRevoked;

	/**/
	public string signKeyTooEarly;

	/**/
	public string signKrlBlobLeftover;

	/**/
	public string signKrlBlobLengthInvalid;

	/**/
	public string signKrlBlobLengthInvalidExpected;

	/**/
	public string signKrlCaKeyLengthInvalid;

	/**/
	public string signKrlCertificateLeftover;

	/**/
	public string signKrlCertificateSubsectionLeftover;

	/**/
	public string signKrlCertificateSubsectionLength;

	/**/
	public string signKrlEmptyRange;

	/**/
	public string signKrlInvalidBitSetLength;

	/**/
	public string signKrlInvalidKeyIdLength;

	/**/
	public string signKrlInvalidMagic;

	/**/
	public string signKrlInvalidReservedLength;

	/**/
	public string signKrlInvalidVersion;

	/**/
	public string signKrlNoCertificateSubsection;

	/**/
	public string signKrlSerialZero;

	/**/
	public string signKrlShortRange;

	/**/
	public string signKrlUnknownSection;

	/**/
	public string signKrlUnknownSubsection;

	/**/
	public string signLogFailure;

	/**/
	public string signMismatchedSignatureAlgorithm;

	/**/
	public string signNoAgent;

	/**/
	public string signNoPrincipalMatched;

	/**/
	public string signNoPublicKey;

	/**/
	public string signNoSigningKey;

	/**/
	public string signNotUserCertificate;

	/**/
	public string signPublicKeyError;

	/**/
	public string signSeeLog;

	/**/
	public string signSignatureError;

	/**/
	public string signStderr;

	/**/
	public string signTooManyPrivateKeys;

	/**/
	public string signUnknownHashAlgorithm;

	/**/
	public string signUnknownSignatureAlgorithm;

	/**/
	public string signWrongNamespace;

	/**/
	public string unknownProxyProtocol;
}
