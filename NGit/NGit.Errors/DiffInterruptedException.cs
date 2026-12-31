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

/// <summary>Thrown when a thread executing a diff is interrupted</summary>
/// <seealso cref="global::NGit.Diff.MyersDiff{S}"/>
public class DiffInterruptedException : Sharpen.RuntimeException {
	/// <summary>Constructor for DiffInterruptedException</summary>
	/// <param name="message">error message</param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public DiffInterruptedException(string message, System.Exception cause) : base(message, cause) {
	}

	/// <summary>Constructor for DiffInterruptedException</summary>
	/// <param name="message">error message</param>
	public DiffInterruptedException(string message) : base(message) {
	}

	/// <summary>Indicates that the thread computing a diff was interrupted.</summary>
	public DiffInterruptedException() {
	}
}
