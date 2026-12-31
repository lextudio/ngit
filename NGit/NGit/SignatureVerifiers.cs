/*
 * Copyright (C) 2024 Thomas Wolf <twolf@apache.org> and others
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
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;

/// <summary>Manages the available signers.</summary>
public sealed class SignatureVerifiers {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SignatureVerifiers));

	[Sharpen.JavaName("PGP_PREFIX")] private static readonly byte[] PgpPrefix = Constants.GpgSignaturePrefix.GetBytes(StandardCharsets.US_ASCII);

	[Sharpen.JavaName("X509_PREFIX")] private static readonly byte[] X509Prefix = Constants.CmsSignaturePrefix.GetBytes(StandardCharsets.US_ASCII);

	[Sharpen.JavaName("SSH_PREFIX")] private static readonly byte[] SshPrefix = Constants.SshSignaturePrefix.GetBytes(StandardCharsets.US_ASCII);

	[Sharpen.JavaName("FACTORIES")] private static readonly Map<GpgConfig.GpgFormat, ISignatureVerifierFactory> Factories = LoadSignatureVerifiers();

	[Sharpen.JavaName("VERIFIERS")] private static readonly Map<GpgConfig.GpgFormat, ISignatureVerifier> Verifiers = new ConcurrentHashMap<GpgConfig.GpgFormat, ISignatureVerifier>();

	private static Map<GpgConfig.GpgFormat, ISignatureVerifierFactory> LoadSignatureVerifiers() {
		Map<GpgConfig.GpgFormat, ISignatureVerifierFactory> result = new EnumMap<GpgConfig.GpgFormat, ISignatureVerifierFactory>(typeof(GpgConfig.GpgFormat));
		try {
			foreach (ISignatureVerifierFactory factory in ServiceLoader.Load<ISignatureVerifierFactory>(typeof(ISignatureVerifierFactory))) {
				GpgConfig.GpgFormat format = factory.Type;
				ISignatureVerifierFactory existing = result.Get(format);
				if (existing != null) {
					Log.Warn("{}", MessageFormat.Format(JGitText.Get().signatureServiceConflict, "SignatureVerifierFactory", format, ((object)existing).GetType().GetCanonicalName(), ((object)factory).GetType().GetCanonicalName()));
				}
				else {
					result.Put(format, factory);
				}
			}
		}
		catch (ServiceConfigurationError e) {
			Log.Error(e.Message, e);
		}
		return result;
	}

	private SignatureVerifiers() {
		// No instantiation
	}

	/// <summary>
	/// Retrieves a <see cref="ISigner"/> that can produce signatures of the given type
	/// <c>format</c>.
	/// </summary>
	/// <param name="format"><see cref="GpgConfig.GpgFormat"/> the signer must support</param>
	/// <returns>a <see cref="ISigner"/>, or <c>null</c> if none is available</returns>
	public static ISignatureVerifier Get(GpgConfig.GpgFormat format) {
		return Verifiers.ComputeIfAbsent(format, new FunctionLambda<GpgConfig.GpgFormat, ISignatureVerifier>((f) => {
			ISignatureVerifierFactory factory = Factories.Get(format);
			if (factory == null) {
				return null;
			}
			return factory.Create();
		}));
	}

	/// <summary>Sets a specific signature verifier to use for a specific signature type.</summary>
	/// <param name="format">signature type to set the <c>verifier</c> for</param>
	/// <param name="verifier">
	/// the <see cref="ISignatureVerifier"/> to use for signatures of type
	///            <c>format</c>; if <c>null</c>, a default implementation, if
	///            available, may be used.
	/// </param>
	public static void Set(GpgConfig.GpgFormat format, ISignatureVerifier verifier) {
		ISignatureVerifier previous;
		if (verifier == null) {
			previous = Verifiers.Remove(format);
		}
		else {
			previous = Verifiers.Put(format, verifier);
		}
		if (previous != null) {
			previous.Clear();
		}
	}

	/// <summary>Verifies the signature on a signed commit or tag.</summary>
	/// <param name="repository">the <see cref="Repository"/> the object is from</param>
	/// <param name="config">the <see cref="GpgConfig"/> to use</param>
	/// <param name="object">to verify</param>
	/// <returns>
	/// a <see cref="ISignatureVerifier.SignatureVerification"/> describing the
	///         outcome of the verification, or <c>null</c> if the object does
	///         not have a signature of a known type
	/// </returns>
	/// <exception cref="System.IO.IOException">if an error occurs getting a public key</exception>
	/// <exception cref="JGitInternalException">if signature verification fails</exception>
	public static ISignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, RevObject @object) {
		if (@object is RevCommit) {
			RevCommit commit = (RevCommit)@object;
			byte[] signatureData = commit.RawGpgSignature;
			if (signatureData == null) {
				return null;
			}
			byte[] raw = commit.RawBuffer;
			// Now remove the GPG signature
			byte[] header = new byte[] { unchecked((byte)('g')), unchecked((byte)('p')), unchecked((byte)('g')), unchecked((byte)('s')), unchecked((byte)('i')), unchecked((byte)('g')) };
			int start = RawParseUtils.HeaderStart(header, raw, 0);
			if (start < 0) {
				return null;
			}
			int end = RawParseUtils.NextLfSkippingSplitLines(raw, start);
			// start is at the beginning of the header's content
			start -= header.Length + 1;
			// end is on the terminating LF; we need to skip that, too
			if (end < raw.Length) {
				end++;
			}
			byte[] data = new byte[raw.Length - (end - start)];
			JavaSystem.Arraycopy(raw, 0, data, 0, start);
			JavaSystem.Arraycopy(raw, end, data, start, raw.Length - end);
			return Verify(repository, config, data, signatureData);
		}
		else if (@object is RevTag) {
			RevTag tag = (RevTag)@object;
			byte[] signatureData = tag.RawGpgSignature;
			if (signatureData == null) {
				return null;
			}
			byte[] raw = tag.RawBuffer;
			// The signature is just tacked onto the end of the message, which
			// is last in the buffer.
			byte[] data = Arrays.CopyOfRange(raw, 0, raw.Length - signatureData.Length);
			return Verify(repository, config, data, signatureData);
		}
		return null;
	}

	/// <summary>Verifies a given signature for some give data.</summary>
	/// <param name="repository">the <see cref="Repository"/> the object is from</param>
	/// <param name="config">the <see cref="GpgConfig"/> to use</param>
	/// <param name="data">to verify the signature of</param>
	/// <param name="signature">the given signature of the <c>data</c></param>
	/// <returns>
	/// a <see cref="ISignatureVerifier.SignatureVerification"/> describing the
	///         outcome of the verification, or <c>null</c> if the signature
	///         type is unknown
	/// </returns>
	/// <exception cref="System.IO.IOException">if an error occurs getting a public key</exception>
	/// <exception cref="JGitInternalException">if signature verification fails</exception>
	public static ISignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signature) {
		GpgConfig.GpgFormat format = GetFormat(signature);
		if (format == null) {
			return null;
		}
		ISignatureVerifier verifier = Get(format);
		if (verifier == null) {
			return null;
		}
		return verifier.Verify(repository, config, data, signature);
	}

	/// <summary>Determines the type of a given signature.</summary>
	/// <param name="signature">to get the type of</param>
	/// <returns>the signature type, or <c>null</c> if unknown</returns>
	public static GpgConfig.GpgFormat GetFormat(byte[] signature) {
		if (RawParseUtils.Match(signature, 0, PgpPrefix) > 0) {
			return GpgConfig.GpgFormat.Openpgp;
		}
		if (RawParseUtils.Match(signature, 0, X509Prefix) > 0) {
			return GpgConfig.GpgFormat.X509;
		}
		if (RawParseUtils.Match(signature, 0, SshPrefix) > 0) {
			return GpgConfig.GpgFormat.Ssh;
		}
		return null;
	}
}
