/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using StoredConfig = NGit.StoredConfig;

/// <summary>Config implementation used by DFS repositories.</summary>
/// <remarks>
/// The current implementation acts as if there is no persistent storage: loading
/// simply clears the config, and saving does nothing.
/// </remarks>
public sealed class DfsConfig : StoredConfig {
	public override void Load() {
		Clear();
	}

	public override void Save() {
		// TODO actually store this configuration.
	}
}
