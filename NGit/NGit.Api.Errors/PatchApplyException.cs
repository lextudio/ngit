/*
 * Copyright (C) 2012, IBM Corporation and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;

/// <summary>Exception thrown when applying a patch fails</summary>
public class PatchApplyException : GitAPIException {
	/// <summary>Constructor for PatchApplyException</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public PatchApplyException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for PatchApplyException</summary>
	/// <param name="message">error message</param>
	public PatchApplyException(string message) : base(message) {
	}
}
