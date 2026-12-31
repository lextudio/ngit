/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2007, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Attempt to add an entry to a tree that already exists.</summary>
public class EntryExistsException : System.IO.IOException {
	/// <summary>
	/// Construct an EntryExistsException when the specified name already
	/// exists in a tree.
	/// </summary>
	/// <param name="name">workdir relative file name</param>
	public EntryExistsException(string name) : base(MessageFormat.Format(JGitText.Get().treeEntryAlreadyExists, name)) {
	}
}
