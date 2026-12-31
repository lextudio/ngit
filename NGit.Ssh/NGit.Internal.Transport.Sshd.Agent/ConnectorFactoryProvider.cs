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
using ConnectorFactory = NGit.Transport.Sshd.Agent.ConnectorFactory;

/// <summary>Provides a <see cref="ConnectorFactory"/> for the agents of the system.</summary>
public sealed class ConnectorFactoryProvider {
	private static volatile ConnectorFactory INSTANCE = LoadDefaultFactory();

	private static ConnectorFactory LoadDefaultFactory() {
		return new SystemConnectorFactory();
	}

	/// <summary>Retrieves the currently set default <see cref="ConnectorFactory"/>.</summary>
	/// <returns>the <see cref="ConnectorFactory"/>, or <c>null</c> if none.</returns>
	public static ConnectorFactory GetDefaultFactory() {
		return INSTANCE;
	}

	/// <summary>Sets the default <see cref="ConnectorFactory"/>.</summary>
	/// <param name="factory">
	/// <see cref="ConnectorFactory"/> to use, or <c>null</c> to use the
	///            factory for the agents of the system.
	/// </param>
	public static void SetDefaultFactory(ConnectorFactory factory) {
		INSTANCE = factory == null ? LoadDefaultFactory() : factory;
	}

	private ConnectorFactoryProvider() {
		// No instantiation
	}
}
