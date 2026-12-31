/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;
using CredentialsProvider = NGit.Transport.CredentialsProvider;

/// <summary>
/// Maintains a static singleton instance of a factory to create a
/// <see cref="KeyPasswordProvider"/> from a <see cref="CredentialsProvider"/>.
/// </summary>
public sealed class KeyPasswordProviderFactory {
	/// <summary>Creates a <see cref="KeyPasswordProvider"/> from a <see cref="CredentialsProvider"/>.</summary>
	public interface KeyPasswordProviderCreator : Function<CredentialsProvider, KeyPasswordProvider> {
	}

	public sealed class KeyPasswordProviderCreatorLambda(System.Func<CredentialsProvider, KeyPasswordProvider> body) : KeyPasswordProviderCreator {
		public KeyPasswordProvider Apply(CredentialsProvider a0) {
			return body(a0);
		}
	}

	private static readonly KeyPasswordProviderFactory.KeyPasswordProviderCreator DEFAULT = new KeyPasswordProviderFactory.KeyPasswordProviderCreatorLambda((a0_) => new IdentityPasswordProvider(a0_));

	private static AtomicReference<KeyPasswordProviderFactory.KeyPasswordProviderCreator> INSTANCE = new AtomicReference<KeyPasswordProviderFactory.KeyPasswordProviderCreator>(DEFAULT);

	private KeyPasswordProviderFactory() {
		// No instantiation
	}

	/// <summary>
	/// Retrieves the currently set <see cref="KeyPasswordProviderFactory.KeyPasswordProviderCreator"/>.
	/// </summary>
	/// <returns>the <see cref="KeyPasswordProviderFactory.KeyPasswordProviderCreator"/></returns>
	public static KeyPasswordProviderFactory.KeyPasswordProviderCreator GetInstance() {
		return INSTANCE.Get();
	}

	/// <summary>Sets a new <see cref="KeyPasswordProviderFactory.KeyPasswordProviderCreator"/>.</summary>
	/// <param name="provider">to set; if <c>null</c>, sets a default provider.</param>
	/// <returns>the previously set <see cref="KeyPasswordProviderFactory.KeyPasswordProviderCreator"/></returns>
	public static KeyPasswordProviderFactory.KeyPasswordProviderCreator SetInstance(KeyPasswordProviderFactory.KeyPasswordProviderCreator provider) {
		if (provider == null) {
			return INSTANCE.GetAndSet(DEFAULT);
		}
		return INSTANCE.GetAndSet(provider);
	}
}
