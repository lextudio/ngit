/*
 * Copyright (C) 2022, Fabio Ponciroli <ponch78@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Equality utilities.</summary>
public class Equality {
	/// <summary>Compare by reference</summary>
	/// <typeparam name="T">type of the objects to compare</typeparam>
	/// <param name="a">First object to compare</param>
	/// <param name="b">Second object to compare</param>
	/// <returns>
	/// <c>true</c> if the objects are identical, <c>false</c>
	///         otherwise
	/// </returns>
	public static bool IsSameInstance<T>(T a, T b) {
		return (object)a == (object)b;
	}
}
