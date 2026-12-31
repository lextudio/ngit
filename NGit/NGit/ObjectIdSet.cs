/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;

/// <summary>Simple set of ObjectIds.</summary>
/// <remarks>
/// Usually backed by a read-only data structure such as
/// <see cref="IPackIndex"/>. Mutable types like
/// <see cref="ObjectIdOwnerMap{V}"/> also implement the interface by
/// checking keys.
/// </remarks>
[Sharpen.JavaName("ObjectIdSet")]
public interface IObjectIdSet {
	/// <summary>Returns true if the objectId is contained within the collection.</summary>
	/// <param name="objectId">the objectId to find</param>
	/// <returns>whether the collection contains the objectId.</returns>
	bool Contains(AnyObjectId objectId);
}

public sealed class ObjectIdSetLambda(System.Func<AnyObjectId, bool> body) : IObjectIdSet {
	public bool Contains(AnyObjectId a0) {
		return body(a0);
	}
}
