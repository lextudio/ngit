/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/*
 * Indicates a ReceivePack failure while scanning the pack stream.
 */
public class UnpackException : System.IO.IOException {
	/*
	 * Creates an exception with a root cause.
	 *
	 * @param why
	 *            the root cause of the unpacking failure.
	 */
	public UnpackException(System.Exception why) : base(JGitText.Get().unpackException) {
		this.InitCause(why);
	}
}
