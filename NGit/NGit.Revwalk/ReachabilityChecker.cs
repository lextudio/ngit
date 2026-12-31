/*
 * Copyright (C) 2019, Google LLC. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;

/// <summary>Check if a commit is reachable from a collection of starting commits.</summary>
/// <remarks>
/// Note that this checks the reachability of commits (and tags). Trees, blobs or
/// any other object will cause IncorrectObjectTypeException exceptions.
/// </remarks>
[Sharpen.JavaName("ReachabilityChecker")]
public interface IReachabilityChecker {
	/// <summary>Check if all targets are reachable from the <c>starters</c> commits.</summary>
	/// <param name="targets">commits to reach.</param>
	/// <param name="starters">known starting points.</param>
	/// <returns>
	/// An unreachable target if at least one of the targets is
	///         unreachable. An empty optional if all targets are reachable from
	///         the starters.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// if any of the incoming objects doesn't exist in the
	///             repository.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">if any of the incoming objects is not a commit or a tag.</exception>
	/// <exception cref="System.IO.IOException">
	/// if any of the underlying indexes or readers can not be
	///             opened.
	/// </exception>
	/// <remarks>
	/// Caller should parse the objectIds (preferably with
	/// <c>walk.parseCommit()</c> and handle missing/incorrect type objects
	/// before calling this method.
	/// </remarks>
	Optional<RevCommit> AreAllReachable(Collection<RevCommit> targets, Stream<RevCommit> starters);
}

public sealed class ReachabilityCheckerLambda(System.Func<Collection<RevCommit>, Stream<RevCommit>, Optional<RevCommit>> body) : IReachabilityChecker {
	public Optional<RevCommit> AreAllReachable(Collection<RevCommit> a0, Stream<RevCommit> a1) {
		return body(a0, a1);
	}
}
