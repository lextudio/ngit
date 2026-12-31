/*
 * Copyright (C) 2020, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

/// <summary>
/// Checks if all objects are reachable from certain starting points.
///
/// This is an expensive check that browses commits, trees, blobs and tags. For
/// reachability just between commits see <see cref="IReachabilityChecker"/>
/// implementations.
/// </summary>
[Sharpen.JavaName("ObjectReachabilityChecker")]
public interface IObjectReachabilityChecker {
	/// <summary>Checks that all targets are reachable from the starters.</summary>
	/// <param name="targets">objects to check for reachability from the starters</param>
	/// <param name="starters">objects known to be reachable to the caller</param>
	/// <returns>
	/// Optional a single unreachable target if there are any (there
	///         could be more). Empty optional means all targets are reachable.
	/// </returns>
	/// <exception cref="System.IO.IOException">Cannot access underlying storage</exception>
	Optional<RevObject> AreAllReachable(Collection<RevObject> targets, Stream<RevObject> starters);
}

public sealed class ObjectReachabilityCheckerLambda(System.Func<Collection<RevObject>, Stream<RevObject>, Optional<RevObject>> body) : IObjectReachabilityChecker {
	public Optional<RevObject> AreAllReachable(Collection<RevObject> a0, Stream<RevObject> a1) {
		return body(a0, a1);
	}
}
