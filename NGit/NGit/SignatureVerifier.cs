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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;

/// <summary>A <c>SignatureVerifier</c> can verify signatures on git commits and tags.</summary>
[Sharpen.JavaName("SignatureVerifier")]
public interface ISignatureVerifier {
	/// <summary>Verifies a given signature for given data.</summary>
	/// <param name="repository">the <see cref="Repository"/> the data comes from.</param>
	/// <param name="config">the <see cref="GpgConfig"/></param>
	/// <param name="data">the signature is for</param>
	/// <param name="signatureData">the ASCII-armored signature</param>
	/// <returns>a <see cref="ISignatureVerifier.SignatureVerification"/> describing the outcome</returns>
	/// <exception cref="System.IO.IOException">if the signature cannot be parsed</exception>
	/// <exception cref="JGitInternalException">if signature verification fails</exception>
	ISignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signatureData);

	/// <summary>
	/// Retrieves the name of this verifier. This should be a short string
	/// identifying the engine that verified the signature, like "gpg" if GPG is
	/// used, or "bc" for a BouncyCastle implementation.
	/// </summary>
	/// <value>the name</value>
	string Name { get; }

	/// <summary>
	/// A <see cref="ISignatureVerifier"/> may cache public keys to speed up
	/// verifying signatures on multiple objects. This clears this cache, if any.
	/// </summary>
	void Clear();

	/// <summary>
	/// A <c>SignatureVerification</c> returns data about a (positively or
	/// negatively) verified signature.
	/// </summary>
	public sealed class SignatureVerification {
		internal readonly string verifierName;

		internal readonly Date creationDate;

		internal readonly string signer;

		internal readonly string keyFingerprint;

		internal readonly string keyUser;

		internal readonly bool verified;

		internal readonly bool expired;

		internal readonly ISignatureVerifier.TrustLevel trustLevel;

		internal readonly string message;

		public SignatureVerification(string verifierName, Date creationDate, string signer, string keyFingerprint, string keyUser, bool verified, bool expired, ISignatureVerifier.TrustLevel trustLevel, string message) {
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

		/// <returns>verifierName</returns>
		public string VerifierName() {
			return verifierName;
		}

		/// <returns>creationDate</returns>
		public Date CreationDate() {
			return creationDate;
		}

		/// <returns>signer</returns>
		public string Signer() {
			return signer;
		}

		/// <returns>keyFingerprint</returns>
		public string KeyFingerprint() {
			return keyFingerprint;
		}

		/// <returns>keyUser</returns>
		public string KeyUser() {
			return keyUser;
		}

		/// <returns>verified</returns>
		public bool Verified() {
			return verified;
		}

		/// <returns>expired</returns>
		public bool Expired() {
			return expired;
		}

		/// <returns>trustLevel</returns>
		public ISignatureVerifier.TrustLevel TrustLevel() {
			return trustLevel;
		}

		/// <returns>message</returns>
		public string Message() {
			return message;
		}

		public override bool Equals(object o) {
			if (!(o is ISignatureVerifier.SignatureVerification)) {
				return false;
			}
			ISignatureVerifier.SignatureVerification other = (ISignatureVerifier.SignatureVerification)o;
			return true && Objects.Equals(verifierName, other.verifierName) && Objects.Equals(creationDate, other.creationDate) && Objects.Equals(signer, other.signer) && Objects.Equals(keyFingerprint, other.keyFingerprint) && Objects.Equals(keyUser, other.keyUser) && Objects.Equals(verified, other.verified) && Objects.Equals(expired, other.expired) && Objects.Equals(trustLevel, other.trustLevel) && Objects.Equals(message, other.message);
		}

		public override int GetHashCode() {
			return Objects.Hash(verifierName, creationDate, signer, keyFingerprint, keyUser, verified, expired, trustLevel, message);
		}

		public override string ToString() {
			return "SignatureVerification[" + "verifierName=" + verifierName + ", creationDate=" + creationDate + ", signer=" + signer + ", keyFingerprint=" + keyFingerprint + ", keyUser=" + keyUser + ", verified=" + Strings.Of(verified) + ", expired=" + Strings.Of(expired) + ", trustLevel=" + trustLevel + ", message=" + message + "]";
		}
	}

	/// <summary>The owner's trust in a public key.</summary>
	public class TrustLevel : Sharpen.Enum {
		[Sharpen.JavaName("UNKNOWN")] public static readonly TrustLevel Unknown = (TrustLevel)new TrustLevel().Init("UNKNOWN", 0);

		[Sharpen.JavaName("NEVER")] public static readonly TrustLevel Never = (TrustLevel)new TrustLevel().Init("NEVER", 1);

		[Sharpen.JavaName("MARGINAL")] public static readonly TrustLevel Marginal = (TrustLevel)new TrustLevel().Init("MARGINAL", 2);

		[Sharpen.JavaName("FULL")] public static readonly TrustLevel Full = (TrustLevel)new TrustLevel().Init("FULL", 3);

		[Sharpen.JavaName("ULTIMATE")] public static readonly TrustLevel Ultimate = (TrustLevel)new TrustLevel().Init("ULTIMATE", 4);

		private static readonly TrustLevel[] values_ = { Unknown, Never, Marginal, Full, Ultimate };

		public static TrustLevel[] Values() {
			return (TrustLevel[])values_.Clone();
		}

		public static TrustLevel ValueOf(string name) {
			return (TrustLevel)Sharpen.Enum.ValueOf(typeof(TrustLevel), name);
		}
	}
}
