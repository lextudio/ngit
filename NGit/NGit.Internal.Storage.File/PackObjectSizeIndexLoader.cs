/*
 * Copyright (C) 2022, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Chooses the specific implementation of the object-size index based on the
/// file version.
/// </summary>
public class PackObjectSizeIndexLoader {
	/// <summary>Read an object size index from the stream</summary>
	/// <param name="in">input stream at the beginning of the object size data</param>
	/// <returns>an implementation of the object size index</returns>
	/// <exception cref="System.IO.IOException">
	/// error reading the stream, empty stream or content is not an
	///             object size index
	/// </exception>
	public static IPackObjectSizeIndex Load(InputStream @in) {
		byte[] header = @in.ReadNBytes(4);
		if (!Arrays.Equals(header, PackObjectSizeIndexWriter.Header)) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unreadableObjectSizeIndex, Integer.ValueOf(header.Length), Arrays.ToString(header)));
		}
		int version = (sbyte)@in.ReadNBytes(1)[0];
		if (version != 1) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unsupportedObjectSizeIndexVersion, Integer.ValueOf(version)));
		}
		return PackObjectSizeIndexV1.Parse(@in);
	}
}
