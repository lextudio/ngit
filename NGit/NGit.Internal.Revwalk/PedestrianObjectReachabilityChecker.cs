/*
 * Copyright (C) 2020, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Revwalk;

using Sharpen;
using IObjectReachabilityChecker = NGit.Revwalk.IObjectReachabilityChecker;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevSort = NGit.Revwalk.RevSort;

/// <summary>
/// Checks if all objects are reachable from certain starting points doing a
/// walk.
/// </summary>
public class PedestrianObjectReachabilityChecker : IObjectReachabilityChecker {
	private readonly ObjectWalk walk;

	/// <summary>New instance of the reachability checker using a existing walk.</summary>
	/// <param name="walk">ObjectWalk instance to reuse. Caller retains ownership.</param>
	public PedestrianObjectReachabilityChecker(ObjectWalk walk) {
		this.walk = walk;
	}

	/// <inheritdoc/>
	public virtual Optional<RevObject> AreAllReachable(Collection<RevObject> targets, Stream<RevObject> starters) {
		try {
			walk.Reset();
			walk.Sort(RevSort.Topo);
			foreach (RevObject target in targets) {
				walk.MarkStart(target);
			}
			Iterator<RevObject> iterator = starters.Iterator();
			while (iterator.HasNext()) {
				RevObject o = iterator.Next();
				walk.MarkUninteresting(o);
				RevObject peeled = walk.Peel(o);
				if (peeled is RevCommit) {
					// By default, for performance reasons, ObjectWalk does not
					// mark
					// a tree as uninteresting when we mark a commit. Mark it
					// ourselves so that we can determine reachability exactly.
					walk.MarkUninteresting(((RevCommit)peeled).Tree);
				}
			}
			RevCommit commit = walk.Next();
			if (commit != null) {
				return Optional.Of<RevObject>(commit);
			}
			RevObject @object = walk.NextObject();
			if (@object != null) {
				return Optional.Of<RevObject>(@object);
			}
			return Optional.Empty<RevObject>();
		}
		catch (MissingObjectException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
		catch (InvalidObjectException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
	}
}
