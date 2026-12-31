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
using GpgConfig = NGit.GpgConfig;
using PersonIdent = NGit.PersonIdent;
using Repository = NGit.Repository;
using SigningDatabase = NGit.Internal.Signing.Ssh.SigningDatabase;

/// <summary>A database storing meta-information about signing keys and certificates.</summary>
[Sharpen.JavaName("SigningKeyDatabase")]
public interface ISigningKeyDatabase {
	/// <summary>Obtains the current global instance.</summary>
	/// <returns>the global <see cref="ISigningKeyDatabase"/></returns>
	public static ISigningKeyDatabase GetInstance() {
		return SigningDatabase.GetInstance();
	}

	/// <summary>Sets the global <see cref="ISigningKeyDatabase"/>.</summary>
	/// <param name="database">
	/// to set; if <c>null</c> a default database using the OpenSSH
	///            allowed signers file and the OpenSSH revocation list mechanism
	///            is used.
	/// </param>
	/// <returns>the previously set <see cref="ISigningKeyDatabase"/></returns>
	public static ISigningKeyDatabase SetInstance(ISigningKeyDatabase database) {
		return SigningDatabase.SetInstance(database);
	}

	/// <summary>Determines whether the gives key has been revoked.</summary>
	/// <param name="repository"><see cref="Repository"/> the key is being used in</param>
	/// <param name="config"><see cref="GpgConfig"/> to use</param>
	/// <param name="key"><c>PublicKey</c> to check</param>
	/// <returns><c>true</c> if the key has been revoked, <c>false</c> otherwise</returns>
	/// <exception cref="System.IO.IOException">if an I/O problem occurred</exception>
	bool IsRevoked(Repository repository, GpgConfig config, PublicKey key);

	/// <summary>
	/// Checks whether the given key is allowed to be used for signing, and if
	/// allowed returns the principal.
	/// </summary>
	/// <param name="repository"><see cref="Repository"/> the key is being used in</param>
	/// <param name="config"><see cref="GpgConfig"/> to use</param>
	/// <param name="key"><c>PublicKey</c> to check</param>
	/// <param name="namespace">of the signature</param>
	/// <param name="ident">
	/// optional <see cref="PersonIdent"/> giving a signer's e-mail address
	///            and a signature time
	/// </param>
	/// <returns>
	/// <c>null</c> if the database does not contain any information
	///         about the given key; the principal if it does and all checks
	///         passed
	/// </returns>
	/// <exception cref="System.IO.IOException">if an I/O problem occurred</exception>
	/// <exception cref="VerificationException">
	/// if the database contains information about the key and the
	///             checks determined that the key is not allowed to be used for
	///             signing
	/// </exception>
	string IsAllowed(Repository repository, GpgConfig config, PublicKey key, string @namespace, PersonIdent ident);
}
