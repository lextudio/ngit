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

/// <summary>Indicates the request service is not enabled on a repository.</summary>
public class ServiceNotEnabledException : System.Exception {
	/// <summary>Constructor for ServiceNotEnabledException.</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c> object.</param>
	public ServiceNotEnabledException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for ServiceNotEnabledException.</summary>
	/// <param name="message">error message</param>
	public ServiceNotEnabledException(string message) : base(message) {
	}

	/// <summary>Indicates the request service is not available.</summary>
	public ServiceNotEnabledException() : base(JGitText.Get().serviceNotEnabledNoName) {
	}
}
