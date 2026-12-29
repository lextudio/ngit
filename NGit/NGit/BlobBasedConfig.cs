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
using JGitText = NGit.Internal.JGitText;
using RawParseUtils = NGit.Util.RawParseUtils;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Configuration file based on the blobs stored in the repository.
 *
 * This implementation currently only provides reading support, and is primarily
 * useful for supporting the {@code .gitmodules} file.
 */
public class BlobBasedConfig : Config {
	/*
	 * Parse a configuration from a byte array.
	 *
	 * @param base
	 *            the base configuration file
	 * @param blob
	 *            the byte array, should be UTF-8 encoded text.
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             the byte array is not a valid configuration format.
	 */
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

	/*
	 * Load a configuration file from a blob.
	 *
	 * @param base
	 *            the base configuration file
	 * @param db
	 *            the repository
	 * @param objectId
	 *            the object identifier
	 * @throws java.io.IOException
	 *             the blob cannot be read from the repository.
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             the blob is not a valid configuration format.
	 */
	public BlobBasedConfig(Config @base, Repository db, AnyObjectId objectId) : this(@base, Read(db, objectId)) {
	}

	/*
	 * Load a configuration file from a blob stored in a specific commit.
	 *
	 * @param base
	 *            the base configuration file
	 * @param db
	 *            the repository containing the objects.
	 * @param treeish
	 *            the tree (or commit) that contains the object
	 * @param path
	 *            the path within the tree
	 * @throws java.io.FileNotFoundException
	 *             the path does not exist in the commit's tree.
	 * @throws java.io.IOException
	 *             the tree and/or blob cannot be accessed.
	 * @throws org.eclipse.jgit.errors.ConfigInvalidException
	 *             the blob is not a valid configuration format.
	 */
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
		if (treeish is RevCommit && ((RevCommit)treeish).GetTree() != null) {
			return ((RevCommit)treeish).GetTree();
		}
		using (RevWalk rw = new RevWalk(or))
		{
			return rw.ParseTree(treeish).GetId();
		}
	}
}
