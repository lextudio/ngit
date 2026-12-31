/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;

/// <summary>The commit to be cherry-pick'ed did not have exactly one parent</summary>
public class MultipleParentsNotAllowedException : GitAPIException {
	/// <summary>Constructor for MultipleParentsNotAllowedException.</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public MultipleParentsNotAllowedException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for MultipleParentsNotAllowedException.</summary>
	/// <param name="message">error message</param>
	public MultipleParentsNotAllowedException(string message) : base(message) {
	}
}
