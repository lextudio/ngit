/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using IBitmapIndex = NGit.IBitmapIndex;
using IProgressMonitor = NGit.IProgressMonitor;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectReader = NGit.ObjectReader;
using StoredObjectRepresentationNotAvailableException = NGit.Errors.StoredObjectRepresentationNotAvailableException;

/// <summary>
/// Extension of <see cref="ObjectReader"/> that supports reusing
/// objects in packs.
/// </summary>
/// <remarks>
/// <c>ObjectReader</c> implementations may also optionally implement this
/// interface to support
/// <see cref="PackWriter"/> with a means of
/// copying an object that is already in pack encoding format directly into the
/// output stream, without incurring decompression and recompression overheads.
/// </remarks>
[Sharpen.JavaName("ObjectReuseAsIs")]
public interface IObjectReuseAsIs {
	/// <summary>Allocate a new <c>PackWriter</c> state structure for an object.</summary>
	/// <param name="objectId">the id of the object that will be packed.</param>
	/// <param name="type">the Git type of the object that will be packed.</param>
	/// <returns>a new instance for this object.</returns>
	/// <remarks>
	/// <see cref="PackWriter"/> allocates these
	/// objects to keep track of the per-object state, and how to load the
	/// objects efficiently into the generated stream. Implementers may subclass
	/// this type with additional object state, such as to remember what file and
	/// offset contains the object's pack encoded data.
	/// </remarks>
	ObjectToPack NewObjectToPack(AnyObjectId objectId, int type);

	/// <summary>Select the best object representation for a packer.</summary>
	/// <param name="packer">the packer that will write the object in the near future.</param>
	/// <param name="monitor">
	/// progress monitor, implementation should update the monitor
	///            once for each item in the iteration when selection is done.
	/// </param>
	/// <param name="objects">the objects that are being packed.</param>
	/// <exception cref="MissingObjectException">
	/// there is no representation available for the object, as it is
	///             no longer in the repository. Packing will abort.
	/// </exception>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed. Packing will abort.</exception>
	/// <remarks>
	/// <para>
	/// Implementations should iterate through all available representations of
	/// an object, and pass them in turn to the PackWriter though
	/// <see cref="PackWriter.Select"/>
	/// so the writer can select the most suitable representation to reuse into
	/// the output stream.
	/// </para><para>
	/// If the implementation returns CachedPack from
	/// <see cref="IObjectReuseAsIs.GetCachedPacksAndUpdate"/> it must consider the
	/// representation of any object that is stored in any of the offered
	/// CachedPacks. PackWriter relies on this behavior to prune duplicate
	/// objects out of the pack stream when it selects a CachedPack and the
	/// object was also reached through the thin-pack enumeration.
	/// </para><para>
	/// The implementation may choose to consider multiple objects at once on
	/// concurrent threads, but must evaluate all representations of an object
	/// within the same thread.</para>
	/// </remarks>
	void SelectObjectRepresentation(PackWriter packer, IProgressMonitor monitor, Iterable<ObjectToPack> objects);

	/// <summary>
	/// Write objects to the pack stream in roughly the order given.
	///
	/// <c>PackWriter</c> invokes this method to write out one or more objects,
	/// in approximately the order specified by the iteration over the list. A
	/// simple implementation of this method would just iterate the list and
	/// output each object:
	/// </summary>
	/// <param name="out">the stream to write each object to.</param>
	/// <param name="list">
	/// the list of objects to write. Objects should be written in
	///            approximately this order. Implementors may resort the list
	///            elements in-place during writing if desired.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the stream cannot be written to, or one or more required
	///             objects cannot be accessed from the object database.
	/// </exception>
	/// <remarks>
	/// <code>
	/// for (ObjectToPack obj : list)
	///   out.writeObject(obj)
	/// </code>
	///
	/// However more sophisticated implementors may try to perform some (small)
	/// reordering to access objects that are stored close to each other at
	/// roughly the same time. Implementations may choose to write objects out of
	/// order, but this may increase pack file size due to using a larger header
	/// format to reach a delta base that is later in the stream. It may also
	/// reduce data locality for the reader, slowing down data access.
	///
	/// Invoking
	/// <see cref="PackOutputStream.WriteObject"/>
	/// will cause
	/// <see cref="IObjectReuseAsIs.CopyObjectAsIs"/> to be
	/// invoked recursively on <c>this</c> if the current object is scheduled
	/// for reuse.
	/// </remarks>
	void WriteObjects(PackOutputStream @out, List<ObjectToPack> list);

	/// <summary>Output a previously selected representation.</summary>
	/// <param name="out">stream the object should be written to.</param>
	/// <param name="otp">the object's saved representation information.</param>
	/// <param name="validate">
	/// if true the representation must be validated and not be
	///            corrupt before being reused. If false, validation may be
	///            skipped as it will be performed elsewhere in the processing
	///            pipeline.
	/// </param>
	/// <exception cref="StoredObjectRepresentationNotAvailableException">
	/// the previously selected representation is no longer
	///             available. If thrown before <c>out.writeHeader</c> the pack
	///             writer will try to find another representation, and write
	///             that one instead. If throw after <c>out.writeHeader</c>,
	///             packing will abort.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// the stream's write method threw an exception. Packing will
	///             abort.
	/// </exception>
	/// <remarks>
	/// <para>
	/// <c>PackWriter</c> invokes this method only if a representation
	/// previously given to it by <c>selectObjectRepresentation</c> was chosen
	/// for reuse into the output stream. The <c>otp</c> argument is an instance
	/// created by this reader's own <c>newObjectToPack</c>, and the
	/// representation data saved within it also originated from this reader.
	/// </para><para>
	/// Implementors must write the object header before copying the raw data to
	/// the output stream. The typical implementation is like:
	///
	/// <code>
	/// MyToPack mtp = (MyToPack) otp;
	/// byte[] raw;
	/// if (validate)
	/// 	 raw = validate(mtp); // throw SORNAE here, if at all
	/// else
	/// 	 raw = readFast(mtp);
	/// out.writeHeader(mtp, mtp.inflatedSize);
	/// out.write(raw);
	/// </code></para>
	/// </remarks>
	void CopyObjectAsIs(PackOutputStream @out, ObjectToPack otp, bool validate);

	/// <summary>Append an entire pack's contents onto the output stream.</summary>
	/// <param name="out">stream to append the pack onto.</param>
	/// <param name="pack">the cached pack to send.</param>
	/// <exception cref="System.IO.IOException">the pack cannot be read, or stream did not accept a write.</exception>
	/// <remarks>The entire pack, excluding its header and trailing footer is sent.</remarks>
	void CopyPackAsIs(PackOutputStream @out, CachedPack pack);

	/// <summary>
	/// Obtain the available cached packs that match the bitmap and update
	/// the bitmap by removing the items that are in the CachedPack.
	/// </summary>
	/// <param name="needBitmap">the bitmap that contains all of the objects the client wants.</param>
	/// <returns>the available cached packs.</returns>
	/// <exception cref="System.IO.IOException">
	/// the cached packs cannot be listed from the repository.
	///             Callers may choose to ignore this and continue as-if there
	///             were no cached packs.
	/// </exception>
	/// <remarks>
	/// A cached pack has known starting points and may be sent entirely as-is,
	/// with almost no effort on the sender's part.
	/// </remarks>
	Collection<CachedPack> GetCachedPacksAndUpdate(IBitmapIndex.IBitmapBuilder needBitmap);
}
