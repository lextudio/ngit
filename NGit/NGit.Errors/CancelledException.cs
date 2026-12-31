/*
 * Copyright (C) 2017 Ericsson and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown when an operation was canceled</summary>
public class CancelledException : System.IO.IOException {
	/// <summary>Constructor for CancelledException</summary>
	/// <param name="message">error message</param>
	public CancelledException(string message) : base(message) {
	}
}
