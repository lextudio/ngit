/*
 * Copyright (C) 2011, GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using IReflogEntry = NGit.IReflogEntry;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Command class to list the stashed commits in a repository.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"/>
public class StashListCommand : GitCommand<Collection<RevCommit>> {
	/// <summary>Create a new stash list command</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public StashListCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override Collection<RevCommit> Call() {
		CheckCallable();
		try {
			if (repo.ExactRef(Constants.RStash) == null) {
				return Collections.EmptyList<RevCommit>();
			}
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.RStash), e);
		}
		ReflogCommand refLog = new ReflogCommand(repo);
		refLog.SetRef(Constants.RStash);
		Collection<IReflogEntry> stashEntries = refLog.Call();
		if (stashEntries.IsEmpty()) {
			return Collections.EmptyList<RevCommit>();
		}
		List<RevCommit> stashCommits = new ArrayList<RevCommit>(stashEntries.Size());
		using (RevWalk walk = new RevWalk(repo))
		{
			foreach (IReflogEntry entry in stashEntries) {
				try {
					stashCommits.Add(walk.ParseCommit(entry.NewId));
				}
				catch (System.IO.IOException e) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotReadCommit, entry.NewId), e);
				}
			}
		}
		return stashCommits;
	}
}
