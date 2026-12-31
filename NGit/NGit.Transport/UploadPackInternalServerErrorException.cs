/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>UploadPack has already reported an error to the client.</summary>
public class UploadPackInternalServerErrorException : System.IO.IOException {
	/// <summary>Initialize a new exception.</summary>
	/// <param name="why">root cause.</param>
	public UploadPackInternalServerErrorException(System.Exception why) {
		this.InitCause(why);
	}
}
