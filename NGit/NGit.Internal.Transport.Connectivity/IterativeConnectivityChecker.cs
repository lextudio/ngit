/*
 * Copyright (c) 2019, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Connectivity;

using Sharpen;
using IConnectivityChecker = NGit.Transport.IConnectivityChecker;
using IProgressMonitor = NGit.IProgressMonitor;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Implementation of connectivity checker which tries to do check with smaller
/// set of references first and if it fails will fall back to check against all
/// advertised references.
///
/// This is useful for big repos with enormous number of references.
/// </summary>
public class IterativeConnectivityChecker : IConnectivityChecker {
	[Sharpen.JavaName("MAXIMUM_PARENTS_TO_CHECK")] private const int MaximumParentsToCheck = 128;

	private readonly IConnectivityChecker @delegate;

	private Set<ObjectId> forcedHaves = Collections.EmptySet<ObjectId>();

	/// <param name="delegate">Delegate checker which will be called for actual checks.</param>
	public IterativeConnectivityChecker(IConnectivityChecker @delegate) {
		this.@delegate = @delegate;
	}

	public virtual void CheckConnectivity(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> advertisedHaves, IProgressMonitor pm) {
		try {
			Set<ObjectId> newRefs = new HashSet<ObjectId>();
			Set<ObjectId> expectedParents = new HashSet<ObjectId>();
			GetAllObjectIds(connectivityCheckInfo.Commands).ForEach(new ConsumerLambda<ObjectId>((oid) => {
				if (advertisedHaves.Contains(oid)) {
					expectedParents.Add(oid);
				}
				else {
					newRefs.Add(oid);
				}
			}));
			if (!newRefs.IsEmpty()) {
				expectedParents.AddAll(ExtractAdvertisedParentCommits(newRefs, advertisedHaves, connectivityCheckInfo.Walk));
			}
			expectedParents.AddAll(forcedHaves);
			if (!expectedParents.IsEmpty()) {
				@delegate.CheckConnectivity(connectivityCheckInfo, expectedParents, pm);
				return;
			}
		}
		catch (MissingObjectException e) {
			// This is fine, retry with all haves.
		}
		@delegate.CheckConnectivity(connectivityCheckInfo, advertisedHaves, pm);
	}

	private static Stream<ObjectId> GetAllObjectIds(List<ReceiveCommand> commands) {
		return commands.Stream().FlatMap<ObjectId>(new FunctionLambda<ReceiveCommand, Stream<ObjectId>>((cmd) => {
			if (cmd.GetType() == ReceiveCommand.Type.Update || cmd.GetType() == ReceiveCommand.Type.UpdateNonfastforward) {
				return Stream.Of<ObjectId>(cmd.OldId, cmd.NewId);
			}
			else if (cmd.GetType() == ReceiveCommand.Type.Create) {
				return Stream.Of<ObjectId>(cmd.NewId);
			}
			return Stream.Of<ObjectId>();
		}));
	}

	/// <summary>Sets additional haves that client can depend on (e.g. gerrit changes).</summary>
	/// <param name="forcedHaves">Haves server expects client to depend on.</param>
	public virtual void SetForcedHaves(Set<ObjectId> forcedHaves) {
		this.forcedHaves = Collections.UnmodifiableSet<ObjectId>(forcedHaves);
	}

	private static Set<ObjectId> ExtractAdvertisedParentCommits(Set<ObjectId> newRefs, Set<ObjectId> advertisedHaves, RevWalk rw) {
		Set<ObjectId> advertisedParents = new HashSet<ObjectId>();
		foreach (ObjectId newRef in newRefs) {
			RevObject @object = rw.ParseAny(newRef);
			if (@object is RevCommit) {
				int numberOfParentsToCheck = 0;
				Queue<RevCommit> parents = new ArrayDeque<RevCommit>(MaximumParentsToCheck);
				parents.AddAll(ParseParents(((RevCommit)@object).Parents, rw));
				// Looking through a chain of ancestors handles the case where a
				// series of commits is sent in a single push for a new branch.
				while (!parents.IsEmpty()) {
					RevCommit parentCommit = parents.Poll();
					if (advertisedHaves.Contains(parentCommit.Id)) {
						advertisedParents.Add(parentCommit.Id);
					}
					else if (numberOfParentsToCheck < MaximumParentsToCheck) {
						RevCommit[] grandParents = parentCommit.Parents;
						numberOfParentsToCheck += grandParents.Length;
						parents.AddAll(ParseParents(grandParents, rw));
					}
				}
			}
		}
		return advertisedParents;
	}

	private static List<RevCommit> ParseParents(RevCommit[] parents, RevWalk rw) {
		return Arrays.Stream<RevCommit>(parents).Map<RevCommit>(new FunctionLambda<RevCommit, RevCommit>((commit) => {
			try {
				return rw.ParseCommit(commit);
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		})).Collect<List<RevCommit>, object>(Collectors.ToList<RevCommit>());
	}
}
