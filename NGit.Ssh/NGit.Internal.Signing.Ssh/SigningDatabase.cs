/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using CachingSigningKeyDatabase = NGit.Signing.Ssh.CachingSigningKeyDatabase;
using SigningKeyDatabase = NGit.Signing.Ssh.SigningKeyDatabase;

/// <summary>A global <see cref="SigningKeyDatabase"/> instance.</summary>
public sealed class SigningDatabase {
	private static SigningKeyDatabase INSTANCE = new OpenSshSigningKeyDatabase();

	private SigningDatabase() {
		// No instantiation
	}

	/// <summary>Obtains the current instance.</summary>
	/// <returns>the global <see cref="SigningKeyDatabase"/></returns>
	public static SigningKeyDatabase GetInstance() {
		lock (typeof(SigningDatabase)) {
			return INSTANCE;
		}
	}

	/// <summary>Sets the global <see cref="SigningKeyDatabase"/>.</summary>
	/// <param name="database">
	/// to set; if <c>null</c> a default database using the OpenSSH
	///            allowed signers file and the OpenSSH revocation list mechanism
	///            is used.
	/// </param>
	/// <returns>the previously set <see cref="SigningKeyDatabase"/></returns>
	public static SigningKeyDatabase SetInstance(SigningKeyDatabase database) {
		lock (typeof(SigningDatabase)) {
			SigningKeyDatabase previous = INSTANCE;
			if (database != INSTANCE) {
				if (INSTANCE is CachingSigningKeyDatabase caching) {
					caching.ClearCache();
				}
				if (database == null) {
					INSTANCE = new OpenSshSigningKeyDatabase();
				}
				else {
					INSTANCE = database;
				}
			}
			return previous;
		}
	}
}
