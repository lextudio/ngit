/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;

/// <summary>Persistent configuration that can be stored and loaded from a location.</summary>
public abstract class StoredConfig : Config {
	/// <summary>Create a configuration with no default fallback.</summary>
	public StoredConfig() {
	}

	/// <summary>Create an empty configuration with a fallback for missing keys.</summary>
	/// <param name="defaultConfig">
	/// the base configuration to be consulted when a key is missing
	///            from this configuration instance.
	/// </param>
	public StoredConfig(Config defaultConfig) : base(defaultConfig) {
	}

	/// <summary>Load the configuration from the persistent store.</summary>
	/// <exception cref="System.IO.IOException">the configuration could not be read (but does exist).</exception>
	/// <exception cref="ConfigInvalidException">the configuration is not properly formatted.</exception>
	/// <remarks>
	/// If the configuration does not exist, this configuration is cleared, and
	/// thus behaves the same as though the backing store exists, but is empty.
	/// </remarks>
	public abstract void Load();

	/// <summary>Save the configuration to the persistent store.</summary>
	/// <exception cref="System.IO.IOException">the configuration could not be written.</exception>
	public abstract void Save();

	public override void Clear() {
		base.Clear();
	}
}
