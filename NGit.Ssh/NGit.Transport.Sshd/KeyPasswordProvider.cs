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
using URIish = NGit.Transport.URIish;

/// <summary>A <c>KeyPasswordProvider</c> provides passwords for encrypted private keys.</summary>
[Sharpen.JavaName("KeyPasswordProvider")]
public interface IKeyPasswordProvider {
	/// <summary>
	/// Obtains a passphrase to use to decrypt an ecrypted private key. Returning
	/// <c>null</c> or an empty array will skip this key. To cancel completely,
	/// the operation should raise
	/// <c>java.util.concurrent.CancellationException</c>.
	/// </summary>
	/// <param name="uri">
	/// identifying the key resource that is being attempted to be
	///            loaded
	/// </param>
	/// <param name="attempt">the number of previous attempts to get a passphrase; &gt;= 0</param>
	/// <returns>the passphrase</returns>
	/// <exception cref="System.IO.IOException">if no password can be obtained</exception>
	char[] GetPassphrase(URIish uri, int attempt);

	/// <summary>
	/// Define the maximum number of attempts to get a passphrase that should be
	/// attempted for one identity resource through this provider.
	/// </summary>
	/// <param name="maxNumberOfAttempts">
	/// number of times to ask for a passphrase;
	///            <see cref="System.ArgumentException"/> may be thrown if &lt;= 0
	/// </param>
	void SetAttempts(int maxNumberOfAttempts);

	/// <summary>
	/// Gets the maximum number of attempts to get a passphrase that should be
	/// attempted for one identity resource through this provider. The default
	/// return 1.
	/// </summary>
	/// <value>the number of times to ask for a passphrase; should be &gt;= 1.</value>
	int Attempts => 1;

	/// <summary>
	/// Invoked after a key has been loaded. If this raises an exception, the
	/// original <c>error</c> is lost unless it is attached to that exception.
	/// </summary>
	/// <param name="uri">
	/// identifying the key resource the key was attempted to be
	///            loaded from
	/// </param>
	/// <param name="attempt">
	/// the number of times <see cref="IKeyPasswordProvider.GetPassphrase"/> had
	///            been called; zero indicates that <c>uri</c> refers to a
	///            non-encrypted key
	/// </param>
	/// <param name="error">
	/// <c>null</c> if the key was loaded successfully; otherwise an
	///            exception indicating why the key could not be loaded
	/// </param>
	/// <returns>
	/// <c>true</c> to re-try again; <c>false</c> to re-raise the
	///         <c>error</c> exception; Ignored if the key was loaded
	///         successfully, i.e., if <c>error == null</c>.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>Throws <c>GeneralSecurityException</c> something went wrong</remarks>
	bool KeyLoaded(URIish uri, int attempt, System.Exception error);
}
