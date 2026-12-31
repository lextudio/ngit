/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IPackIndexWriter = NGit.Internal.Storage.Pack.IPackIndexWriter;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>
/// Creates a table of contents to support random access by
/// <see cref="Pack"/>.
/// </summary>
/// <remarks>
/// Pack index files (the <c>.idx</c> suffix in a pack file pair) provides
/// random access to any object in the pack by associating an ObjectId to the
/// byte offset within the pack where the object's data can be read.
/// </remarks>
public abstract class BasePackIndexWriter : IPackIndexWriter {
	/// <summary>Magic constant indicating post-version 1 format.</summary>
	[Sharpen.JavaName("TOC")] protected internal static readonly byte[] Toc = new byte[] { unchecked((byte)(-1)), unchecked((byte)('t')), unchecked((byte)('O')), unchecked((byte)('c')) };

	/// <summary>Create a new writer for the oldest (most widely understood) format.</summary>
	/// <param name="dst">
	/// the stream the index data will be written to. If not already
	///            buffered it will be automatically wrapped in a buffered
	///            stream. Callers are always responsible for closing the stream.
	/// </param>
	/// <param name="objs">
	/// the objects the caller needs to store in the index. Entries
	///            will be examined until a format can be conclusively selected.
	/// </param>
	/// <returns>
	/// a new writer to output an index file of the requested format to
	///         the supplied stream.
	/// </returns>
	/// <exception cref="System.ArgumentException">
	/// no recognized pack index version can support the supplied
	///             objects. This is likely a bug in the implementation.
	/// </exception>
	/// <seealso cref="BasePackIndexWriter.OldestPossibleFormat"/>
	/// <remarks>
	/// <para>
	/// This method selects an index format that can accurate describe the
	/// supplied objects and that will be the most compatible format with older
	/// Git implementations.
	/// </para><para>
	/// Index version 1 is widely recognized by all Git implementations, but
	/// index version 2 (and later) is not as well recognized as it was
	/// introduced more than a year later. Index version 1 can only be used if
	/// the resulting pack file is under 4 gigabytes in size; packs larger than
	/// that limit must use index version 2.</para>
	/// </remarks>
	public static IPackIndexWriter CreateOldestPossible<T0_>(OutputStream dst, List<T0_> objs) where T0_ : PackedObjectInfo {
		return CreateVersion(dst, OldestPossibleFormat(objs));
	}

	/// <summary>Return the oldest (most widely understood) index format.</summary>
	/// <param name="objs">
	/// the objects the caller needs to store in the index. Entries
	///            will be examined until a format can be conclusively selected.
	/// </param>
	/// <returns>the index format.</returns>
	/// <exception cref="System.ArgumentException">
	/// no recognized pack index version can support the supplied
	///             objects. This is likely a bug in the implementation.
	/// </exception>
	/// <remarks>
	/// <para>
	/// This method selects an index format that can accurate describe the
	/// supplied objects and that will be the most compatible format with older
	/// Git implementations.
	/// </para><para>
	/// Index version 1 is widely recognized by all Git implementations, but
	/// index version 2 (and later) is not as well recognized as it was
	/// introduced more than a year later. Index version 1 can only be used if
	/// the resulting pack file is under 4 gigabytes in size; packs larger than
	/// that limit must use index version 2.</para>
	/// </remarks>
	public static int OldestPossibleFormat<T0_>(List<T0_> objs) where T0_ : PackedObjectInfo {
		foreach (PackedObjectInfo oe in objs) {
			if (!PackIndexWriterV1.CanStore(oe)) {
				return 2;
			}
		}
		return 1;
	}

