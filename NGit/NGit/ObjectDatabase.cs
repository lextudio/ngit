/*
 * Copyright (C) 2009, 2022 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>Abstraction of arbitrary object storage.</summary>
/// <remarks>
/// An object database stores one or more Git objects, indexed by their unique
/// <see cref="ObjectId"/>.
/// </remarks>
public abstract class ObjectDatabase : AutoCloseable {
	private static readonly Set<ObjectId> shallowCommits = Collections.EmptySet<ObjectId>();

	/// <summary>Initialize a new database instance for access.</summary>
	protected internal ObjectDatabase() {
		// Protected to force extension.
	}

	/// <summary>Does this database exist yet?</summary>
	/// <returns>
	/// true if this database is already created; false if the caller
	///         should invoke <see cref="ObjectDatabase.Create"/> to create this database location.
	/// </returns>
	public virtual bool Exists() {
		return true;
	}

	/// <summary>Initialize a new object database at this location.</summary>
	/// <exception cref="System.IO.IOException">the database could not be created.</exception>
	public virtual void Create() {
		// Assume no action is required.
	}

	/// <summary>Create a new <c>ObjectInserter</c> to insert new objects.</summary>
	/// <returns>writer the caller can use to create objects in this database.</returns>
	/// <remarks>
	/// The returned inserter is not itself thread-safe, but multiple concurrent
	/// inserter instances created from the same <c>ObjectDatabase</c> must be
	/// thread-safe.
	/// </remarks>
	public abstract ObjectInserter NewInserter();

	/// <summary>Create a new <c>ObjectReader</c> to read existing objects.</summary>
	/// <returns>reader the caller can use to load objects from this database.</returns>
	/// <remarks>
	/// The returned reader is not itself thread-safe, but multiple concurrent
	/// reader instances created from the same <c>ObjectDatabase</c> must be
	/// thread-safe.
	/// </remarks>
	public abstract ObjectReader NewReader();

	/// <summary>Get the shallow commits of the current repository</summary>
	/// <value>the shallow commits of the current repository</value>
	/// <exception cref="System.IO.IOException">the database could not be read</exception>
	public virtual Set<ObjectId> ShallowCommits {
		get {
			return shallowCommits;
		}
		set {
			if (!value.IsEmpty()) {
				throw new System.NotSupportedException("Shallow commits expected to be empty.");
				//$NON-NLS-1$
			}
		}
	}

	/// <summary>Close any resources held by this database.</summary>
	public abstract void Close();

	/// <summary>Does the requested object exist in this database?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <returns>true if the specified object is stored in this database.</returns>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This is a one-shot call interface which may be faster than allocating a
	/// <see cref="ObjectDatabase.NewReader"/> to perform the lookup.
	/// </remarks>
	public virtual bool Has(AnyObjectId objectId) {
		using (ObjectReader or = NewReader())
		{
			return or.Has(objectId);
		}
	}

	/// <summary>Open an object from this database.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <returns>a <see cref="ObjectLoader"/> for accessing the object.</returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This is a one-shot call interface which may be faster than allocating a
	/// <see cref="ObjectDatabase.NewReader"/> to perform the lookup.
	/// </remarks>
	public virtual ObjectLoader Open(AnyObjectId objectId) {
		return Open(objectId, ObjectReader.OBJ_ANY);
	}

	/// <summary>Open an object from this database.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.OBJ_BLOB"/>;
	///            <see cref="ObjectReader.OBJ_ANY"/> if the
	///            object type is not known, or does not matter to the caller.
	/// </param>
	/// <returns>
	/// a <see cref="ObjectLoader"/> for accessing the
	///         object.
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This is a one-shot call interface which may be faster than allocating a
	/// <see cref="ObjectDatabase.NewReader"/> to perform the lookup.
	/// </remarks>
	public virtual ObjectLoader Open(AnyObjectId objectId, int typeHint) {
		using (ObjectReader or = NewReader())
		{
			return or.Open(objectId, typeHint);
		}
	}

	/// <summary>
	/// Create a new cached database instance over this database. This instance might
	/// optimize queries by caching some information about database. So some modifications
	/// done after instance creation might fail to be noticed.
	/// </summary>
	/// <returns>new cached database instance</returns>
	public virtual ObjectDatabase NewCachedDatabase() {
		return this;
	}

	/// <summary>
	/// Get a quick, rough count of objects in this repository. Ignores loose
	/// objects. Returns <c>-1</c> if an exception occurs.
	/// </summary>
	/// <value>
	/// quick, rough count of objects in this repository, <c>-1</c> if
	///         an exception occurs
	/// </value>
	public abstract long ApproximateObjectCount { get; }
}
