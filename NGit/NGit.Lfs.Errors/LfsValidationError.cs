/*
 * Copyright (C) 2016, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Errors;

using Sharpen;

/// <summary>
/// Thrown when there is a validation error with one or more of the objects in
/// the request.
/// </summary>
public class LfsValidationError : LfsException {
	/// <summary>Constructor for LfsValidationError.</summary>
	/// <param name="message">error message, which may be shown to an end-user.</param>
	public LfsValidationError(string message) : base(message) {
	}
}
