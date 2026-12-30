/*
 * Copyright (C) 2017, Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using LargeObjectException = NGit.Errors.LargeObjectException;
using ObjectLoader = NGit.ObjectLoader;
using ObjectStream = NGit.ObjectStream;
using PackConfig = NGit.Storage.Pack.PackConfig;

/*
 * An {@link ObjectLoader} implementation that reads a media file from the LFS
 * storage.
 *
 * @since 4.11
 */
public class LfsBlobLoader : ObjectLoader {
	private Path mediaFile;

	private BasicFileAttributes attributes;

	private byte[] cached;

	/*
	 * Create a loader for the LFS media file at the given path.
	 *
	 * @param mediaFile
	 *            path to the file
	 * @throws IOException
	 *             in case of an error reading attributes
	 */
	public LfsBlobLoader(Path mediaFile) {
		this.mediaFile = mediaFile;
		this.attributes = Files.ReadAttributes<BasicFileAttributes>(mediaFile, typeof(BasicFileAttributes));
	}

	public override int GetType() {
		return Constants.OBJ_BLOB;
	}

	public override long GetSize() {
		return attributes.Size();
	}

	public override byte[] GetCachedBytes() {
		if (GetSize() > PackConfig.DEFAULT_BIG_FILE_THRESHOLD) {
			throw new LargeObjectException();
		}
		if (cached == null) {
			try {
				cached = IO.ReadFully(mediaFile.ToFile());
			}
			catch (System.IO.IOException ioe) {
				throw new LargeObjectException(ioe);
			}
		}
		return cached;
	}

	public override ObjectStream OpenStream() {
		return new ObjectStream.Filter(GetType(), GetSize(), Files.NewInputStream(mediaFile));
	}
}
