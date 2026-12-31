/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;

/// <summary>
/// Describes a pack file
/// <see cref="IObjectReuseAsIs"/> can append
/// onto a stream.
/// </summary>
public abstract class CachedPack {
	/// <summary>Get the number of objects in this pack.</summary>
	/// <value>the total object count for the pack.</value>
	/// <exception cref="System.IO.IOException">if the object count cannot be read.</exception>
	public abstract long ObjectCount { get; }

	/// <summary>Get the number of delta objects stored in this pack.</summary>
	/// <value>
	/// the number of deltas; 0 if the number is not known or there are
	///         no deltas.
	/// </value>
	/// <exception cref="System.IO.IOException">if the delta count cannot be read.</exception>
	/// <remarks>
	/// <para>
	/// This is an optional method, not every cached pack storage system knows
	/// the precise number of deltas stored within the pack. This number must be
	/// smaller than <see cref="CachedPack.ObjectCount"/> as deltas are not supposed to span
	/// across pack files.
	/// </para><para>
	/// This method must be fast, if the only way to determine delta counts is to
	/// scan the pack file's contents one object at a time, implementors should
	/// return 0 and avoid the high cost of the scan.</para>
	/// </remarks>
	public virtual long DeltaCount => 0;

	/// <summary>Determine if this pack contains the object representation given.</summary>
	/// <param name="obj">the object being packed. Can be used as an ObjectId.</param>
	/// <param name="rep">
	/// representation from the
	///            <see cref="IObjectReuseAsIs"/>
	///            instance that originally supplied this CachedPack.
	/// </param>
	/// <returns>true if this pack contains this object.</returns>
	/// <remarks>
	/// <para>
	/// PackWriter uses this method during the finding sources phase to prune
	/// away any objects from the leading thin-pack that already appear within
	/// this pack and should not be sent twice.
	/// </para><para>
	/// Implementors are strongly encouraged to rely on looking at <c>rep</c>
	/// only and using its internal state to decide if this object is within this
	/// pack. Implementors should ensure a representation from this cached pack
	/// is tested as part of
	/// <see cref="IObjectReuseAsIs.SelectObjectRepresentation"/>
	/// , ensuring this method would eventually return true if the object would
	/// be included by this cached pack.</para>
	/// </remarks>
	public abstract bool HasObject(ObjectToPack obj, StoredObjectRepresentation rep);
}
