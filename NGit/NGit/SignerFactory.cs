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

/// <summary>A factory for <see cref="Signer"/>s.</summary>
public interface SignerFactory {
	/// <summary>Tells what kind of <see cref="Signer"/> this factory creates.</summary>
	/// <value>the <see cref="GpgConfig.GpgFormat"/> of the signer</value>
	GpgConfig.GpgFormat Type { get; }

	/// <summary>
	/// Creates a new instance of a <see cref="Signer"/> that can produce signatures of
	/// type <see cref="SignerFactory.Type"/>.
	/// </summary>
	/// <returns>a new <see cref="Signer"/></returns>
	Signer Create();
}
