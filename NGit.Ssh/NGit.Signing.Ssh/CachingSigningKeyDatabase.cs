/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Signing.Ssh;

using Sharpen;

/// <summary>A <see cref="ISigningKeyDatabase"/> that caches data.</summary>
/// <remarks>
/// A signing key database may be used to check keys frequently; it may thus need
/// to cache some data and it may need to cache data per repository. If an
/// implementation does cache data, it is responsible itself for refreshing that
/// cache at appropriate times. Clients can control the cache size somewhat via
/// <see cref="ICachingSigningKeyDatabase.CacheSize"/>, although the meaning of the cache size (i.e., its
/// unit) is left undefined here.
/// </remarks>
[Sharpen.JavaName("CachingSigningKeyDatabase")]
public interface ICachingSigningKeyDatabase : ISigningKeyDatabase {
	/// <summary>Retrieves the current cache size.</summary>
	/// <value>the cache size, or -1 if this database has no cache.</value>
	int CacheSize { get; set; }

	/// <summary>Discards any cached data. A no-op if the database has no cache.</summary>
	void ClearCache();
}
