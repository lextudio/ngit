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
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;

/// <summary>An expected object is missing.</summary>
public class MissingObjectException : System.IO.IOException {
	private readonly global::NGit.ObjectId missing;

	/// <summary>
	/// Construct a MissingObjectException for the specified object id.
	/// Expected type is reported to simplify tracking down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="type">object type</param>
	public MissingObjectException(global::NGit.ObjectId id, string type) : base(MessageFormat.Format(JGitText.Get().missingObject, type, id.Name())) {
		missing = id.Copy();
	}

	/// <summary>
	/// Construct a MissingObjectException for the specified object id.
	/// Expected type is reported to simplify tracking down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="type">object type</param>
	public MissingObjectException(global::NGit.ObjectId id, int type) : this(id, Constants.TypeString(type)) {
	}

	/// <summary>
	/// Construct a MissingObjectException for the specified object id. Expected
	/// type is reported to simplify tracking down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="type">object type</param>
	public MissingObjectException(AbbreviatedObjectId id, int type) : base(MessageFormat.Format(JGitText.Get().missingObject, Constants.TypeString(type), id.Name())) {
		missing = null;
	}

	/// <summary>Get the ObjectId that was not found</summary>
	/// <value>the ObjectId that was not found</value>
	public virtual global::NGit.ObjectId ObjectId => missing;
}
