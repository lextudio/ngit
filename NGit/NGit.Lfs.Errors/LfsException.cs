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

/*
 * Thrown when an error occurs during LFS operation.
 *
 * @since 4.5
 */
public class LfsException : System.Exception {
	/*
	 * <p>Constructor for LfsException.</p>
	 *
	 * @param message
	 *            error message, which may be shown to an end-user.
	 */
	public LfsException(string message) : base(message) {
	}
}
