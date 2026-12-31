/*
 * Copyright (C) 2009-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Resolver;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Indicates that the requested service requires authentication that
/// the current user has not provided.
/// </summary>
/// <remarks>
/// This corresponds to response code
/// <c>HttpServletResponse.SC_UNAUTHORIZED</c>.
/// </remarks>
public class ServiceNotAuthorizedException : System.Exception {
	/// <summary>Constructor for ServiceNotAuthorizedException.</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c> object.</param>
	public ServiceNotAuthorizedException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for ServiceNotAuthorizedException.</summary>
	/// <param name="message">error message</param>
	public ServiceNotAuthorizedException(string message) : base(message) {
	}

	/// <summary>Indicates that the requested service requires authentication.</summary>
	public ServiceNotAuthorizedException() : base(JGitText.Get().unauthorized) {
	}
}
