/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2009, Vasyl' Vavrychuk <vvavrychuk@gmail.com> and others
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
/// This signals a revision or object reference was not
/// properly formatted.
/// </summary>
public class RevisionSyntaxException : System.ArgumentException {
	private readonly string revstr;

	/// <summary>
	/// Construct a RevisionSyntaxException indicating a syntax problem with a
	/// revision (or object) string.
	/// </summary>
	/// <param name="revstr">The problematic revision string</param>
	public RevisionSyntaxException(string revstr) {
		this.revstr = revstr;
	}

	/// <summary>
	/// Construct a RevisionSyntaxException indicating a syntax problem with a
	/// revision (or object) string.
	/// </summary>
	/// <param name="message">a specific reason</param>
	/// <param name="revstr">The problematic revision string</param>
	public RevisionSyntaxException(string message, string revstr) : base(message) {
		this.revstr = revstr;
	}

	/// <summary>Get the problematic revision string</summary>
	/// <value>the problematic revision string</value>
	public virtual string Revstr => revstr;
}
