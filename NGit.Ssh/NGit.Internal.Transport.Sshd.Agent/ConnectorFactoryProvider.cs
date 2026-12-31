/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Agent;

using Sharpen;
using IConnectorFactory = NGit.Transport.Sshd.Agent.IConnectorFactory;

/// <summary>Provides a <see cref="IConnectorFactory"/> for the agents of the system.</summary>
public sealed class ConnectorFactoryProvider {
	private static volatile IConnectorFactory INSTANCE = LoadDefaultFactory();

	private static IConnectorFactory LoadDefaultFactory() {
		return new SystemConnectorFactory();
	}

	/// <summary>Retrieves the currently set default <see cref="IConnectorFactory"/>.</summary>
	/// <returns>the <see cref="IConnectorFactory"/>, or <c>null</c> if none.</returns>
	public static IConnectorFactory GetDefaultFactory() {
		return INSTANCE;
	}

	/// <summary>Sets the default <see cref="IConnectorFactory"/>.</summary>
	/// <param name="factory">
	/// <see cref="IConnectorFactory"/> to use, or <c>null</c> to use the
	///            factory for the agents of the system.
	/// </param>
	public static void SetDefaultFactory(IConnectorFactory factory) {
		INSTANCE = factory == null ? LoadDefaultFactory() : factory;
	}

	private ConnectorFactoryProvider() {
		// No instantiation
	}
}
