/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Sshd;

using Sharpen;

/// <summary>A cache for <c>KeyPair</c>s.</summary>
[Sharpen.JavaName("KeyCache")]
public interface IKeyCache {
	/// <summary>
	/// Obtains a <c>KeyPair</c> from the cache. Implementations must be
	/// thread-safe.
	/// </summary>
	/// <param name="path">of the key</param>
	/// <param name="loader">to load the key if it isn't present in the cache yet</param>
	/// <returns>
	/// the <c>KeyPair</c>, or <c>null</c> if not present and could not
	///         be loaded
	/// </returns>
	KeyPair Get(Path path, Function<Path, KeyPair> loader);

	/// <summary>
	/// Removes all <c>KeyPair</c> from this cache and destroys their private
	/// keys. This cache instance must not be used anymore thereafter.
	/// </summary>
	void Close();
}
