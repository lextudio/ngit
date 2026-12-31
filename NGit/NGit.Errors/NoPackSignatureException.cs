/*
 * Copyright (C) 2017, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown when a Pack is found not to contain the pack signature defined by git.</summary>
public class NoPackSignatureException : System.IO.IOException {
	/// <summary>Construct an exception.</summary>
	/// <param name="why">description of the type of error.</param>
	public NoPackSignatureException(string why) : base(why) {
	}
}
