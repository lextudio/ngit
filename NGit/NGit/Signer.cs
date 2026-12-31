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
using CanceledException = NGit.Api.Errors.CanceledException;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;

/// <summary>Creates signatures for Git objects.</summary>
[Sharpen.JavaName("Signer")]
public interface ISigner {
	/// <summary>Signs the specified object.</summary>
	/// <param name="repository"><see cref="Repository"/> the object belongs to</param>
	/// <param name="config">GPG settings from the git config</param>
	/// <param name="object">
	/// the object to sign (must not be <c>null</c> and must be
	///            complete to allow proper calculation of payload)
	/// </param>
	/// <param name="committer">
	/// the signing identity (to help with key lookup in case signing
	///            key is not specified)
	/// </param>
	/// <param name="signingKey">if non-<c>null</c> overrides the signing key from the config</param>
	/// <param name="credentialsProvider">
	/// provider to use when querying for signing key credentials (eg.
	///            passphrase)
	/// </param>
	/// <exception cref="CanceledException">
	/// when signing was canceled (eg., user aborted when entering
	///             passphrase)
	/// </exception>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	/// <exception cref="UnsupportedSigningFormatException">
	/// if a config is given and the wanted key format is not
	///             supported
	/// </exception>
	/// <remarks>
	/// <para>
	/// Implementors should obtain the payload for signing from the specified
	/// object via <see cref="ObjectBuilder.Build"/> and create a proper
	/// <see cref="GpgSignature"/>. The generated signature is set on the specified
	/// <c>object</c> (see <see cref="ObjectBuilder.GpgSignature"/>).
	/// </para>
	/// <para>
	/// Any existing signature on the object must be discarded prior obtaining
	/// the payload via <see cref="ObjectBuilder.Build"/>.
	/// </para>
	/// </remarks>
	void SignObject(Repository repository, GpgConfig config, ObjectBuilder @object, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider) {
		try {
			@object.GpgSignature = Sign(repository, config, @object.Build(), committer, signingKey, credentialsProvider);
		}
		catch (UnsupportedEncodingException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>Signs arbitrary data.</summary>
	/// <param name="repository"><see cref="Repository"/> the signature is created in</param>
	/// <param name="config">GPG settings from the git config</param>
	/// <param name="data">the data to sign</param>
	/// <param name="committer">
	/// the signing identity (to help with key lookup in case signing
	///            key is not specified)
	/// </param>
	/// <param name="signingKey">if non-<c>null</c> overrides the signing key from the config</param>
	/// <param name="credentialsProvider">
	/// provider to use when querying for signing key credentials (eg.
	///            passphrase)
	/// </param>
	/// <returns>the signature for <c>data</c></returns>
	/// <exception cref="CanceledException">
	/// when signing was canceled (eg., user aborted when entering
	///             passphrase)
	/// </exception>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	/// <exception cref="UnsupportedSigningFormatException">
	/// if a config is given and the wanted key format is not
	///             supported
	/// </exception>
	GpgSignature Sign(Repository repository, GpgConfig config, byte[] data, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider);

	/// <summary>
	/// Indicates if a signing key is available for the specified committer
	/// and/or signing key.
	/// </summary>
	/// <param name="repository">the current <see cref="Repository"/></param>
	/// <param name="config">GPG settings from the git config</param>
	/// <param name="committer">
	/// the signing identity (to help with key lookup in case signing
	///            key is not specified)
	/// </param>
	/// <param name="signingKey">if non-<c>null</c> overrides the signing key from the config</param>
	/// <param name="credentialsProvider">
	/// provider to use when querying for signing key credentials (eg.
	///            passphrase)
	/// </param>
	/// <returns>
	/// <c>true</c> if a signing key is available, <c>false</c>
	///         otherwise
	/// </returns>
	/// <exception cref="CanceledException">
	/// when signing was canceled (eg., user aborted when entering
	///             passphrase)
	/// </exception>
	bool CanLocateSigningKey(Repository repository, GpgConfig config, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider);
}
