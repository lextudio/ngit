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
using BitmapWalker = NGit.Revwalk.BitmapWalker;
using IBitmapIndex = NGit.IBitmapIndex;
using IObjectReachabilityChecker = NGit.Revwalk.IObjectReachabilityChecker;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using RevObject = NGit.Revwalk.RevObject;

/// <summary>
/// Checks if all objects are reachable from certain starting points using
/// bitmaps.
/// </summary>
public class BitmappedObjectReachabilityChecker : IObjectReachabilityChecker {
	private readonly ObjectWalk walk;

	/// <summary>New instance of the reachability checker using a existing walk.</summary>
	/// <param name="walk">ObjectWalk instance to reuse. Caller retains ownership.</param>
	public BitmappedObjectReachabilityChecker(ObjectWalk walk) {
		this.walk = walk;
	}

	/// <summary>
	/// This implementation tries to shortcut the check adding starters
	/// incrementally. Ordering the starters by relevance can improve performance
	/// in the average case.
	/// </summary>
	public virtual Optional<RevObject> AreAllReachable(Collection<RevObject> targets, Stream<RevObject> starters) {
		try {
			List<RevObject> remainingTargets = new ArrayList<RevObject>(targets);
			BitmapWalker bitmapWalker = new BitmapWalker(walk, walk.ObjectReader.BitmapIndex, null);
			Iterator<RevObject> starterIt = starters.Iterator();
			IBitmapIndex.IBitmapBuilder seen = null;
			while (starterIt.HasNext()) {
				List<RevObject> asList = Arrays.AsList<RevObject>(starterIt.Next());
				IBitmapIndex.IBitmapBuilder visited = bitmapWalker.FindObjects(asList, seen, true);
				seen = seen == null ? visited : seen.Or(visited);
				remainingTargets.RemoveIf(new PredicateLambda<RevObject>((arg0) => visited.Contains(arg0)));
				if (remainingTargets.IsEmpty()) {
					return Optional.Empty<RevObject>();
				}
			}
			return Optional.Of<RevObject>(remainingTargets.Get(0));
		}
		catch (MissingObjectException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
		catch (IncorrectObjectTypeException e) {
			throw new System.InvalidOperationException(Throwables.TextOf(e), e);
		}
	}
}
