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
using ICachingSigningKeyDatabase = NGit.Signing.Ssh.ICachingSigningKeyDatabase;
using ISigningKeyDatabase = NGit.Signing.Ssh.ISigningKeyDatabase;

/// <summary>A global <see cref="ISigningKeyDatabase"/> instance.</summary>
public sealed class SigningDatabase {
	private static ISigningKeyDatabase INSTANCE = new OpenSshSigningKeyDatabase();

	private SigningDatabase() {
		// No instantiation
	}

	/// <summary>Obtains the current instance.</summary>
	/// <returns>the global <see cref="ISigningKeyDatabase"/></returns>
	public static ISigningKeyDatabase GetInstance() {
		lock (typeof(SigningDatabase)) {
			return INSTANCE;
		}
	}

	/// <summary>Sets the global <see cref="ISigningKeyDatabase"/>.</summary>
	/// <param name="database">
	/// to set; if <c>null</c> a default database using the OpenSSH
	///            allowed signers file and the OpenSSH revocation list mechanism
	///            is used.
	/// </param>
	/// <returns>the previously set <see cref="ISigningKeyDatabase"/></returns>
	public static ISigningKeyDatabase SetInstance(ISigningKeyDatabase database) {
		lock (typeof(SigningDatabase)) {
			ISigningKeyDatabase previous = INSTANCE;
			if (database != INSTANCE) {
				if (INSTANCE is ICachingSigningKeyDatabase caching) {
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
