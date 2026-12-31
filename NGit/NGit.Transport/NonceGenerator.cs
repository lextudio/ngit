/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Repository = NGit.Repository;

/// <summary>
/// A NonceGenerator is used to create a nonce to be sent out to the pusher who
/// will sign the nonce to prove it is not a replay attack on the push
/// certificate.
/// </summary>
[Sharpen.JavaName("NonceGenerator")]
public interface INonceGenerator {
	/// <summary>Create nonce to be signed by the pusher</summary>
	/// <param name="db">
	/// The repository which should be used to obtain a unique String
	///            such that the pusher cannot forge nonces by pushing to another
	///            repository at the same time as well and reusing the nonce.
	/// </param>
	/// <param name="timestamp">The current time in seconds.</param>
	/// <returns>The nonce to be signed by the pusher</returns>
	string CreateNonce(Repository db, long timestamp);

	/// <summary>Verify trustworthiness of the received nonce.</summary>
	/// <param name="received">The nonce which was received from the server</param>
	/// <param name="sent">The nonce which was originally sent out to the client.</param>
	/// <param name="db">
	/// The repository which should be used to obtain a unique String
	///            such that the pusher cannot forge nonces by pushing to another
	///            repository at the same time as well and reusing the nonce.
	/// </param>
	/// <param name="allowSlop">
	/// If the receiving backend is able to generate slop. This is
	///            the case for serving via http protocol using more than one
	///            http frontend. The client would talk to different http
	///            frontends, which may have a slight difference of time due to
	/// </param>
	/// <param name="slop">
	/// If `allowSlop` is true, this specifies the number of seconds
	///            which we allow as slop.
	/// </param>
	/// <returns>
	/// a NonceStatus indicating the trustworthiness of the received
	///         nonce.
	/// </returns>
	PushCertificate.NonceStatus Verify(string received, string sent, Repository db, bool allowSlop, int slop);
}
