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
using AnyObjectId = NGit.AnyObjectId;
using FileMode = NGit.FileMode;
using ObjectId = NGit.ObjectId;
using Paths = NGit.Util.Paths;
using TreeFormatter = NGit.TreeFormatter;

/* A tree entry found in a note branch that isn't a valid note. */
public class NonNoteEntry : ObjectId {
	/* Name of the entry in the tree, in raw format. */
	private readonly byte[] name;

	/* Mode of the entry as parsed from the tree. */
	private readonly FileMode mode;

	/* The next non-note entry in the same tree, as defined by tree order. */
	internal NonNoteEntry next;

	internal NonNoteEntry(byte[] name, FileMode mode, AnyObjectId id) : base(id) {
		this.name = name;
		this.mode = mode;
	}

	internal virtual void Format(TreeFormatter fmt) {
		fmt.Append(name, mode, this);
	}

	internal virtual int TreeEntrySize() {
		return TreeFormatter.EntrySize(mode, name.Length);
	}

	internal virtual int PathCompare(byte[] bBuf, int bPos, int bLen, FileMode bMode) {
		return Paths.Compare(name, 0, name.Length, mode.GetBits(), bBuf, bPos, bLen, bMode.GetBits());
	}
}
