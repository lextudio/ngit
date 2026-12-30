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

/*
 * Provides a {@link ConnectorFactory} for the agents of the system.
 */
public sealed class ConnectorFactoryProvider {
	private static volatile ConnectorFactory INSTANCE = LoadDefaultFactory();

	private static ConnectorFactory LoadDefaultFactory() {
		return new SystemConnectorFactory();
	}

	/*
	 * Retrieves the currently set default {@link ConnectorFactory}.
	 *
	 * @return the {@link ConnectorFactory}, or {@code null} if none.
	 */
	public static ConnectorFactory GetDefaultFactory() {
		return INSTANCE;
	}

	/*
	 * Sets the default {@link ConnectorFactory}.
	 *
	 * @param factory
	 *            {@link ConnectorFactory} to use, or {@code null} to use the
	 *            factory for the agents of the system.
	 */
	public static void SetDefaultFactory(ConnectorFactory factory) {
		INSTANCE = factory == null ? LoadDefaultFactory() : factory;
	}

	private ConnectorFactoryProvider() {
		// No instantiation
	}
}
