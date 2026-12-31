/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>An exception to be thrown when the write operation is aborted.</summary>
/// <remarks>
/// That can be thrown inside
/// <see cref="IObjectCountCallback.SetObjectCount"/>.
/// </remarks>
public class WriteAbortedException : System.IO.IOException {
	/// <summary>Construct a <c>WriteAbortedException</c>.</summary>
	public WriteAbortedException() {
	}

	/// <summary>Construct a <c>WriteAbortedException</c>.</summary>
	/// <param name="s">message describing the issue</param>
	public WriteAbortedException(string s) : base(s) {
	}

	/// <summary>Construct a <c>WriteAbortedException</c>.</summary>
	/// <param name="s">message describing the issue</param>
	/// <param name="why">a lower level implementation specific issue.</param>
	public WriteAbortedException(string s, System.Exception why) : base(s, why) {
	}
}
