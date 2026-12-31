/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>
/// Queue to examine object sizes asynchronously.
///
/// A queue may perform background lookup of object sizes and supply them
/// (possibly out-of-order) to the application.
/// </summary>
/// <typeparam name="T">type of identifier supplied to the call that made the queue.</typeparam>
[Sharpen.JavaName("AsyncObjectSizeQueue")]
public interface IAsyncObjectSizeQueue<out T> : IAsyncOperation where T : global::NGit.ObjectId {
	/// <summary>Position this queue onto the next available result.</summary>
	/// <returns>
	/// true if there is a result available; false if the queue has
	///         finished its input iteration.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// the object does not exist. If the implementation is retaining
	///             the application's objects <see cref="IAsyncObjectSizeQueue{T}.Current"/> will be the
	///             current object that is missing. There may be more results
	///             still available, so the caller should continue invoking next
	///             to examine another result.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	bool Next();

	/// <summary>getCurrent.</summary>
	/// <value>
	/// the current object, null if the implementation lost track.
	///         Implementations may for performance reasons discard the caller's
	///         ObjectId and provider their own through <see cref="IAsyncObjectSizeQueue{T}.ObjectId"/>.
	/// </value>
	T Current { get; }

	/// <summary>Get the ObjectId of the current object. Never null.</summary>
	/// <value>the ObjectId of the current object. Never null.</value>
	global::NGit.ObjectId ObjectId { get; }

	/// <summary>Get the size of the current object.</summary>
	/// <value>the size of the current object.</value>
	long Size { get; }
}
