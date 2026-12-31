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

/// <summary>Thrown when an error occurs during LFS operation.</summary>
public class LfsException : System.Exception {
	/// <summary>Constructor for LfsException.</summary>
	/// <param name="message">error message, which may be shown to an end-user.</param>
	public LfsException(string message) : base(message) {
	}
}
