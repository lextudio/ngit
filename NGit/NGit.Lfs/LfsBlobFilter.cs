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

/// <summary>
/// Provides transparently either a stream to the blob or a LFS media file if
/// managed by LFS.
/// </summary>
public class LfsBlobFilter {
	/// <summary>
	/// In case the given <see cref="ObjectLoader"/> points to a LFS pointer file
	/// replace the loader with one pointing to the LFS media file contents.
	/// Missing LFS files are downloaded on the fly - same logic as the smudge
	/// filter.
	/// </summary>
	/// <param name="db">the repo</param>
	/// <param name="loader">the loader for the blob</param>
	/// <returns>
	/// either the original loader, or a loader for the LFS media file if
	///         managed by LFS. Files are downloaded on demand if required.
	/// </returns>
	/// <exception cref="System.IO.IOException">in case of an error</exception>
	public static ObjectLoader SmudgeLfsBlob(Repository db, ObjectLoader loader) {
		if (loader.Size > LfsPointer.FULL_SIZE_THRESHOLD) {
			return loader;
		}
		using (InputStream @is = loader.OpenStream())
		{
			LfsPointer ptr = LfsPointer.ParseLfsPointer(@is);
			if (ptr != null) {
				Lfs lfs = new Lfs(db);
				AnyLongObjectId oid = ptr.Oid;
				Path mediaFile = lfs.GetMediaFile(oid);
				if (!Files.Exists(mediaFile)) {
					SmudgeFilter.DownloadLfsResource(lfs, db, ptr);
				}
				return new LfsBlobLoader(mediaFile);
			}
		}
		return loader;
	}

	/// <summary>
	/// Run the LFS clean filter on the given stream and return a stream to the
	/// LFS pointer file buffer. Used when inserting objects.
	/// </summary>
	/// <param name="db">the <see cref="Repository"/></param>
	/// <param name="originalContent">the <c>InputStream</c> to the original content</param>
	/// <returns>
	/// a <see cref="TemporaryBuffer"/> representing the LFS pointer. The
	///         caller is responsible to destroy the buffer.
	/// </returns>
	/// <exception cref="System.IO.IOException">in case of any error.</exception>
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
