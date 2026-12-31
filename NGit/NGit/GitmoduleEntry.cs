/*
 * Copyright (C) 2018, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>
/// A .gitmodules file found in the pack. Store the blob of the file itself (e.g.
/// to access its contents) and the tree where it was found (e.g. to check if it
/// is in the root)
/// </summary>
public sealed class GitmoduleEntry {
	private readonly AnyObjectId treeId;

	private readonly AnyObjectId blobId;

	/// <summary>A record of (tree, blob) for a .gitmodule file in a pack</summary>
	/// <param name="treeId">tree id containing a .gitmodules entry</param>
	/// <param name="blobId">id of the blob of the .gitmodules file</param>
	public GitmoduleEntry(AnyObjectId treeId, AnyObjectId blobId) {
		// AnyObjectId's are reused, must keep a copy.
		this.treeId = treeId.Copy();
		this.blobId = blobId.Copy();
	}

	/// <summary>Get Id of a .gitmodules file found in the pack</summary>
	/// <value>Id of a .gitmodules file found in the pack</value>
	public AnyObjectId BlobId => blobId;

	/// <summary>Get Id of a tree object where the .gitmodules file was found</summary>
	/// <value>Id of a tree object where the .gitmodules file was found</value>
	public AnyObjectId TreeId => treeId;
}
