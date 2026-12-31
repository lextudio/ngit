/*
 * Copyright (C) 2016, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using JGitText = NGit.Internal.JGitText;
using PackProtocolException = NGit.Errors.PackProtocolException;

/// <summary>Indicates client requested an object the server does not want to serve.</summary>
/// <remarks>
/// Typically visible only inside of the server implementation; clients are
/// usually looking at the text message from the server in a generic
/// <see cref="PackProtocolException"/>.
/// </remarks>
public class WantNotValidException : PackProtocolException {
	/// <summary>Construct a <c>"want $id not valid"</c> exception.</summary>
	/// <param name="id">invalid object identifier received from the client.</param>
	public WantNotValidException(AnyObjectId id) : base(Msg(id)) {
	}

	/// <summary>Construct a <c>"want $id not valid"</c> exception.</summary>
	/// <param name="id">invalid object identifier received from the client.</param>
	/// <param name="cause">
	/// root cause of the object being invalid, such as an IOException
	///            from the storage system.
	/// </param>
	public WantNotValidException(AnyObjectId id, System.Exception cause) : base(Msg(id), cause) {
	}

	private static string Msg(AnyObjectId id) {
		return MessageFormat.Format(JGitText.Get().wantNotValid, id.Name());
	}
}
