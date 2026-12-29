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

/*
 * Exception thrown when applying a patch fails
 *
 * @since 2.0
 */
public class PatchApplyException : GitAPIException {
	/*
	 * Constructor for PatchApplyException
	 *
	 * @param message
	 *            error message
	 * @param cause
	 *            a {@link java.lang.Throwable}
	 */
	public PatchApplyException(string message, System.Exception cause) : base(message, cause) {
	}

	/*
	 * Constructor for PatchApplyException
	 *
	 * @param message
	 *            error message
	 */
	public PatchApplyException(string message) : base(message) {
	}
}
