/*
 * Copyright (C) 2026, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Connectivity;

using Sharpen;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using IConnectivityChecker = NGit.Transport.IConnectivityChecker;
using IObjectReachabilityChecker = NGit.Revwalk.IObjectReachabilityChecker;
using IProgressMonitor = NGit.IProgressMonitor;
using IReachabilityChecker = NGit.Revwalk.IReachabilityChecker;
using IRef = NGit.IRef;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// A connectivity checker that avoids the object allocations that occur when
/// doing standard graph coloring via <c>ObjectWalk</c>.
///
/// <c>TreeWalkConnectivityChecker</c> requires the <c>PackParser</c> to report
/// new objects in the pack, and will fail immediately if that is not configured.
///
/// The <c>ObjectWalk</c>-based algorithm marks objects interesting and
/// uninteresting and parses new subtrees and blobs to propagate those states.
/// Each propagation of state to a child node requires a Java object allocation.
/// This algorithm is closer to the diff algorithm. It parses tree objects at
/// common paths and compares hash values in those trees. Objects only need to be
/// created for subtrees that differ.
///
/// The tree connectivity part of this algorithm always creates O(commits + tree
/// objects in the new pack) Java objects, independent of where the parent commit
/// is in the graph, and independent of the number of references. (Caveat, it
/// does a standard reachability check if a parent commit is not in advertised
/// "haves", and a standard object reachability check for any base objects
/// referenced in a thin pack.) The <c>ObjectWalk</c>-based algorithm is
/// equivalent to this algorithm when the parents of new commits are all in the
/// advertised "haves", creating O(commit + tree objects in the new pack) Java
/// objects. It is much less efficient otherwise, creating either O(tree objects
/// in checkout) or O(all objects in checkout) Java objects.
///
/// This algorithm first validates that the commits in the commands (new branch
/// tips) are connected. Starting with those commits, it walks back until a
/// commit not in the pack is found, or until a commit with no parents is found.
/// If a parent commit id is not in the database, connectivity fails. If the
/// parent commit is in the database and was present in the "haves" advertised
/// for the client, it moves on to verifying tree connectivity. Otherwise, it
/// performs a reachability check to make sure the client has access to the
/// unadvertised parent commit, and proceeds to verifying tree connectivity if
/// that succeeds.
///
/// Tree connectivity is verified for every commit in the receive pack that was
/// visited when checking commit connectivity. For each commit, get its root tree
/// and the root trees of its parents. For each path segment in the child
/// commit's root tree, do the following (includes recursing into differing
/// subtrees, where the same actions are applied):
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>if a blob or subtree's id is identical to one of the parent's blob or
/// subtree's ids, continue/li&gt;
/// </description></item><item><description>if a new blob id is not present in the database, connectivity fails</description></item>
/// <item><description>if a new subtree id is present in the pack, traverse into the subtree to
/// continue the check, performing the same actions in this list</description></item>
/// <item><description>if the new subtree id is not in the pack but is present in the database,
/// continue/li&gt;
/// </description></item><item><description>if the new subtree id is not in either the pack or the database,
/// connectivity fails</description></item>
/// </list>
/// </remarks>
public class TreeWalkConnectivityChecker : IConnectivityChecker {
	private global::NGit.ObjectIdSubclassMap<ObjectId> objectsInPack;

	private Set<ObjectId> advertisedHaves;

	public virtual void CheckConnectivity(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, IProgressMonitor pm) {
		if (!connectivityCheckInfo.Parser.NeedNewObjectIds()) {
			throw new System.InvalidOperationException("PackParser.setNeedNewObjectIds(true) must be set");
			//$NON-NLS-1$
		}
		pm.BeginTask(JGitText.Get().countingObjects, IProgressMonitor.Unknown);
		try {
			Check(connectivityCheckInfo, haves, pm);
		}
		finally {
			pm.EndTask();
		}
	}

	private void Check(IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo, Set<ObjectId> haves, IProgressMonitor pm) {
		Repository repo = connectivityCheckInfo.Repository;
		RevWalk rw = connectivityCheckInfo.Walk;
		this.objectsInPack = connectivityCheckInfo.Parser.NewObjectIds;
		this.advertisedHaves = haves;
		Set<RevCommit> nonAdvertisedParentCommitsOutsidePack = new HashSet<RevCommit>();
		List<RevCommit> newCommitsToVerify = ExtractCommitsToVerify(rw, connectivityCheckInfo.Commands, nonAdvertisedParentCommitsOutsidePack, pm);
		/*
		 * This class underreports the full set of objects parsed and does not
		 * advance the progress monitor in the checkReachability() and
		 * checkThinPackBases() methods. These methods invoke {@code
		 * ReachabilityChecker} and @{code ObjectReachabilityChecker}, neither
		 * of which take a progress monitor. Pushes are generally based on
		 * commits near branch tips, so the checkers normally do minimal walks.
		 * Setup for these checkers involves at a minimum marking all "haves" as
		 * starts, so we capture that in the progress monitor.
		 */
		if (!nonAdvertisedParentCommitsOutsidePack.IsEmpty()) {
			pm.Update(advertisedHaves.Size());
			CheckReachability(rw, repo, nonAdvertisedParentCommitsOutsidePack);
		}
		CheckThinPackBases(rw, connectivityCheckInfo);
		VerifyTreeConnectivity(rw, newCommitsToVerify, connectivityCheckInfo.CheckObjects, pm);
	}

	/// <summary>
	/// Extracts commits that need to be verified and identifies parent commits
	/// outside the pack.
	/// </summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="commands">the receive commands</param>
	/// <param name="nonAdvertisedParentCommitsOutsidePack">
	/// set to populate with parent commits outside the pack and not
	///            in the advertised set (haves)
	/// </param>
	/// <param name="pm">progress monitor</param>
	/// <returns>list of new commits in the pack that require verification</returns>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	private List<RevCommit> ExtractCommitsToVerify(RevWalk rw, List<ReceiveCommand> commands, Set<RevCommit> nonAdvertisedParentCommitsOutsidePack, IProgressMonitor pm) {
		List<RevCommit> newCommitsToVerify = new ArrayList<RevCommit>();
		// Gather new commits from the receive commands
		foreach (ReceiveCommand cmd in commands) {
			if (cmd.GetResult() == ReceiveCommand.Result.NotAttempted && cmd.GetType() != ReceiveCommand.Type.Delete && !advertisedHaves.Contains(cmd.NewId)) {
				rw.MarkStart(rw.ParseCommit(cmd.NewId));
			}
		}
		// Walk commits in the receive pack, recording both commits in the pack
		// and parent commits outside the pack
		RevCommit commit;
		while ((commit = rw.Next()) != null) {
			pm.Update(1);
			if (objectsInPack.Contains(commit)) {
				newCommitsToVerify.Add(commit);
			}
			else {
				// Commit not in pack, check object database
				if (!rw.ObjectReader.Has(commit)) {
					throw new MissingObjectException(commit.Id, Constants.TypeCommit);
				}
				// Advertised parents are reachable, only track non-advertised
				if (!advertisedHaves.Contains(commit.Id)) {
					nonAdvertisedParentCommitsOutsidePack.Add(commit);
				}
				rw.MarkUninteresting(commit);
			}
		}
		return newCommitsToVerify;
	}

	/// <summary>Performs reachability checks for parent commits outside the pack.</summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="repo">the repository</param>
	/// <param name="nonAdvertisedParentCommitsOutsidePack">parent commits to check visibility for</param>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	private void CheckReachability(RevWalk rw, Repository repo, Set<RevCommit> nonAdvertisedParentCommitsOutsidePack) {
		try {
			// First try with the smaller set of advertised haves
			IReachabilityChecker checker = rw.ObjectReader.CreateReachabilityChecker(rw);
			Stream<RevCommit> starterCommits = advertisedHaves.Stream().Map<RevCommit>(new FunctionLambda<ObjectId, RevCommit>((id) => ParseCommitOrNull(rw, id))).Filter(new PredicateLambda<RevCommit>((a0_) => Objects.NonNull(a0_)));
			Optional<RevCommit> unreachable = checker.AreAllReachable(nonAdvertisedParentCommitsOutsidePack, starterCommits);
			if (unreachable.IsPresent()) {
				// Fallback to check against full ref database
				Stream<RevCommit> allRefCommits = repo.RefDatabase.GetRefs().Stream().Map<RevCommit>(new FunctionLambda<IRef, RevCommit>((@ref) => ParseCommitOrNull(rw, @ref.ObjectId))).Filter(new PredicateLambda<RevCommit>((a0_) => Objects.NonNull(a0_)));
				unreachable = checker.AreAllReachable(nonAdvertisedParentCommitsOutsidePack, allRefCommits);
				if (unreachable.IsPresent()) {
					throw new MissingObjectException(unreachable.Get().Id, Constants.TypeCommit);
				}
			}
		}
		catch (UncheckedIOException e) {
			throw e.GetCause();
		}
	}

	/// <summary>Validates that base objects referenced in a thin pack are reachable.</summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="connectivityCheckInfo">the connectivity check info</param>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	private void CheckThinPackBases(RevWalk rw, IConnectivityChecker.ConnectivityCheckInfo connectivityCheckInfo) {
		if (!connectivityCheckInfo.CheckObjects) {
			return;
		}
		global::NGit.ObjectIdSubclassMap<ObjectId> baseObjectIds = connectivityCheckInfo.Parser.BaseObjectIds;
		try {
			using (ObjectWalk ow = new ObjectWalk(rw.ObjectReader))
			{
				IObjectReachabilityChecker checker = rw.ObjectReader.CreateObjectReachabilityChecker(ow);
				List<RevObject> targetObjs = StreamSupport.Stream<ObjectId>(((Iterable<ObjectId>)baseObjectIds).Spliterator(), false).Map<RevObject>(new FunctionLambda<ObjectId, RevObject>((id) => ParseAnyUnchecked(ow, id))).Collect<List<RevObject>, object>(Collectors.ToList<RevObject>());
				// First try with the smaller set of advertised haves
				Stream<RevObject> starterObjs = advertisedHaves.Stream().Map<RevObject>(new FunctionLambda<ObjectId, RevObject>((id) => ParseAnyUnchecked(ow, id))).Filter(new PredicateLambda<RevObject>((a0_) => Objects.NonNull(a0_)));
				Optional<RevObject> unreachable = checker.AreAllReachable(targetObjs, starterObjs);
				if (unreachable.IsPresent()) {
					// Fallback to check against full ref database
					Stream<RevObject> allRefCommits = connectivityCheckInfo.Repository.RefDatabase.GetRefs().Stream().Map<RevObject>(new FunctionLambda<IRef, RevObject>((@ref) => ParseAnyUnchecked(ow, @ref.ObjectId))).Filter(new PredicateLambda<RevObject>((a0_) => Objects.NonNull(a0_)));
					unreachable = checker.AreAllReachable(targetObjs, allRefCommits);
					if (unreachable.IsPresent()) {
						throw new MissingObjectException(unreachable.Get().Id, unreachable.Get().Type);
					}
				}
			}
		}
		catch (UncheckedIOException e) {
			throw e.GetCause();
		}
	}

	/// <summary>Verifies tree connectivity for the new commits.</summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="newCommitsToVerify">commits to verify</param>
	/// <param name="checkObjects">whether to check objects</param>
	/// <param name="pm">progress monitor</param>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	private void VerifyTreeConnectivity(RevWalk rw, List<RevCommit> newCommitsToVerify, bool checkObjects, IProgressMonitor pm) {
		foreach (RevCommit c in newCommitsToVerify) {
			VerifyTreeConnectivityForCommit(c, rw, checkObjects, pm);
		}
	}

	/// <summary>Verifies tree connectivity for a single commit.</summary>
	/// <param name="c">the commit</param>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="checkObjects">whether to check objects</param>
	/// <param name="pm">progress monitor</param>
	/// <exception cref="System.IO.IOException">if an I/O error occurs</exception>
	private void VerifyTreeConnectivityForCommit(RevCommit c, RevWalk rw, bool checkObjects, IProgressMonitor pm) {
		foreach (RevCommit p in c.Parents) {
			if (c.Tree.Equals(p.Tree)) {
				return;
			}
		}
		ObjectReader reader = rw.ObjectReader;
		using (TreeWalk tw = new TreeWalk(reader))
		{
			tw.IsRecursive = false;
			tw.AddTree(c.Tree);
			pm.Update(1);
			foreach (RevCommit p in c.Parents) {
				tw.AddTree(p.Tree);
				pm.Update(1);
			}
			while (tw.Next()) {
				if (tw.GetFileMode(0) == FileMode.Missing) {
					continue;
					// Object deleted or moved
				}
				if (tw.GetFileMode(0) == FileMode.Gitlink) {
					continue;
					// Skip submodule entries
				}
				ObjectId newObjId = tw.GetObjectId(0);
				if (MatchesAnyParent(tw, newObjId)) {
					continue;
					// matched via object ids
				}
				if (!tw.IsSubtree) {
					/*
					 * Blob case. objectsInPack are already in the object
					 * database, but the map lookup is faster than the database
					 * search, so try the map lookup first.
					 */
					if (!objectsInPack.Contains(newObjId) && (checkObjects || !reader.Has(newObjId))) {
						throw new MissingObjectException(newObjId, tw.GetFileMode(0).ObjectType);
					}
				}
				else {
					// Subtree case
					if (objectsInPack.Contains(newObjId)) {
						tw.EnterSubtree();
						pm.Update(1 + c.ParentCount);
					}
					else if (checkObjects || !reader.Has(newObjId)) {
						throw new MissingObjectException(newObjId, FileMode.Tree.ObjectType);
					}
				}
				// Else object is in the database
			}
		}
	}

	/// <summary>
	/// Parses an object, throwing UncheckedIOException on failure. For use with
	/// streams.
	/// </summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="id">the object ID</param>
	/// <returns>the parsed object</returns>
	private static RevObject ParseAnyUnchecked(RevWalk rw, ObjectId id) {
		try {
			return rw.ParseAny(id);
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	/// <summary>
	/// Parses an object as a commit, peeling tags if necessary. Returns null if
	/// the object is not a commit or cannot be peeled to a commit. Throws
	/// UncheckedIOException on other I/O failures. For use with streams.
	/// </summary>
	/// <param name="rw">the RevWalk to use</param>
	/// <param name="id">the object ID</param>
	/// <returns>the parsed commit, or null</returns>
	private static RevCommit ParseCommitOrNull(RevWalk rw, ObjectId id) {
		try {
			return rw.ParseCommit(id);
		}
		catch (IncorrectObjectTypeException e) {
			return null;
		}
		catch (System.IO.IOException e) {
			throw new UncheckedIOException(e);
		}
	}

	/// <summary>
	/// Checks if the new object ID matches any parent tree's object ID at the
	/// current path.
	/// </summary>
	/// <param name="tw">the TreeWalk</param>
	/// <param name="newObjId">the new object ID</param>
	/// <returns>true if matches any parent</returns>
	private static bool MatchesAnyParent(TreeWalk tw, ObjectId newObjId) {
		for (int i = 1; i < tw.TreeCount; i++) {
			if (tw.GetFileMode(i) != FileMode.Missing && newObjId.Equals(tw.GetObjectId(i))) {
				return true;
			}
		}
		return false;
	}
}
