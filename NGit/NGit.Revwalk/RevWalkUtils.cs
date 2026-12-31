/*
 * Copyright (C) 2011-2012, Robin Stocker <robin@nibor.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;

/// <summary>Utility methods for <see cref="RevWalk"/>.</summary>
public sealed class RevWalkUtils {
	private RevWalkUtils() {
		// Utility class
	}

	/// <summary>
	/// Count the number of commits that are reachable from <c>start</c>
	/// until a commit that is reachable from <c>end</c> is encountered. In
	/// other words, count the number of commits that are in <c>start</c>,
	/// but not in <c>end</c>.
	/// </summary>
	/// <param name="walk">the rev walk to use</param>
	/// <param name="start">the commit to start counting from</param>
	/// <param name="end">
	/// the commit where counting should end, or null if counting
	///            should be done until there are no more commits
	/// </param>
	/// <returns>the number of commits</returns>
	/// <exception cref="MissingObjectException">if object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if object has unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Note that this method calls
	/// <see cref="RevWalk.Reset"/> at the beginning. Also
	/// note that the existing rev filter on the walk is left as-is, so be sure
	/// to set the right rev filter before calling this method.
	/// </remarks>
	public static int Count(RevWalk walk, RevCommit start, RevCommit end) {
		return Find(walk, start, end).Size();
	}

	/// <summary>
	/// Find commits that are reachable from <c>start</c> until a commit
	/// that is reachable from <c>end</c> is encountered. In other words,
	/// Find of commits that are in <c>start</c>, but not in
	/// <c>end</c>.
	/// </summary>
	/// <param name="walk">the rev walk to use</param>
	/// <param name="start">the commit to start counting from</param>
	/// <param name="end">
	/// the commit where counting should end, or null if counting
	///            should be done until there are no more commits
	/// </param>
	/// <returns>the commits found</returns>
	/// <exception cref="MissingObjectException">if object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if object has unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Note that this method calls
	/// <see cref="RevWalk.Reset"/> at the beginning. Also
	/// note that the existing rev filter on the walk is left as-is, so be sure
	/// to set the right rev filter before calling this method.
	/// </remarks>
	public static List<RevCommit> Find(RevWalk walk, RevCommit start, RevCommit end) {
		walk.Reset();
		walk.MarkStart(start);
		if (end != null) {
			walk.MarkUninteresting(end);
		}
		List<RevCommit> commits = new ArrayList<RevCommit>();
		foreach (RevCommit c in walk) {
			commits.Add(c);
		}
		return commits;
	}

	/// <summary>
	/// Find the list of branches a given commit is reachable from when following
	/// parents.
	/// </summary>
	/// <param name="commit">the commit we are looking at</param>
	/// <param name="revWalk">The RevWalk to be used.</param>
	/// <param name="refs">the set of branches we want to see reachability from</param>
	/// <returns>the list of branches a given commit is reachable from</returns>
	/// <exception cref="MissingObjectException">if object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if object has unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// Note that this method calls
	/// <see cref="RevWalk.Reset"/> at the beginning.
	/// </para><para>
	/// In order to improve performance this method assumes clock skew among
	/// committers is never larger than 24 hours.</para>
	/// </remarks>
	public static List<IRef> FindBranchesReachableFrom(RevCommit commit, RevWalk revWalk, Collection<IRef> refs) {
		return FindBranchesReachableFrom(commit, revWalk, refs, NullProgressMonitor.Instance);
	}

	/// <summary>
	/// Find the list of branches a given commit is reachable from when following
	/// parents.
	/// </summary>
	/// <param name="commit">the commit we are looking at</param>
	/// <param name="revWalk">The RevWalk to be used.</param>
	/// <param name="refs">the set of branches we want to see reachability from</param>
	/// <param name="monitor">the callback for progress and cancellation</param>
	/// <returns>the list of branches a given commit is reachable from</returns>
	/// <exception cref="MissingObjectException">if object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if object has unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// <para>
	/// Note that this method calls
	/// <see cref="RevWalk.Reset"/> at the beginning.
	/// </para><para>
	/// In order to improve performance this method assumes clock skew among
	/// committers is never larger than 24 hours.</para>
	/// </remarks>
	public static List<IRef> FindBranchesReachableFrom(RevCommit commit, RevWalk revWalk, Collection<IRef> refs, IProgressMonitor monitor) {
		// Make sure commit is from the same RevWalk
		commit = revWalk.ParseCommit(commit.Id);
		revWalk.Reset();
		List<IRef> filteredRefs = new ArrayList<IRef>();
		monitor.BeginTask(JGitText.Get().searchForReachableBranches, refs.Size());
		int SKEW = 24 * 3600;
		// one day clock skew
		foreach (IRef @ref in refs) {
			RevObject maybehead = revWalk.ParseAny(@ref.ObjectId);
			if (!(maybehead is RevCommit)) {
				continue;
			}
			RevCommit headCommit = (RevCommit)maybehead;
			// if commit is in the ref branch, then the tip of ref should be
			// newer than the commit we are looking for. Allow for a large
			// clock skew.
			if (headCommit.CommitTime + SKEW < commit.CommitTime) {
				continue;
			}
			filteredRefs.Add(@ref);
		}
		List<IRef> result = revWalk.GetMergedInto(commit, filteredRefs, monitor);
		monitor.EndTask();
		return result;
	}

	/// <summary>
	/// If not already parsed, parses the headers of the given commit using the
	/// given Rev Walker
	/// </summary>
	/// <param name="commit">The commit to parse</param>
	/// <param name="walker">The RevWalk to be used</param>
	/// <exception cref="MissingObjectException">if the object is missing</exception>
	/// <exception cref="IncorrectObjectTypeException">if the object has an unexpected type</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal static void EnsureHeadersParsed(RevCommit commit, RevWalk walker) {
		if ((commit.flags & RevWalk.Parsed) == 0) {
			commit.ParseHeaders(walker);
		}
	}
}
