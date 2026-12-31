/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Jonas Fonseca <fonseca@diku.dk>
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
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/// <summary>
/// An inconsistency with respect to handling different object types.
///
/// This most likely signals a programming error rather than a corrupt
/// object database.
/// </summary>
public class IncorrectObjectTypeException : System.IO.IOException {
	/// <summary>
	/// Construct an IncorrectObjectTypeException for the specified object id.
	///
	/// Provide the type to make it easier to track down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="type">object type</param>
	public IncorrectObjectTypeException(ObjectId id, string type) : base(MessageFormat.Format(JGitText.Get().objectIsNotA, id.Name(), type)) {
	}

	/// <summary>
	/// Construct an IncorrectObjectTypeException for the specified object id.
	///
	/// Provide the type to make it easier to track down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="type">object type</param>
	public IncorrectObjectTypeException(ObjectId id, int type) : this(id, Constants.TypeString(type)) {
	}
}
