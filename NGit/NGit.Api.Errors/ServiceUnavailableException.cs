/*
 * Copyright (C) 2020, Matthias Sohn <matthias.sohn@sap.com> and
 * other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;

/// <summary>Exception thrown when an optional service is not available</summary>
public class ServiceUnavailableException : GitAPIException {
	/// <summary>Constructor for ServiceUnavailableException</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public ServiceUnavailableException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for ServiceUnavailableException</summary>
	/// <param name="message">error message</param>
	public ServiceUnavailableException(string message) : base(message) {
	}
}
