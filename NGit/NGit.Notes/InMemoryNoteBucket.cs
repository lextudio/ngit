/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Notes;

using Sharpen;

/// <summary>A note bucket that has been loaded into the process.</summary>
internal abstract class InMemoryNoteBucket : NoteBucket {
	/// <summary>
	/// Number of leading digits that leads to this bucket in the note path.
	///
	/// This is counted in terms of hex digits, not raw bytes. Each bucket level
	/// is typically 2 higher than its parent, placing about 256 items in each
	/// level of the tree.
	/// </summary>
	internal readonly int prefixLen;

	/// <summary>
	/// Chain of non-note tree entries found at this path in the tree.
	///
	/// During parsing of a note tree into the in-memory representation,
	/// <see cref="NoteParser"/> keeps track of all non-note tree entries and stores
	/// them here as a sorted linked list. That list can be merged back with the
	/// note data that is held by the subclass, allowing the tree to be
	/// recreated.
	/// </summary>
	internal NonNoteEntry nonNotes;

	internal InMemoryNoteBucket(int prefixLen) {
		this.prefixLen = prefixLen;
	}

	internal abstract InMemoryNoteBucket Append(Note note);
}
