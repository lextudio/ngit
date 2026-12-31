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
/// <see cref="IKeyPasswordProvider"/> from a <see cref="CredentialsProvider"/>.
/// </summary>
public sealed class KeyPasswordProviderFactory {
	/// <summary>Creates a <see cref="IKeyPasswordProvider"/> from a <see cref="CredentialsProvider"/>.</summary>
	[Sharpen.JavaName("KeyPasswordProviderCreator")]
	public interface IKeyPasswordProviderCreator : Function<CredentialsProvider, IKeyPasswordProvider> {
	}

	public sealed class KeyPasswordProviderCreatorLambda(System.Func<CredentialsProvider, IKeyPasswordProvider> body) : IKeyPasswordProviderCreator {
		public IKeyPasswordProvider Apply(CredentialsProvider a0) {
			return body(a0);
		}
	}

	[Sharpen.JavaName("DEFAULT")] private static readonly KeyPasswordProviderFactory.IKeyPasswordProviderCreator Default = new KeyPasswordProviderFactory.KeyPasswordProviderCreatorLambda((a0_) => new IdentityPasswordProvider(a0_));

	private static AtomicReference<KeyPasswordProviderFactory.IKeyPasswordProviderCreator> INSTANCE = new AtomicReference<KeyPasswordProviderFactory.IKeyPasswordProviderCreator>(Default);

	private KeyPasswordProviderFactory() {
		// No instantiation
	}

	/// <summary>
	/// Retrieves the currently set <see cref="KeyPasswordProviderFactory.IKeyPasswordProviderCreator"/>.
	/// </summary>
	/// <returns>the <see cref="KeyPasswordProviderFactory.IKeyPasswordProviderCreator"/></returns>
	public static KeyPasswordProviderFactory.IKeyPasswordProviderCreator GetInstance() {
		return INSTANCE.Get();
	}

	/// <summary>Sets a new <see cref="KeyPasswordProviderFactory.IKeyPasswordProviderCreator"/>.</summary>
	/// <param name="provider">to set; if <c>null</c>, sets a default provider.</param>
	/// <returns>the previously set <see cref="KeyPasswordProviderFactory.IKeyPasswordProviderCreator"/></returns>
	public static KeyPasswordProviderFactory.IKeyPasswordProviderCreator SetInstance(KeyPasswordProviderFactory.IKeyPasswordProviderCreator provider) {
		if (provider == null) {
			return INSTANCE.GetAndSet(Default);
		}
		return INSTANCE.GetAndSet(provider);
	}
}
