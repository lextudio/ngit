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

/// <summary>Manages the available signers.</summary>
public sealed class Signers {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(Signers));

	[Sharpen.JavaName("SIGNER_FACTORIES")] private static readonly Map<GpgConfig.GpgFormat, SignerFactory> SignerFactories = LoadSigners();

	private static readonly Map<GpgConfig.GpgFormat, Signer> SIGNERS = new ConcurrentHashMap<GpgConfig.GpgFormat, Signer>();

	private static Map<GpgConfig.GpgFormat, SignerFactory> LoadSigners() {
		Map<GpgConfig.GpgFormat, SignerFactory> result = new EnumMap<GpgConfig.GpgFormat, SignerFactory>(typeof(GpgConfig.GpgFormat));
		try {
			foreach (SignerFactory factory in ServiceLoader.Load<SignerFactory>(typeof(SignerFactory))) {
				GpgConfig.GpgFormat format = factory.Type;
				SignerFactory existing = result.Get(format);
				if (existing != null) {
					Log.Warn("{}", MessageFormat.Format(JGitText.Get().signatureServiceConflict, "SignerFactory", format, ((object)existing).GetType().GetCanonicalName(), ((object)factory).GetType().GetCanonicalName()));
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

	private Signers() {
		// No instantiation
	}

	/// <summary>
	/// Retrieves a <see cref="Signer"/> that can produce signatures of the given type
	/// <c>format</c>.
	/// </summary>
	/// <param name="format"><see cref="GpgConfig.GpgFormat"/> the signer must support</param>
	/// <returns>a <see cref="Signer"/>, or <c>null</c> if none is available</returns>
	public static Signer Get(GpgConfig.GpgFormat format) {
		return SIGNERS.ComputeIfAbsent(format, new FunctionLambda<GpgConfig.GpgFormat, Signer>((f) => {
			SignerFactory factory = SignerFactories.Get(format);
			if (factory == null) {
				return null;
			}
			return factory.Create();
		}));
	}

	/// <summary>Sets a specific signer to use for a specific signature type.</summary>
	/// <param name="format">signature type to set the <c>signer</c> for</param>
	/// <param name="signer">
	/// the <see cref="Signer"/> to use for signatures of type
	///            <c>format</c>; if <c>null</c>, a default implementation, if
	///            available, may be used.
	/// </param>
	public static void Set(GpgConfig.GpgFormat format, Signer signer) {
		if (signer == null) {
			SIGNERS.Remove(format);
		}
		else {
			SIGNERS.Put(format, signer);
		}
	}
}
