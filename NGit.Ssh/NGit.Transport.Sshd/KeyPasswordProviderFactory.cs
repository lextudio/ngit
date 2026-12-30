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

/*
 * Maintains a static singleton instance of a factory to create a
 * {@link KeyPasswordProvider} from a {@link CredentialsProvider}.
 *
 * @since 7.1
 */
public sealed class KeyPasswordProviderFactory {
	/*
	 * Creates a {@link KeyPasswordProvider} from a {@link CredentialsProvider}.
	 */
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

	/*
	 * Retrieves the currently set {@link KeyPasswordProviderCreator}.
	 *
	 * @return the {@link KeyPasswordProviderCreator}
	 */
	public static KeyPasswordProviderFactory.KeyPasswordProviderCreator GetInstance() {
		return INSTANCE.Get();
	}

	/*
	 * Sets a new {@link KeyPasswordProviderCreator}.
	 *
	 * @param provider
	 *            to set; if {@code null}, sets a default provider.
	 * @return the previously set {@link KeyPasswordProviderCreator}
	 */
	public static KeyPasswordProviderFactory.KeyPasswordProviderCreator SetInstance(KeyPasswordProviderFactory.KeyPasswordProviderCreator provider) {
		if (provider == null) {
			return INSTANCE.GetAndSet(DEFAULT);
		}
		return INSTANCE.GetAndSet(provider);
	}
}
