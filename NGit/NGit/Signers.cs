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

/*
 * Manages the available signers.
 *
 * @since 7.0
 */
public sealed class Signers {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(Signers));

	private static readonly Map<GpgConfig.GpgFormat, SignerFactory> SIGNER_FACTORIES = LoadSigners();

	private static readonly Map<GpgConfig.GpgFormat, Signer> SIGNERS = new ConcurrentHashMap<GpgConfig.GpgFormat, Signer>();

	private static Map<GpgConfig.GpgFormat, SignerFactory> LoadSigners() {
		Map<GpgConfig.GpgFormat, SignerFactory> result = new EnumMap<GpgConfig.GpgFormat, SignerFactory>(typeof(GpgConfig.GpgFormat));
		try {
			foreach (SignerFactory factory in ServiceLoader.Load<SignerFactory>(typeof(SignerFactory))) {
				GpgConfig.GpgFormat format = factory.GetType();
				SignerFactory existing = result.Get(format);
				if (existing != null) {
					LOG.Warn("{}", MessageFormat.Format(JGitText.Get().signatureServiceConflict, "SignerFactory", format, ((object)existing).GetType().GetCanonicalName(), ((object)factory).GetType().GetCanonicalName()));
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

	private Signers() {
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
	public static Signer Get(GpgConfig.GpgFormat format) {
		return SIGNERS.ComputeIfAbsent(format, new FunctionLambda<GpgConfig.GpgFormat, Signer>((f) => {
			SignerFactory factory = SIGNER_FACTORIES.Get(format);
			if (factory == null) {
				return null;
			}
			return factory.Create();
		}));
	}

	/*
	 * Sets a specific signer to use for a specific signature type.
	 *
	 * @param format
	 *            signature type to set the {@code signer} for
	 * @param signer
	 *            the {@link Signer} to use for signatures of type
	 *            {@code format}; if {@code null}, a default implementation, if
	 *            available, may be used.
	 */
	public static void Set(GpgConfig.GpgFormat format, Signer signer) {
		if (signer == null) {
			SIGNERS.Remove(format);
		}
		else {
			SIGNERS.Put(format, signer);
		}
	}
}
