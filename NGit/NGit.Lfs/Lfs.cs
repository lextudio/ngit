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

/// <summary>Class which represents the lfs folder hierarchy inside a <c>.git</c> folder</summary>
public class Lfs {
	private Path root;

	private Path objDir;

	private Path tmpDir;

	/// <summary>Constructor for Lfs.</summary>
	/// <param name="db">the associated repo</param>
	public Lfs(Repository db) {
		this.root = db.Directory.ToPath().Resolve(global::NGit.Lfs.Lib.Constants.Lfs);
	}

	/// <summary>Get the LFS root directory</summary>
	/// <value>the path to the LFS directory</value>
	public virtual Path LfsRoot => root;

	/// <summary>Get the path to the temporary directory used by LFS.</summary>
	/// <value>
	/// the path to the temporary directory used by LFS. Will be
	///         <c>&lt;repo&gt;/.git/lfs/tmp</c>
	/// </value>
	public virtual Path LfsTmpDir {
		get {
			if (tmpDir == null) {
				tmpDir = root.Resolve("tmp");
				//$NON-NLS-1$
			}
			return tmpDir;
		}
	}

	/// <summary>Get the object directory used by LFS</summary>
	/// <value>
	/// the path to the object directory used by LFS. Will be
	///         <c>&lt;repo&gt;/.git/lfs/objects</c>
	/// </value>
	public virtual Path LfsObjDir {
		get {
			if (objDir == null) {
				objDir = root.Resolve(Constants.Objects);
			}
			return objDir;
		}
	}

	/// <summary>Get the media file which stores the original content</summary>
	/// <param name="id">the id of the mediafile</param>
	/// <returns>
	/// the file which stores the original content. Its path will look
	///         like
	///         <c>"&lt;repo&gt;/.git/lfs/objects/&lt;firstTwoLettersOfID&gt;/&lt;remainingLettersOfID&gt;"</c>
	/// </returns>
	public virtual Path GetMediaFile(AnyLongObjectId id) {
		string idStr = id.Name();
		return LfsObjDir.Resolve(idStr.SubstringTo(0, 2)).Resolve(idStr.SubstringTo(2, 4)).Resolve(idStr);
	}

	/// <summary>Create a new temp file in the LFS directory</summary>
	/// <returns>a new temporary file in the LFS directory</returns>
	/// <exception cref="System.IO.IOException">when the temp file could not be created</exception>
	public virtual Path CreateTmpFile() {
		return Files.CreateTempFile(LfsTmpDir, null, null);
	}
}
