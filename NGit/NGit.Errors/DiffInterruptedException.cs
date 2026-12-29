/*
 * Copyright (C) 2015 Ericsson and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/*
 * Thrown when a thread executing a diff is interrupted
 *
 * @see org.eclipse.jgit.diff.MyersDiff
 * @since 4.0
 */
public class DiffInterruptedException : Sharpen.RuntimeException {
	/*
	 * Constructor for DiffInterruptedException
	 *
	 * @param message
	 *            error message
	 * @param cause
	 *            a {@link java.lang.Throwable}
	 * @since 4.1
	 */
	public DiffInterruptedException(string message, System.Exception cause) : base(message, cause) {
	}

	/*
	 * Constructor for DiffInterruptedException
	 *
	 * @param message
	 *            error message
	 * @since 4.1
	 */
	public DiffInterruptedException(string message) : base(message) {
	}

	/*
	 * Indicates that the thread computing a diff was interrupted.
	 */
	public DiffInterruptedException() {
	}
}
