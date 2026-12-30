/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com> and others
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
using Constants = NGit.Constants;
using Repository = NGit.Repository;

/*
 * Class which represents the lfs folder hierarchy inside a {@code .git} folder
 *
 * @since 4.6
 */
public class Lfs {
	private Path root;

	private Path objDir;

	private Path tmpDir;

	/*
	 * Constructor for Lfs.
	 *
	 * @param db
	 *            the associated repo
	 *
	 * @since 4.11
	 */
	public Lfs(Repository db) {
		this.root = db.GetDirectory().ToPath().Resolve(global::NGit.Lfs.Lib.Constants.LFS);
	}

	/*
	 * Get the LFS root directory
	 *
	 * @return the path to the LFS directory
	 */
	public virtual Path GetLfsRoot() {
		return root;
	}

	/*
	 * Get the path to the temporary directory used by LFS.
	 *
	 * @return the path to the temporary directory used by LFS. Will be
	 *         {@code <repo>/.git/lfs/tmp}
	 */
	public virtual Path GetLfsTmpDir() {
		if (tmpDir == null) {
			tmpDir = root.Resolve("tmp");
			//$NON-NLS-1$
		}
		return tmpDir;
	}

	/*
	 * Get the object directory used by LFS
	 *
	 * @return the path to the object directory used by LFS. Will be
	 *         {@code <repo>/.git/lfs/objects}
	 */
	public virtual Path GetLfsObjDir() {
		if (objDir == null) {
			objDir = root.Resolve(Constants.OBJECTS);
		}
		return objDir;
	}

	/*
	 * Get the media file which stores the original content
	 *
	 * @param id
	 *            the id of the mediafile
	 * @return the file which stores the original content. Its path will look
	 *         like
	 *         {@code "<repo>/.git/lfs/objects/<firstTwoLettersOfID>/<remainingLettersOfID>"}
	 */
	public virtual Path GetMediaFile(AnyLongObjectId id) {
		string idStr = id.Name();
		return GetLfsObjDir().Resolve(idStr.SubstringTo(0, 2)).Resolve(idStr.SubstringTo(2, 4)).Resolve(idStr);
	}

	/*
	 * Create a new temp file in the LFS directory
	 *
	 * @return a new temporary file in the LFS directory
	 * @throws java.io.IOException
	 *             when the temp file could not be created
	 */
	public virtual Path CreateTmpFile() {
		return Files.CreateTempFile(GetLfsTmpDir(), null, null);
	}
}
