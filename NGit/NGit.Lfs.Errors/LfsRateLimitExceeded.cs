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

/// <summary>Thrown when the user has hit a rate limit with the server.</summary>
public class LfsRateLimitExceeded : LfsException {
	/// <summary>Constructor for LfsRateLimitExceeded.</summary>
	/// <param name="message">error message, which may be shown to an end-user.</param>
	public LfsRateLimitExceeded(string message) : base(message) {
	}
}
