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

/*
 * An {@link org.eclipse.jgit.lib.AbbreviatedObjectId} cannot be extended.
 */
public class AmbiguousObjectException : System.IO.IOException {
	private readonly AbbreviatedObjectId missing;

	private readonly Collection<ObjectId> candidates;

	/*
	 * Construct a MissingObjectException for the specified object id. Expected
	 * type is reported to simplify tracking down the problem.
	 *
	 * @param id
	 *            SHA-1
	 * @param candidates
	 *            the candidate matches returned by the ObjectReader.
	 */
	public AmbiguousObjectException(AbbreviatedObjectId id, Collection<ObjectId> candidates) : base(MessageFormat.Format(JGitText.Get().ambiguousObjectAbbreviation, id.Name())) {
		this.missing = id;
		this.candidates = candidates;
	}

	/*
	 * Get the {@code AbbreviatedObjectId} that has more than one result
	 *
	 * @return the {@code AbbreviatedObjectId} that has more than one result
	 */
	public virtual AbbreviatedObjectId GetAbbreviatedObjectId() {
		return missing;
	}

	/*
	 * Get the matching candidates (or at least a subset of them)
	 *
	 * @return the matching candidates (or at least a subset of them)
	 */
	public virtual Collection<ObjectId> GetCandidates() {
		return candidates;
	}
}
