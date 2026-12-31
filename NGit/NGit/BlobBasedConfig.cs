/*
 * Copyright (C) 2009, Constantine Plotnikov <constantine.plotnikov@gmail.com>
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2009, JetBrains s.r.o. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// Configuration file based on the blobs stored in the repository.
///
/// This implementation currently only provides reading support, and is primarily
/// useful for supporting the <c>.gitmodules</c> file.
/// </summary>
public class BlobBasedConfig : Config {
	/// <summary>Parse a configuration from a byte array.</summary>
	/// <param name="base">the base configuration file</param>
	/// <param name="blob">the byte array, should be UTF-8 encoded text.</param>
	/// <exception cref="ConfigInvalidException">the byte array is not a valid configuration format.</exception>
	public BlobBasedConfig(Config @base, byte[] blob) : base(@base) {
		string decoded;
		if (IsUtf8(blob)) {
			decoded = RawParseUtils.Decode(StandardCharsets.UTF_8, blob, 3, blob.Length);
		}
		else {
			decoded = RawParseUtils.Decode(blob);
		}
		FromText(decoded);
	}

	/// <summary>Load a configuration file from a blob.</summary>
	/// <param name="base">the base configuration file</param>
	/// <param name="db">the repository</param>
	/// <param name="objectId">the object identifier</param>
	/// <exception cref="System.IO.IOException">the blob cannot be read from the repository.</exception>
	/// <exception cref="ConfigInvalidException">the blob is not a valid configuration format.</exception>
	public BlobBasedConfig(Config @base, Repository db, AnyObjectId objectId) : this(@base, Read(db, objectId)) {
	}

	/// <summary>Load a configuration file from a blob stored in a specific commit.</summary>
	/// <param name="base">the base configuration file</param>
	/// <param name="db">the repository containing the objects.</param>
	/// <param name="treeish">the tree (or commit) that contains the object</param>
	/// <param name="path">the path within the tree</param>
	/// <exception cref="System.IO.FileNotFoundException">the path does not exist in the commit's tree.</exception>
	/// <exception cref="System.IO.IOException">the tree and/or blob cannot be accessed.</exception>
	/// <exception cref="ConfigInvalidException">the blob is not a valid configuration format.</exception>
	public BlobBasedConfig(Config @base, Repository db, AnyObjectId treeish, string path) : this(@base, Read(db, treeish, path)) {
	}

	private static byte[] Read(Repository db, AnyObjectId blobId) {
		using (ObjectReader or = db.NewObjectReader())
		{
			return Read(or, blobId);
		}
	}

	private static byte[] Read(ObjectReader or, AnyObjectId blobId) {
		ObjectLoader loader = or.Open(blobId, Constants.OBJ_BLOB);
		return loader.GetCachedBytes(Integer.MAX_VALUE);
	}

	private static byte[] Read(Repository db, AnyObjectId treeish, string path) {
		using (ObjectReader or = db.NewObjectReader())
		{
			TreeWalk tree = TreeWalk.ForPath(or, path, AsTree(or, treeish));
			if (tree == null) {
				throw new System.IO.FileNotFoundException(MessageFormat.Format(JGitText.Get().entryNotFoundByPath, path));
			}
			return Read(or, tree.GetObjectId(0));
		}
	}

	private static AnyObjectId AsTree(ObjectReader or, AnyObjectId treeish) {
		if (treeish is RevTree) {
			return treeish;
		}
		if (treeish is RevCommit && ((RevCommit)treeish).Tree != null) {
			return ((RevCommit)treeish).Tree;
		}
		using (RevWalk rw = new RevWalk(or))
		{
			return rw.ParseTree(treeish).Id;
		}
	}
}
