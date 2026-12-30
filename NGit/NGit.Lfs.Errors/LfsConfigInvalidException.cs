/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com> and others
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
 * Thrown when a LFS configuration problem has been detected (i.e. unable to
 * find the remote LFS repository URL).
 *
 * @since 4.11
 */
public class LfsConfigInvalidException : System.IO.IOException {
	/*
	 * Constructor for LfsConfigInvalidException.
	 *
	 * @param msg
	 *            the error description
	 */
	public LfsConfigInvalidException(string msg) : base(msg) {
	}

	/*
	 * Constructor for LfsConfigInvalidException.
	 *
	 * @param msg
	 *            the error description
	 * @param e
	 *            cause of this exception
	 * @since 5.0
	 */
	public LfsConfigInvalidException(string msg, System.Exception e) : base(msg, e) {
	}
}
