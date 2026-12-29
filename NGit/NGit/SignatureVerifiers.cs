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
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTag = NGit.Revwalk.RevTag;

/*
 * Manages the available signers.
 *
 * @since 7.0
 */
public sealed class SignatureVerifiers {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(SignatureVerifiers));

	private static readonly byte[] PGP_PREFIX = Constants.GPG_SIGNATURE_PREFIX.GetBytes(StandardCharsets.US_ASCII);

	private static readonly byte[] X509_PREFIX = Constants.CMS_SIGNATURE_PREFIX.GetBytes(StandardCharsets.US_ASCII);

	private static readonly byte[] SSH_PREFIX = Constants.SSH_SIGNATURE_PREFIX.GetBytes(StandardCharsets.US_ASCII);

	private static readonly Map<GpgConfig.GpgFormat, SignatureVerifierFactory> FACTORIES = LoadSignatureVerifiers();

	private static readonly Map<GpgConfig.GpgFormat, SignatureVerifier> VERIFIERS = new ConcurrentHashMap<GpgConfig.GpgFormat, SignatureVerifier>();

	private static Map<GpgConfig.GpgFormat, SignatureVerifierFactory> LoadSignatureVerifiers() {
		Map<GpgConfig.GpgFormat, SignatureVerifierFactory> result = new EnumMap<GpgConfig.GpgFormat, SignatureVerifierFactory>(typeof(GpgConfig.GpgFormat));
		try {
			foreach (SignatureVerifierFactory factory in ServiceLoader.Load<SignatureVerifierFactory>(typeof(SignatureVerifierFactory))) {
				GpgConfig.GpgFormat format = factory.GetType();
				SignatureVerifierFactory existing = result.Get(format);
				if (existing != null) {
					LOG.Warn("{}", MessageFormat.Format(JGitText.Get().signatureServiceConflict, "SignatureVerifierFactory", format, ((object)existing).GetType().GetCanonicalName(), ((object)factory).GetType().GetCanonicalName()));
				}
				else {
					result.Put(format, factory);
				}
			}
		}
		catch (ServiceConfigurationError e) {
			LOG.Error(e.Message, e);
		}
		return result;
	}

	private SignatureVerifiers() {
		// No instantiation
	}

	/*
	 * Retrieves a {@link Signer} that can produce signatures of the given type
	 * {@code format}.
	 *
	 * @param format
	 *            {@link GpgConfig.GpgFormat} the signer must support
	 * @return a {@link Signer}, or {@code null} if none is available
	 */
	public static SignatureVerifier Get(GpgConfig.GpgFormat format) {
		return VERIFIERS.ComputeIfAbsent(format, new FunctionLambda<GpgConfig.GpgFormat, SignatureVerifier>((f) => {
			SignatureVerifierFactory factory = FACTORIES.Get(format);
			if (factory == null) {
				return null;
			}
			return factory.Create();
		}));
	}

	/*
	 * Sets a specific signature verifier to use for a specific signature type.
	 *
	 * @param format
	 *            signature type to set the {@code verifier} for
	 * @param verifier
	 *            the {@link SignatureVerifier} to use for signatures of type
	 *            {@code format}; if {@code null}, a default implementation, if
	 *            available, may be used.
	 */
	public static void Set(GpgConfig.GpgFormat format, SignatureVerifier verifier) {
		SignatureVerifier previous;
		if (verifier == null) {
			previous = VERIFIERS.Remove(format);
		}
		else {
			previous = VERIFIERS.Put(format, verifier);
		}
		if (previous != null) {
			previous.Clear();
		}
	}

	/*
	 * Verifies the signature on a signed commit or tag.
	 *
	 * @param repository
	 *            the {@link Repository} the object is from
	 * @param config
	 *            the {@link GpgConfig} to use
	 * @param object
	 *            to verify
	 * @return a {@link SignatureVerifier.SignatureVerification} describing the
	 *         outcome of the verification, or {@code null} if the object does
	 *         not have a signature of a known type
	 * @throws IOException
	 *             if an error occurs getting a public key
	 * @throws org.eclipse.jgit.api.errors.JGitInternalException
	 *             if signature verification fails
	 */
	public static SignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, RevObject @object) {
		if (@object is RevCommit) {
			RevCommit commit = (RevCommit)@object;
			byte[] signatureData = commit.GetRawGpgSignature();
			if (signatureData == null) {
				return null;
			}
			byte[] raw = commit.GetRawBuffer();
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
			byte[] signatureData = tag.GetRawGpgSignature();
			if (signatureData == null) {
				return null;
			}
			byte[] raw = tag.GetRawBuffer();
			// The signature is just tacked onto the end of the message, which
			// is last in the buffer.
			byte[] data = Arrays.CopyOfRange(raw, 0, raw.Length - signatureData.Length);
			return Verify(repository, config, data, signatureData);
		}
		return null;
	}

	/*
	 * Verifies a given signature for some give data.
	 *
	 * @param repository
	 *            the {@link Repository} the object is from
	 * @param config
	 *            the {@link GpgConfig} to use
	 * @param data
	 *            to verify the signature of
	 * @param signature
	 *            the given signature of the {@code data}
	 * @return a {@link SignatureVerifier.SignatureVerification} describing the
	 *         outcome of the verification, or {@code null} if the signature
	 *         type is unknown
	 * @throws IOException
	 *             if an error occurs getting a public key
	 * @throws org.eclipse.jgit.api.errors.JGitInternalException
	 *             if signature verification fails
	 */
	public static SignatureVerifier.SignatureVerification Verify(Repository repository, GpgConfig config, byte[] data, byte[] signature) {
		GpgConfig.GpgFormat format = GetFormat(signature);
		if (format == null) {
			return null;
		}
		SignatureVerifier verifier = Get(format);
		if (verifier == null) {
			return null;
		}
		return verifier.Verify(repository, config, data, signature);
	}

	/*
	 * Determines the type of a given signature.
	 *
	 * @param signature
	 *            to get the type of
	 * @return the signature type, or {@code null} if unknown
	 */
	public static GpgConfig.GpgFormat GetFormat(byte[] signature) {
		if (RawParseUtils.Match(signature, 0, PGP_PREFIX) > 0) {
			return GpgConfig.GpgFormat.OPENPGP;
		}
		if (RawParseUtils.Match(signature, 0, X509_PREFIX) > 0) {
			return GpgConfig.GpgFormat.X509;
		}
		if (RawParseUtils.Match(signature, 0, SSH_PREFIX) > 0) {
			return GpgConfig.GpgFormat.SSH;
		}
		return null;
	}
}
