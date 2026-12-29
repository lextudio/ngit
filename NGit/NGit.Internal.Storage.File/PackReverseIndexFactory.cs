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
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using SilentFileInputStream = NGit.Util.Io.SilentFileInputStream;

/*
 * Factory for creating instances of {@link PackReverseIndex}.
 */
public sealed class PackReverseIndexFactory {
	/*
	 * Create an in-memory pack reverse index by reading it from the given file
	 * if the file exists, or computing it from the given pack index if the file
	 * doesn't exist.
	 *
	 * @param idxFile
	 *            the file to read the pack file from, if it exists
	 * @param objectCount
	 *            the number of objects in the corresponding pack
	 * @param packIndexSupplier
	 *            a function to lazily get the corresponding forward index
	 * @return the reverse index instance
	 * @throws IOException
	 *             if reading from the file fails
	 */
	internal static PackReverseIndex OpenOrCompute(File idxFile, long objectCount, PackBitmapIndex.SupplierWithIOException<PackIndex> packIndexSupplier) {
		try {
			using (SilentFileInputStream fd = new SilentFileInputStream(idxFile))
			{
				return ReadFromFile(fd, objectCount, packIndexSupplier);
			}
		}
		catch (System.IO.FileNotFoundException e) {
			return ComputeFromIndex(packIndexSupplier.Get());
		}
		catch (System.IO.IOException e) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadablePackIndex, idxFile.GetAbsolutePath()), e);
		}
	}

	/*
	 * Compute an in-memory pack reverse index from the in-memory pack forward
	 * index. This computation uses insertion sort, which has a quadratic
	 * runtime on average.
	 *
	 * @param packIndex
	 *            the forward index to compute from
	 * @return the reverse index instance
	 */
	public static PackReverseIndex ComputeFromIndex(PackIndex packIndex) {
		return new PackReverseIndexComputed(packIndex);
	}

	/*
	 * Read an in-memory pack reverse index from the given input stream. This
	 * has a linear runtime.
	 *
	 * @param src
	 *            the input stream to read the contents from
	 * @param objectCount
	 *            the number of objects in the corresponding pack
	 * @param packIndexSupplier
	 *            a function to lazily get the corresponding forward index
	 * @return the reverse index instance
	 * @throws IOException
	 *             if reading from the input stream fails
	 */
	internal static PackReverseIndex ReadFromFile(InputStream src, long objectCount, PackBitmapIndex.SupplierWithIOException<PackIndex> packIndexSupplier) {
		DigestInputStream digestIn = new DigestInputStream(src, Constants.NewMessageDigest());
		byte[] magic = new byte[PackReverseIndex.MAGIC.Length];
		IO.ReadFully(digestIn, magic);
		if (!Arrays.Equals(magic, PackReverseIndex.MAGIC)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().expectedGot, Arrays.ToString(PackReverseIndex.MAGIC), Arrays.ToString(magic)));
		}
		DataInput dataIn = new SimpleDataInput(digestIn);
		int version = dataIn.ReadInt();
		switch (version) {
		case PackReverseIndex.VERSION_1:
			return new PackReverseIndexV1(digestIn, objectCount, packIndexSupplier);
		default:
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedPackReverseIndexVersion, Strings.ValueOf(version)));
		}
	}
}
