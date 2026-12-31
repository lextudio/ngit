/*
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IO = NGit.Util.IO;
using IObjectIdSet = NGit.IObjectIdSet;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;
using UnsupportedPackIndexVersionException = NGit.Errors.UnsupportedPackIndexVersionException;

/// <summary>
/// Access path to locate objects by <see cref="ObjectId"/> in a
/// <see cref="Pack"/>.
/// </summary>
/// <remarks>
/// Indexes are strictly redundant information in that we can rebuild all of the
/// data held in the index file from the on disk representation of the pack file
/// itself, but it is faster to access for random requests because data is stored
/// by ObjectId.
/// </remarks>
[Sharpen.JavaName("PackIndex")]
public interface IPackIndex : Iterable<IPackIndex.MutableEntry>, IObjectIdSet {
	/// <summary>Open an existing pack <c>.idx</c> file for reading.</summary>
	/// <param name="idxFile">existing pack .idx to read.</param>
	/// <returns>access implementation for the requested file.</returns>
	/// <exception cref="System.IO.FileNotFoundException">the file does not exist.</exception>
	/// <exception cref="System.IO.IOException">
	/// the file exists but could not be read due to security errors,
	///             unrecognized data version, or unexpected data corruption.
	/// </exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static IPackIndex Open(File idxFile) {
		try {
			using (SilentFileInputStream fd = new SilentFileInputStream(idxFile))
			{
				return IPackIndex.Read(fd);
			}
		}
		catch (System.IO.FileNotFoundException e) {
			throw e;
		}
		catch (System.IO.IOException ioe) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadablePackIndex, idxFile.GetAbsolutePath()), ioe);
		}
	}

	/// <summary>Read an existing pack index file from a buffered stream.</summary>
	/// <param name="fd">
	/// stream to read the index file from. The stream must be
	///            buffered as some small IOs are performed against the stream.
	///            The caller is responsible for closing the stream.
	/// </param>
	/// <returns>a copy of the index in-memory.</returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <exception cref="CorruptObjectException">the stream does not contain a valid pack index.</exception>
	/// <remarks>
	/// The format of the file will be automatically detected and a proper access
	/// implementation for that format will be constructed and returned to the
	/// caller. The file may or may not be held open by the returned instance.
	/// </remarks>
	public static IPackIndex Read(InputStream fd) {
		byte[] hdr = new byte[8];
		IO.ReadFully(fd, hdr, 0, hdr.Length);
		if (IPackIndex.IsTOC(hdr)) {
			int v = NB.DecodeInt32(hdr, 4);
			switch (v) {
			case 2:
				return new PackIndexV2(fd);
			default:
				throw new UnsupportedPackIndexVersionException(v);
			}
		}
		return new PackIndexV1(fd, hdr);
	}

	private static bool IsTOC(byte[] h) {
		byte[] toc = BasePackIndexWriter.Toc;
		for (int i = 0; i < toc.Length; i++) {
			if (h[i] != toc[i]) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Determine if an object is contained within the pack file.</summary>
	/// <param name="id">the object to look for. Must not be null.</param>
	/// <returns>true if the object is listed in this index; false otherwise.</returns>
	bool HasObject(AnyObjectId id) {
		return FindOffset(id) != -1;
	}

	bool Contains(AnyObjectId id) {
		return FindOffset(id) != -1;
	}

	/// <summary>Obtain the total number of objects described by this index.</summary>
	/// <returns>
	/// number of objects in this index, and likewise in the associated
	///         pack that this index was generated from.
	/// </returns>
	long GetObjectCount();

	/// <summary>Obtain the total number of objects needing 64 bit offsets.</summary>
	/// <value>
	/// number of objects in this index using a 64 bit offset; that is an
	///         object positioned after the 2 GB position within the file.
	/// </value>
	long Offset64Count { get; }

	/// <summary>Get ObjectId for the n-th object entry returned by <c>iterator()</c>.</summary>
	/// <param name="nthPosition">
	/// position within the traversal of <c>iterator()</c> that the
	///            caller needs the object for. The first returned
	///            <see cref="IPackIndex.MutableEntry"/>
	///            is 0, the second is 1, etc.
	/// </param>
	/// <returns>the ObjectId for the corresponding entry.</returns>
	/// <remarks>
	/// This method is a constant-time replacement for the following loop:
	///
	/// <code>
	/// Iterator&lt;MutableEntry&gt; eItr = index.iterator();
	/// int curPosition = 0;
	/// while (eItr.hasNext() &amp;&amp; curPosition++ &lt; nthPosition)
	/// 	eItr.next();
	/// ObjectId result = eItr.next().toObjectId();
	/// </code>
	/// </remarks>
	ObjectId GetObjectId(long nthPosition);

	/// <summary>Get ObjectId for the n-th object entry returned by <c>iterator()</c>.</summary>
	/// <param name="nthPosition">
	/// unsigned 32 bit position within the traversal of
	///            <c>iterator()</c> that the caller needs the object for. The
	///            first returned
	///            <see cref="IPackIndex.MutableEntry"/>
	///            is 0, the second is 1, etc. Positions past 2**31-1 are
	///            negative, but still valid.
	/// </param>
	/// <returns>the ObjectId for the corresponding entry.</returns>
	/// <remarks>
	/// This method is a constant-time replacement for the following loop:
	///
	/// <code>
	/// Iterator&lt;MutableEntry&gt; eItr = index.iterator();
	/// int curPosition = 0;
	/// while (eItr.hasNext() &amp;&amp; curPosition++ &lt; nthPosition)
	/// 	eItr.next();
	/// ObjectId result = eItr.next().toObjectId();
	/// </code>
	/// </remarks>
	ObjectId GetObjectId(int nthPosition) {
		if (nthPosition >= 0) {
			return GetObjectId((long)nthPosition);
		}
		int u31 = nthPosition >>> 1;
		int one = nthPosition & 1;
		return GetObjectId(((long)u31) << 1 | one);
	}

	/// <summary>
	/// Get offset in a pack for the n-th object entry returned by
	/// <c>iterator()</c>.
	/// </summary>
	/// <param name="nthPosition">
	/// unsigned 32 bit position within the traversal of
	///            <c>iterator()</c> for which the caller needs the offset. The
	///            first returned <see cref="IPackIndex.MutableEntry"/> is 0, the second is 1,
	///            etc. Positions past 2**31-1 are negative, but still valid.
	/// </param>
	/// <returns>the offset in a pack for the corresponding entry.</returns>
	long GetOffset(long nthPosition);

	/// <summary>Locate the file offset position for the requested object.</summary>
	/// <param name="objId">name of the object to locate within the pack.</param>
	/// <returns>
	/// offset of the object's header and compressed content; -1 if the
	///         object does not exist in this index and is thus not stored in the
	///         associated pack.
	/// </returns>
	long FindOffset(AnyObjectId objId);

	/// <summary>Locate the position of this id in the list of object-ids in the index</summary>
	/// <param name="objId">name of the object to locate within the index</param>
	/// <returns>
	/// position of the object-id in the lexicographically ordered list
	///         of ids stored in this index; -1 if the object does not exist in
	///         this index and is thus not stored in the associated pack.
	/// </returns>
	int FindPosition(AnyObjectId objId);

	/// <summary>
	/// Retrieve stored CRC32 checksum of the requested object raw-data
	/// (including header).
	/// </summary>
	/// <param name="objId">id of object to look for</param>
	/// <returns>CRC32 checksum of specified object (at 32 less significant bits)</returns>
	/// <exception cref="MissingObjectException">when requested ObjectId was not found in this index</exception>
	/// <exception cref="System.NotSupportedException">when this index doesn't support CRC32 checksum</exception>
	long FindCRC32(AnyObjectId objId);

	/// <summary>Check whether this index supports (has) CRC32 checksums for objects.</summary>
	/// <returns>true if CRC32 is stored, false otherwise</returns>
	bool HasCRC32Support();

	/// <summary>Find objects matching the prefix abbreviation.</summary>
	/// <param name="matches">
	/// set to add any located ObjectIds to. This is an output
	///            parameter.
	/// </param>
	/// <param name="id">prefix to search for.</param>
	/// <param name="matchLimit">
	/// maximum number of results to return. At most this many
	///            ObjectIds should be added to matches before returning.
	/// </param>
	/// <exception cref="System.IO.IOException">the index cannot be read.</exception>
	void Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit);

	/// <summary>Get pack checksum</summary>
	/// <value>the checksum of the pack; caller must not modify it</value>
	byte[] Checksum { get; }

	/// <summary>Estimate the size of the in-memory representation of this index.</summary>
	/// <returns>estimated size of this pack index in memory, in bytes</returns>
	long GetMemorySize() {
		return (Constants.ObjectIdLength + 8L) * GetObjectCount() + 8L * Offset64Count;
	}

	/// <summary>
	/// Represent mutable entry of pack index consisting of object id and offset
	/// in pack (both mutable).
	/// </summary>
	public class MutableEntry {
		/// <summary>Buffer of the ObjectId visited by the EntriesIterator.</summary>
		internal readonly MutableObjectId idBuffer = new MutableObjectId();

		/// <summary>Offset into the packfile of the current object.</summary>
		internal long offset;

		/// <summary>Returns offset for this index object entry</summary>
		/// <value>offset of this object in a pack file</value>
		public virtual long Offset => offset;

		/// <summary>Get hex string representation of the entry's object id</summary>
		/// <returns>hex string describing the object id of this entry.</returns>
		public virtual string Name() {
			return idBuffer.Name();
		}

		/// <summary>Create a copy of the object id</summary>
		/// <returns>a copy of the object id.</returns>
		public virtual ObjectId ToObjectId() {
			return idBuffer.ToObjectId();
		}

		/// <summary>Clone the entry</summary>
		/// <returns>a complete copy of this entry, that won't modify</returns>
		public virtual IPackIndex.MutableEntry CloneEntry() {
			IPackIndex.MutableEntry r = new IPackIndex.MutableEntry();
			r.idBuffer.FromObjectId(idBuffer);
			r.offset = offset;
			return r;
		}

		/// <summary>
		/// Similar to <c>Comparable.compareTo(Object)</c>, using only the
		/// object id in the entry.
		/// </summary>
		/// <param name="other">Another mutable entry (probably from another index)</param>
		/// <returns>
		/// a negative integer, zero, or a positive integer as this
		///         object is less than, equal to, or greater than the specified
		///         object.
		/// </returns>
		public virtual int CompareBySha1To(IPackIndex.MutableEntry other) {
			return idBuffer.CompareTo(other.idBuffer);
		}

		/// <summary>Copy the current ObjectId to dest</summary>
		/// <param name="dest">destination for the object id</param>
		/// <remarks>
		/// Like <see cref="IPackIndex.MutableEntry.ToObjectId"/>, but reusing the destination instead of
		/// creating a new ObjectId instance.
		/// </remarks>
		public virtual void CopyOidTo(MutableObjectId dest) {
			dest.FromObjectId(idBuffer);
		}
	}

	/// <summary>Base implementation of the iterator over index entries.</summary>
	public abstract class EntriesIterator : global::Sharpen.Iterator<IPackIndex.MutableEntry> {
		internal readonly long objectCount;

		internal readonly IPackIndex.MutableEntry entry = new IPackIndex.MutableEntry();

		/// <summary>Counts number of entries accessed so far.</summary>
		internal long returnedNumber = 0;

		/// <summary>Construct an iterator that can move objectCount times forward.</summary>
		/// <param name="objectCount">the number of objects in the PackFile.</param>
		protected internal EntriesIterator(long objectCount) {
			this.objectCount = objectCount;
		}

		public virtual bool HasNext() {
			return returnedNumber < objectCount;
		}

		/// <summary>
		/// Implementation must update <c>returnedNumber</c> before returning
		/// element.
		/// </summary>
		public virtual IPackIndex.MutableEntry Next() {
			ReadNext();
			returnedNumber++;
			return entry;
		}

		/// <summary>Used by subclasses to load the next entry into the MutableEntry.</summary>
		/// <remarks>
		/// Subclasses are expected to populate the entry with
		/// <see cref="IPackIndex.EntriesIterator.SetIdBuffer"/> and <see cref="IPackIndex.EntriesIterator.SetOffset"/>.
		/// </remarks>
		protected internal abstract void ReadNext();

		/// <summary>
		/// Copies to the entry an <see cref="ObjectId"/> from the int buffer and
		/// position idx
		/// </summary>
		/// <param name="raw">the raw data</param>
		/// <param name="idx">the index into <c>raw</c></param>
		protected internal virtual void SetIdBuffer(int[] raw, int idx) {
			entry.idBuffer.FromRaw(raw, idx);
		}

		/// <summary>
		/// Copies to the entry an <see cref="ObjectId"/> from the byte array at
		/// position idx.
		/// </summary>
		/// <param name="raw">the raw data</param>
		/// <param name="idx">the index into <c>raw</c></param>
		protected internal virtual void SetIdBuffer(byte[] raw, int idx) {
			entry.idBuffer.FromRaw(raw, idx);
		}

		/// <summary>Sets the <c>offset</c> to the entry</summary>
		/// <param name="offset">the offset in the pack file</param>
		protected internal virtual void SetOffset(long offset) {
			entry.offset = offset;
		}

		public virtual void Remove() {
			throw new System.NotSupportedException();
		}
	}

	bool IObjectIdSet.Contains(AnyObjectId a0) {
		return Contains(a0);
	}
}
