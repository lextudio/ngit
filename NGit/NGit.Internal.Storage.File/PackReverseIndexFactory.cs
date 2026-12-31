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

/// <summary>Factory for creating instances of <see cref="PackReverseIndex"/>.</summary>
public sealed class PackReverseIndexFactory {
	/// <summary>
	/// Create an in-memory pack reverse index by reading it from the given file
	/// if the file exists, or computing it from the given pack index if the file
	/// doesn't exist.
	/// </summary>
	/// <param name="idxFile">the file to read the pack file from, if it exists</param>
	/// <param name="objectCount">the number of objects in the corresponding pack</param>
	/// <param name="packIndexSupplier">a function to lazily get the corresponding forward index</param>
	/// <returns>the reverse index instance</returns>
	/// <exception cref="System.IO.IOException">if reading from the file fails</exception>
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

	/// <summary>
	/// Compute an in-memory pack reverse index from the in-memory pack forward
	/// index. This computation uses insertion sort, which has a quadratic
	/// runtime on average.
	/// </summary>
	/// <param name="packIndex">the forward index to compute from</param>
	/// <returns>the reverse index instance</returns>
	public static PackReverseIndex ComputeFromIndex(PackIndex packIndex) {
		return new PackReverseIndexComputed(packIndex);
	}

	/// <summary>
	/// Read an in-memory pack reverse index from the given input stream. This
	/// has a linear runtime.
	/// </summary>
	/// <param name="src">the input stream to read the contents from</param>
	/// <param name="objectCount">the number of objects in the corresponding pack</param>
	/// <param name="packIndexSupplier">a function to lazily get the corresponding forward index</param>
	/// <returns>the reverse index instance</returns>
	/// <exception cref="System.IO.IOException">if reading from the input stream fails</exception>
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
