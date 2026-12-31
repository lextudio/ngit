/*
 * Copyright (C) 2010, Google Inc. and others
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
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/// <summary>An <see cref="AbbreviatedObjectId"/> cannot be extended.</summary>
public class AmbiguousObjectException : System.IO.IOException {
	private readonly global::NGit.AbbreviatedObjectId missing;

	private readonly Collection<ObjectId> candidates;

	/// <summary>
	/// Construct a MissingObjectException for the specified object id. Expected
	/// type is reported to simplify tracking down the problem.
	/// </summary>
	/// <param name="id">SHA-1</param>
	/// <param name="candidates">the candidate matches returned by the ObjectReader.</param>
	public AmbiguousObjectException(global::NGit.AbbreviatedObjectId id, Collection<ObjectId> candidates) : base(MessageFormat.Format(JGitText.Get().ambiguousObjectAbbreviation, id.Name())) {
		this.missing = id;
		this.candidates = candidates;
	}

	/// <summary>Get the <c>AbbreviatedObjectId</c> that has more than one result</summary>
	/// <value>the <c>AbbreviatedObjectId</c> that has more than one result</value>
	public virtual global::NGit.AbbreviatedObjectId AbbreviatedObjectId => missing;

	/// <summary>Get the matching candidates (or at least a subset of them)</summary>
	/// <value>the matching candidates (or at least a subset of them)</value>
	public virtual Collection<ObjectId> Candidates => candidates;
}
