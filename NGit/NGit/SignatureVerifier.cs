/*
 * Copyright (C) 2021, 2024 Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * A {@code SignatureVerifier} can verify signatures on git commits and tags.
 *
 * @since 7.0
 */
public interface SignatureVerifier {
	/*
	 * Verifies a given signature for given data.
	 *
	 * @param repository
	 *            the {@link Repository} the data comes from.
	 * @param config
	 *            the {@link GpgConfig}
	 * @param data
	 *            the signature is for
	 * @param signatureData
	 *            the ASCII-armored signature
	 * @return a {@link SignatureVerification} describing the outcome
	 * @throws IOException
	 *             if the signature cannot be parsed
	 * @throws JGitInternalException
	 *             if signature verification fails
	 */
	SignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signatureData);

	/*
	 * Retrieves the name of this verifier. This should be a short string
	 * identifying the engine that verified the signature, like "gpg" if GPG is
	 * used, or "bc" for a BouncyCastle implementation.
	 *
	 * @return the name
	 */
	string Name { get; }

	/*
	 * A {@link SignatureVerifier} may cache public keys to speed up
	 * verifying signatures on multiple objects. This clears this cache, if any.
	 */
	void Clear();

	/*
	 * A {@code SignatureVerification} returns data about a (positively or
	 * negatively) verified signature.
	 *
	 * @param verifierName
	 *            the name of the verifier that created this verification result
	 * @param creationDate
	 *            date and time the signature was created
	 * @param signer
	 *            the signer as stored in the signature, or {@code null} if
	 *            unknown
	 * @param keyFingerprint
	 *            fingerprint of the public key, or {@code null} if unknown
	 * @param keyUser
	 *            user associated with the key, or {@code null} if unknown
	 * @param verified
	 *            whether the signature verification was successful
	 * @param expired
	 *            whether the public key used for this signature verification
	 *            was expired when the signature was created
	 * @param trustLevel
	 *            the trust level of the public key used to verify the signature
	 * @param message
	 *            human-readable message giving additional information about the
	 *            outcome of the verification, possibly {@code null}
	 */
	public sealed class SignatureVerification {
		internal readonly string verifierName;

		internal readonly Date creationDate;

		internal readonly string signer;

		internal readonly string keyFingerprint;

		internal readonly string keyUser;

		internal readonly bool verified;

		internal readonly bool expired;

		internal readonly SignatureVerifier.TrustLevel trustLevel;

		internal readonly string message;

		public SignatureVerification(string verifierName, Date creationDate, string signer, string keyFingerprint, string keyUser, bool verified, bool expired, SignatureVerifier.TrustLevel trustLevel, string message) {
			this.verifierName = verifierName;
			this.creationDate = creationDate;
			this.signer = signer;
			this.keyFingerprint = keyFingerprint;
			this.keyUser = keyUser;
			this.verified = verified;
			this.expired = expired;
			this.trustLevel = trustLevel;
			this.message = message;
		}

		/* @return verifierName */
		public string VerifierName() {
			return verifierName;
		}

		/* @return creationDate */
		public Date CreationDate() {
			return creationDate;
		}

		/* @return signer */
		public string Signer() {
			return signer;
		}

		/* @return keyFingerprint */
		public string KeyFingerprint() {
			return keyFingerprint;
		}

		/* @return keyUser */
		public string KeyUser() {
			return keyUser;
		}

		/* @return verified */
		public bool Verified() {
			return verified;
		}

		/* @return expired */
		public bool Expired() {
			return expired;
		}

		/* @return trustLevel */
		public SignatureVerifier.TrustLevel TrustLevel() {
			return trustLevel;
		}

		/* @return message */
		public string Message() {
			return message;
		}

		public override bool Equals(object o) {
			if (!(o is SignatureVerifier.SignatureVerification)) {
				return false;
			}
			SignatureVerifier.SignatureVerification other = (SignatureVerifier.SignatureVerification)o;
			return true && Objects.Equals(verifierName, other.verifierName) && Objects.Equals(creationDate, other.creationDate) && Objects.Equals(signer, other.signer) && Objects.Equals(keyFingerprint, other.keyFingerprint) && Objects.Equals(keyUser, other.keyUser) && Objects.Equals(verified, other.verified) && Objects.Equals(expired, other.expired) && Objects.Equals(trustLevel, other.trustLevel) && Objects.Equals(message, other.message);
		}

		public override int GetHashCode() {
			return Objects.Hash(verifierName, creationDate, signer, keyFingerprint, keyUser, verified, expired, trustLevel, message);
		}

		public override string ToString() {
			return "SignatureVerification[" + "verifierName=" + verifierName + ", creationDate=" + creationDate + ", signer=" + signer + ", keyFingerprint=" + keyFingerprint + ", keyUser=" + keyUser + ", verified=" + Strings.Of(verified) + ", expired=" + Strings.Of(expired) + ", trustLevel=" + trustLevel + ", message=" + message + "]";
		}
	}

	/*
	 * The owner's trust in a public key.
	 */
	public class TrustLevel : Sharpen.Enum {
		public static readonly TrustLevel UNKNOWN = (TrustLevel)new TrustLevel().Init("UNKNOWN", 0);

		public static readonly TrustLevel NEVER = (TrustLevel)new TrustLevel().Init("NEVER", 1);

		public static readonly TrustLevel MARGINAL = (TrustLevel)new TrustLevel().Init("MARGINAL", 2);

		public static readonly TrustLevel FULL = (TrustLevel)new TrustLevel().Init("FULL", 3);

		public static readonly TrustLevel ULTIMATE = (TrustLevel)new TrustLevel().Init("ULTIMATE", 4);

		private static readonly TrustLevel[] values_ = { UNKNOWN, NEVER, MARGINAL, FULL, ULTIMATE };

		public static TrustLevel[] Values() {
			return (TrustLevel[])values_.Clone();
		}

		public static TrustLevel ValueOf(string name) {
			return (TrustLevel)Sharpen.Enum.ValueOf(typeof(TrustLevel), name);
		}
	}
}
