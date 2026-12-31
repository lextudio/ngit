/*
 * Copyright (C) 2010, 2021 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>A previously selected representation is no longer available.</summary>
public class StoredObjectRepresentationNotAvailableException : System.Exception {
	/// <summary>Creates a new instance.</summary>
	/// <param name="cause"><c>Throwable</c> that caused this exception</param>
	public StoredObjectRepresentationNotAvailableException(System.Exception cause) : base(Throwables.TextOf(cause), cause) {
	}
}
