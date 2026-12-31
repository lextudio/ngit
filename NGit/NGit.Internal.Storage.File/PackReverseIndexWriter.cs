/*
 * Copyright (C) 2023, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Writes reverse index files conforming to the requested version.</summary>
/// <remarks>
/// The reverse index file format is specified at
/// https://git-scm.com/docs/pack-format#_pack_rev_files_have_the_format.
/// </remarks>
public abstract class PackReverseIndexWriter {
	/// <summary>Stream to write contents to while maintaining a checksum.</summary>
	protected internal readonly DigestOutputStream @out;

	/// <summary>Stream to write primitive type contents to while maintaining a checksum.</summary>
	protected internal readonly DataOutput dataOutput;

	[Sharpen.JavaName("DEFAULT_VERSION")] private const int DefaultVersion = IPackReverseIndex.Version1;

	/// <summary>
	/// Construct the components of a PackReverseIndexWriter that are shared
	/// between subclasses.
	/// </summary>
	/// <param name="dst">the OutputStream that the instance will write contents to</param>
	protected internal PackReverseIndexWriter(OutputStream dst) {
		@out = new DigestOutputStream(dst is BufferedOutputStream ? dst : new BufferedOutputStream(dst), Constants.NewMessageDigest());
		dataOutput = new SimpleDataOutput(@out);
	}

	/// <summary>Create a writer instance for the default file format version.</summary>
	/// <param name="dst">the OutputStream that contents will be written to</param>
	/// <returns>the new writer instance</returns>
	public static PackReverseIndexWriter CreateWriter(OutputStream dst) {
		return CreateWriter(dst, DefaultVersion);
	}

	/// <summary>Create a writer instance for the specified file format version.</summary>
	/// <param name="dst">the OutputStream that contents will be written to</param>
	/// <param name="version">the reverse index format version to write contents as</param>
	/// <returns>the new writer instance</returns>
	public static PackReverseIndexWriter CreateWriter(OutputStream dst, int version) {
		if (version == IPackReverseIndex.Version1) {
			return new PackReverseIndexWriterV1(dst);
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unsupportedPackReverseIndexVersion, Integer.ToString(version)));
	}

	/// <summary>Write the contents of a reverse index file for the given objects.</summary>
	/// <param name="objectsByIndexPos">
	/// the objects whose forward index file positions should be
	///            written, sorted by forward index file position (currently SHA1
	///            ordering)
	/// </param>
	/// <param name="packChecksum">the checksum of the corresponding pack file</param>
	/// <exception cref="System.IO.IOException">if writing the output fails</exception>
	public virtual void Write<T0_>(List<T0_> objectsByIndexPos, byte[] packChecksum) where T0_ : PackedObjectInfo {
		WriteHeader();
		WriteBody(objectsByIndexPos);
		WriteFooter(packChecksum);
		@out.Flush();
	}

	/// <summary>
	/// Write the header of a reverse index file, usually the magic bytes and the
	/// file format version.
	/// </summary>
	/// <exception cref="System.IO.IOException">if writing the output fails</exception>
	protected internal abstract void WriteHeader();

	/// <summary>
	/// Write the body of a reverse index file, usually the forward index
	/// positions of the given objects, sorted by those objects' pack file
	/// offsets.
	/// </summary>
	/// <param name="objectsSortedByIndexPosition">
	/// the objects whose forward index file positions should be
	///            written, sorted by forward index file position; not modified
	///            during method
	/// </param>
	/// <exception cref="System.IO.IOException">if writing the output fails</exception>
	protected internal abstract void WriteBody<T0_>(List<T0_> objectsSortedByIndexPosition) where T0_ : PackedObjectInfo;

	private void WriteFooter(byte[] packChecksum) {
		@out.Write(packChecksum);
		byte[] selfChecksum = @out.GetMessageDigest().Digest();
		@out.Write(selfChecksum);
	}
}
