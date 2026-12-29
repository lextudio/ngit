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
 * Indicates the request service is not enabled on a repository.
 */
public class ServiceNotEnabledException : System.Exception {
	/*
	 * Constructor for ServiceNotEnabledException.
	 *
	 * @param message
	 *            error message
	 * @param cause
	 *            a {@link java.lang.Throwable} object.
	 * @since 4.1
	 */
	public ServiceNotEnabledException(string message, System.Exception cause) : base(message, cause) {
	}

	/*
	 * Constructor for ServiceNotEnabledException.
	 *
	 * @param message
	 *            error message
	 * @since 4.1
	 */
	public ServiceNotEnabledException(string message) : base(message) {
	}

	/*
	 * Indicates the request service is not available.
	 */
	public ServiceNotEnabledException() : base(JGitText.Get().serviceNotEnabledNoName) {
	}
}
