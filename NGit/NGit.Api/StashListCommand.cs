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
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using ReflogEntry = NGit.ReflogEntry;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Command class to list the stashed commits in a repository.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"
 *      >Git documentation about Stash</a>
 */
public class StashListCommand : GitCommand<Collection<RevCommit>> {
	/*
	 * Create a new stash list command
	 *
	 * @param repo a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public StashListCommand(Repository repo) : base(repo) {
	}

	public override Collection<RevCommit> Call() {
		CheckCallable();
		try {
			if (repo.ExactRef(Constants.R_STASH) == null) {
				return Collections.EmptyList<RevCommit>();
			}
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.R_STASH), e);
		}
		ReflogCommand refLog = new ReflogCommand(repo);
		refLog.SetRef(Constants.R_STASH);
		Collection<ReflogEntry> stashEntries = refLog.Call();
		if (stashEntries.IsEmpty()) {
			return Collections.EmptyList<RevCommit>();
		}
		List<RevCommit> stashCommits = new ArrayList<RevCommit>(stashEntries.Size());
		using (RevWalk walk = new RevWalk(repo))
		{
			foreach (ReflogEntry entry in stashEntries) {
				try {
					stashCommits.Add(walk.ParseCommit(entry.GetNewId()));
				}
				catch (System.IO.IOException e) {
					throw new JGitInternalException(MessageFormat.Format(JGitText.Get().cannotReadCommit, entry.GetNewId()), e);
				}
			}
		}
		return stashCommits;
	}
}