	/// <summary>Create a new writer instance for a specific index format version.</summary>
	/// <param name="dst">
	/// the stream the index data will be written to. If not already
	///            buffered it will be automatically wrapped in a buffered
	///            stream. Callers are always responsible for closing the stream.
	/// </param>
	/// <param name="version">
	/// index format version number required by the caller. Exactly
	///            this formatted version will be written.
	/// </param>
	/// <returns>
	/// a new writer to output an index file of the requested format to
	///         the supplied stream.
	/// </returns>
	/// <exception cref="System.ArgumentException">
	/// the version requested is not supported by this
	///             implementation.
	/// </exception>
	public static IPackIndexWriter CreateVersion(OutputStream dst, int version) {
		switch (version) {
		case 1:
			return new PackIndexWriterV1(dst);
		case 2:
			return new PackIndexWriterV2(dst);
		default:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unsupportedPackIndexVersion, Integer.ValueOf(version)));
		}
	}

	/// <summary>The index data stream we are responsible for creating.</summary>
	protected internal readonly DigestOutputStream @out;

	/// <summary>A temporary buffer for use during IO to {link #out}.</summary>
	protected internal readonly byte[] tmp;

	/// <summary>The entries this writer must pack.</summary>
	protected internal List<PackedObjectInfo> entries;

	/// <summary>SHA-1 checksum for the entire pack data.</summary>
	protected internal byte[] packChecksum;

	/// <summary>Create a new writer instance.</summary>
	/// <param name="dst">
	/// the stream this instance outputs to. If not already buffered
	///            it will be automatically wrapped in a buffered stream.
	/// </param>
	protected internal BasePackIndexWriter(OutputStream dst) {
		@out = new DigestOutputStream(dst is BufferedOutputStream ? dst : new BufferedOutputStream(dst), Constants.NewMessageDigest());
		tmp = new byte[4 + Constants.ObjectIdLength];
	}

	/// <summary>Write all object entries to the index stream.</summary>
	/// <param name="toStore">
	/// sorted list of objects to store in the index. The caller must
	///            have previously sorted the list using
	///            <see cref="PackedObjectInfo"/>'s native
	///            <c>java.lang.Comparable</c> implementation.
	/// </param>
	/// <param name="packDataChecksum">
	/// checksum signature of the entire pack data content. This is
	///            traditionally the last 20 bytes of the pack file's own stream.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// an error occurred while writing to the output stream, or this
	///             index format cannot store the object data supplied.
	/// </exception>
	/// <remarks>
	/// After writing the stream passed to the factory is flushed but remains
	/// open. Callers are always responsible for closing the output stream.
	/// </remarks>
	public virtual void Write<T0_>(List<T0_> toStore, byte[] packDataChecksum) where T0_ : PackedObjectInfo {
		entries = Collections.ListOf<PackedObjectInfo>(toStore);
		packChecksum = packDataChecksum;
		WriteImpl();
		@out.Flush();
	}

	/// <summary>Writes the index file to <see cref="BasePackIndexWriter.@out"/>.</summary>
	/// <exception cref="System.IO.IOException">
	/// an error occurred while writing to the output stream, or this
	///             index format cannot store the object data supplied.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Implementations should go something like:
	///
	/// <code>
	/// writeFanOutTable();
	/// for (final PackedObjectInfo po : entries)
	/// 	writeOneEntry(po);
	/// writeChecksumFooter();
	/// </code>
	///
	/// </para><para>
	/// Where the logic for <c>writeOneEntry</c> is specific to the index
	/// format in use. Additional headers/footers may be used if necessary and
	/// the <see cref="BasePackIndexWriter.entries"/> collection may be iterated over more than once if
	/// necessary. Implementors therefore have complete control over the data.</para>
	/// </remarks>
	protected internal abstract void WriteImpl();

	/// <summary>Output the version 2 (and later) TOC header, with version number.</summary>
	/// <param name="version">version number of this index format being written.</param>
	/// <exception cref="System.IO.IOException">an error occurred while writing to the output stream.</exception>
	/// <remarks>
	/// Post version 1 all index files start with a TOC header that makes the
	/// file an invalid version 1 file, and then includes the version number.
	/// This header is necessary to recognize a version 1 from a version 2
	/// formatted index.
	/// </remarks>
	protected internal virtual void WriteTOC(int version) {
		@out.Write(Toc);
		NB.EncodeInt32(tmp, 0, version);
		@out.Write(tmp, 0, 4);
	}

	/// <summary>Output the standard 256 entry first-level fan-out table.</summary>
	/// <exception cref="System.IO.IOException">an error occurred while writing to the output stream.</exception>
	/// <remarks>
	/// The fan-out table is 4 KB in size, holding 256 32-bit unsigned integer
	/// counts. Each count represents the number of objects within this index
	/// whose <see cref="AnyObjectId.FirstByte"/> matches the
	/// count's position in the fan-out table.
	/// </remarks>
	protected internal virtual void WriteFanOutTable() {
		int[] fanout = new int[256];
		foreach (PackedObjectInfo po in entries) {
			fanout[po.FirstByte & 0xff]++;
		}
		for (int i = 1; i < 256; i++) {
			fanout[i] += fanout[i - 1];
		}
		foreach (int n in fanout) {
			NB.EncodeInt32(tmp, 0, n);
			@out.Write(tmp, 0, 4);
		}
	}

	/// <summary>Output the standard two-checksum index footer.</summary>
	/// <exception cref="System.IO.IOException">an error occurred while writing to the output stream.</exception>
	/// <remarks>
	/// <para>
	/// The standard footer contains two checksums (20 byte SHA-1 values):
	/// </para><list type="number">
	/// <item><description>Pack data checksum - taken from the last 20 bytes of the pack file.</description></item>
	/// <item><description>Index data checksum - checksum of all index bytes written, including
	/// the pack data checksum above.</description></item>
	/// </list>
	/// </remarks>
	protected internal virtual void WriteChecksumFooter() {
		@out.Write(packChecksum);
		@out.On(false);
		@out.Write(@out.GetMessageDigest().Digest());
	}
}
