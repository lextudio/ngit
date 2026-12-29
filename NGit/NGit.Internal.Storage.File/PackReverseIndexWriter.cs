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

/*
 * Writes reverse index files conforming to the requested version.
 * <p>
 * The reverse index file format is specified at
 * https://git-scm.com/docs/pack-format#_pack_rev_files_have_the_format.
 */
public abstract class PackReverseIndexWriter {
	/*
	 * Stream to write contents to while maintaining a checksum.
	 */
	protected internal readonly DigestOutputStream @out;

	/*
	 * Stream to write primitive type contents to while maintaining a checksum.
	 */
	protected internal readonly DataOutput dataOutput;

	private const int DEFAULT_VERSION = PackReverseIndex.VERSION_1;

	/*
	 * Construct the components of a PackReverseIndexWriter that are shared
	 * between subclasses.
	 *
	 * @param dst
	 *            the OutputStream that the instance will write contents to
	 */
	protected internal PackReverseIndexWriter(OutputStream dst) {
		@out = new DigestOutputStream(dst is BufferedOutputStream ? dst : new BufferedOutputStream(dst), Constants.NewMessageDigest());
		dataOutput = new SimpleDataOutput(@out);
	}

	/*
	 * Create a writer instance for the default file format version.
	 *
	 * @param dst
	 *            the OutputStream that contents will be written to
	 * @return the new writer instance
	 */
	public static PackReverseIndexWriter CreateWriter(OutputStream dst) {
		return CreateWriter(dst, DEFAULT_VERSION);
	}

	/*
	 * Create a writer instance for the specified file format version.
	 *
	 * @param dst
	 *            the OutputStream that contents will be written to
	 * @param version
	 *            the reverse index format version to write contents as
	 * @return the new writer instance
	 */
	public static PackReverseIndexWriter CreateWriter(OutputStream dst, int version) {
		if (version == PackReverseIndex.VERSION_1) {
			return new PackReverseIndexWriterV1(dst);
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().unsupportedPackReverseIndexVersion, Integer.ToString(version)));
	}

	/*
	 * Write the contents of a reverse index file for the given objects.
	 *
	 * @param objectsByIndexPos
	 *            the objects whose forward index file positions should be
	 *            written, sorted by forward index file position (currently SHA1
	 *            ordering)
	 * @param packChecksum
	 *            the checksum of the corresponding pack file
	 * @throws IOException
	 *             if writing the output fails
	 */
	public virtual void Write<T0_>(List<T0_> objectsByIndexPos, byte[] packChecksum) where T0_ : PackedObjectInfo {
		WriteHeader();
		WriteBody(objectsByIndexPos);
		WriteFooter(packChecksum);
		@out.Flush();
	}

	/*
	 * Write the header of a reverse index file, usually the magic bytes and the
	 * file format version.
	 *
	 * @throws IOException
	 *             if writing the output fails
	 */
	protected internal abstract void WriteHeader();

	/*
	 * Write the body of a reverse index file, usually the forward index
	 * positions of the given objects, sorted by those objects' pack file
	 * offsets.
	 *
	 * @param objectsSortedByIndexPosition
	 *            the objects whose forward index file positions should be
	 *            written, sorted by forward index file position; not modified
	 *            during method
	 * @throws IOException
	 *             if writing the output fails
	 */
	protected internal abstract void WriteBody<T0_>(List<T0_> objectsSortedByIndexPosition) where T0_ : PackedObjectInfo;

	private void WriteFooter(byte[] packChecksum) {
		@out.Write(packChecksum);
		byte[] selfChecksum = @out.GetMessageDigest().Digest();
		@out.Write(selfChecksum);
	}
}
