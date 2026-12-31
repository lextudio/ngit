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
/// Queue to open objects asynchronously.
///
/// A queue may perform background decompression of objects and supply them
/// (possibly out-of-order) to the application.
/// </summary>
/// <typeparam name="T">type of identifier supplied to the call that made the queue.</typeparam>
[Sharpen.JavaName("AsyncObjectLoaderQueue")]
public interface IAsyncObjectLoaderQueue<out T> : IAsyncOperation where T : global::NGit.ObjectId {
	/// <summary>
	/// Position this queue onto the next available result.
	///
	/// Even if this method returns true, <see cref="IAsyncObjectLoaderQueue{T}.Open"/> may still throw
	/// <see cref="MissingObjectException"/> if the underlying
	/// object database was concurrently modified and the current object is no
	/// longer available.
	/// </summary>
	/// <returns>
	/// true if there is a result available; false if the queue has
	///         finished its input iteration.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// the object does not exist. If the implementation is retaining
	///             the application's objects <see cref="IAsyncObjectLoaderQueue{T}.Current"/> will be the
	///             current object that is missing. There may be more results
	///             still available, so the caller should continue invoking next
	///             to examine another result.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	bool Next();

	/// <summary>Get the current object, null if the implementation lost track.</summary>
	/// <value>
	/// the current object, null if the implementation lost track.
	///         Implementations may for performance reasons discard the caller's
	///         ObjectId and provider their own through <see cref="IAsyncObjectLoaderQueue{T}.ObjectId"/>.
	/// </value>
	T Current { get; }

	/// <summary>Get the ObjectId of the current object. Never null.</summary>
	/// <value>the ObjectId of the current object. Never null.</value>
	global::NGit.ObjectId ObjectId { get; }

	/// <summary>
	/// Obtain a loader to read the object.
	///
	/// This method can only be invoked once per result
	///
	/// Due to race conditions with a concurrent modification of the underlying
	/// object database, an object may be unavailable when this method is
	/// invoked, even though next returned successfully.
	/// </summary>
	/// <returns>the ObjectLoader to read this object. Never null.</returns>
	/// <exception cref="MissingObjectException">
	/// the object does not exist. If the implementation is retaining
	///             the application's objects <see cref="IAsyncObjectLoaderQueue{T}.Current"/> will be the
	///             current object that is missing. There may be more results
	///             still available, so the caller should continue invoking next
	///             to examine another result.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	ObjectLoader Open();
}
