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

/// <summary>
/// An exception thrown when a symlink entry is found and cannot be
/// handled.
/// </summary>
public class SymlinksNotSupportedException : System.IO.IOException {
	/// <summary>Construct a SymlinksNotSupportedException for the specified link</summary>
	/// <param name="s">name of link in tree or workdir</param>
	public SymlinksNotSupportedException(string s) : base(s) {
	}
}
