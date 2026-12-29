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

/*
 * Indicates that the requested service requires authentication that
 * the current user has not provided.
 * <p>
 * This corresponds to response code
 * {@code HttpServletResponse.SC_UNAUTHORIZED}.
 */
public class ServiceNotAuthorizedException : System.Exception {
	/*
	 * Constructor for ServiceNotAuthorizedException.
	 *
	 * @param message
	 *            error message
	 * @param cause
	 *            a {@link java.lang.Throwable} object.
	 * @since 4.1
	 */
	public ServiceNotAuthorizedException(string message, System.Exception cause) : base(message, cause) {
	}

	/*
	 * Constructor for ServiceNotAuthorizedException.
	 *
	 * @param message
	 *            error message
	 * @since 4.1
	 */
	public ServiceNotAuthorizedException(string message) : base(message) {
	}

	/*
	 * Indicates that the requested service requires authentication.
	 */
	public ServiceNotAuthorizedException() : base(JGitText.Get().unauthorized) {
	}
}
