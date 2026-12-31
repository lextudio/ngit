/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>JGit encountered a case that it knows it cannot yet handle.</summary>
public class NotSupportedException : System.IO.IOException {
	/// <summary>
	/// Construct a NotSupportedException for some issue JGit cannot
	/// yet handle.
	/// </summary>
	/// <param name="s">message describing the issue</param>
	public NotSupportedException(string s) : base(s) {
	}

	/// <summary>Construct a NotSupportedException for some issue JGit cannot yet handle.</summary>
	/// <param name="s">message describing the issue</param>
	/// <param name="why">a lower level implementation specific issue.</param>
	public NotSupportedException(string s, System.Exception why) : base(s) {
		this.InitCause(why);
	}
}
