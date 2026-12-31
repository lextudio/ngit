/*
 * Copyright (C) 2019, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Utility methods for object references</summary>
[Sharpen.JavaName("References")]
public interface IReferences {
	/// <summary>Compare two references</summary>
	/// <typeparam name="T">type of the references</typeparam>
	/// <param name="ref1">first reference</param>
	/// <param name="ref2">second reference</param>
	/// <returns><c>true</c> if both references refer to the same object</returns>
	public static bool IsSameObject<T>(T ref1, T ref2) {
		return (object)ref1 == (object)ref2;
	}
}
