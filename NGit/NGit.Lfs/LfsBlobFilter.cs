/*
 * Copyright (C) 2017, 2021 Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs;

using Sharpen;
using AnyLongObjectId = NGit.Lfs.Lib.AnyLongObjectId;
using ObjectLoader = NGit.ObjectLoader;
using Repository = NGit.Repository;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/*
 * Provides transparently either a stream to the blob or a LFS media file if
 * managed by LFS.
 *
 * @since 4.11
 */
public class LfsBlobFilter {
	/*
	 * In case the given {@link ObjectLoader} points to a LFS pointer file
	 * replace the loader with one pointing to the LFS media file contents.
	 * Missing LFS files are downloaded on the fly - same logic as the smudge
	 * filter.
	 *
	 * @param db
	 *            the repo
	 * @param loader
	 *            the loader for the blob
	 * @return either the original loader, or a loader for the LFS media file if
	 *         managed by LFS. Files are downloaded on demand if required.
	 * @throws IOException
	 *             in case of an error
	 */
	public static ObjectLoader SmudgeLfsBlob(Repository db, ObjectLoader loader) {
		if (loader.GetSize() > LfsPointer.FULL_SIZE_THRESHOLD) {
			return loader;
		}
		using (InputStream @is = loader.OpenStream())
		{
			LfsPointer ptr = LfsPointer.ParseLfsPointer(@is);
			if (ptr != null) {
				Lfs lfs = new Lfs(db);
				AnyLongObjectId oid = ptr.GetOid();
				Path mediaFile = lfs.GetMediaFile(oid);
				if (!Files.Exists(mediaFile)) {
					SmudgeFilter.DownloadLfsResource(lfs, db, ptr);
				}
				return new LfsBlobLoader(mediaFile);
			}
		}
		return loader;
	}

	/*
	 * Run the LFS clean filter on the given stream and return a stream to the
	 * LFS pointer file buffer. Used when inserting objects.
	 *
	 * @param db
	 *            the {@link Repository}
	 * @param originalContent
	 *            the {@link InputStream} to the original content
	 * @return a {@link TemporaryBuffer} representing the LFS pointer. The
	 *         caller is responsible to destroy the buffer.
	 * @throws IOException
	 *             in case of any error.
	 */
	public static TemporaryBuffer CleanLfsBlob(Repository db, InputStream originalContent) {
		TemporaryBuffer.LocalFile buffer = new TemporaryBuffer.LocalFile(null);
		CleanFilter f = new CleanFilter(db, originalContent, buffer);
		try {
			while (f.Run() != -1) {
				// loop as long as f.run() tells there is work to do
			}
		}
		catch (System.IO.IOException e) {
			buffer.Destroy();
			throw e;
		}
		return buffer;
	}
}
