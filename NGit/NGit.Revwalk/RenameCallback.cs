/*
 * Copyright (C) 2011, GEBIT Solutions and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using DiffEntry = NGit.Diff.DiffEntry;

/// <summary>
/// An instance of this class can be used in conjunction with a
/// <see cref="FollowFilter"/>. Whenever a rename has been
/// detected during a revision walk, it will be reported here.
/// </summary>
/// <seealso cref="FollowFilter.RenameCallback"/>
public abstract class RenameCallback {
	/// <summary>
	/// Called whenever a diff was found that is actually a rename or copy of a
	/// file.
	/// </summary>
	/// <param name="entry">the entry representing the rename/copy</param>
	/// <remarks>
	/// Subclass of this class have to override this to receive diffEntry for
	/// the rename.
	/// </remarks>
	public abstract void Renamed(DiffEntry entry);

	/// <summary>
	/// Called whenever a diff was found that is actually a rename or copy of a
	/// file along with the commit that caused it.
	/// </summary>
	/// <param name="entry">the entry representing the rename/copy</param>
	/// <param name="commit">commit at which callback occurred</param>
	/// <remarks>
	/// Subclass of this class have an option to override this if it wants to
	/// know what commit generated the diffEntry. Otherwise defaults to the
	/// <see cref="RenameCallback.Renamed"/> function.
	/// </remarks>
	public virtual void Renamed(DiffEntry entry, RevCommit commit) {
		Renamed(entry);
	}
}
