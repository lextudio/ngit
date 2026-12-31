/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown when a Pack no longer matches the PackIndex.</summary>
public class PackMismatchException : System.IO.IOException {
	private bool permanent;

	/// <summary>Construct a pack modification error.</summary>
	/// <param name="why">description of the type of error.</param>
	public PackMismatchException(string why) : base(why) {
	}

	/// <summary>Check if this is a permanent problem</summary>
	/// <value>
	/// if this is a permanent problem and repeatedly scanning the
	///         packlist couldn't fix it
	/// </value>
	public virtual bool IsPermanent {
		get {
			return permanent;
		}
		set {
			this.permanent = value;
		}
	}
}
