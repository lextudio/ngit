/*
 * Copyright (C) 2017 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>
/// BinaryBlobException is used to signal that binary data was found
/// in a context that requires text (eg. for generating textual diffs).
/// </summary>
public class BinaryBlobException : System.Exception {
	/// <summary>Construct a BinaryBlobException.</summary>
	public BinaryBlobException() {
	}
}
