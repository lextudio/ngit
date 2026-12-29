/*
 * Copyright (C) 2011, Ketan Padegaonkar <ketanpadegaonkar@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Used to obtain a list of tags.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"
 *      >Git documentation about Tag</a>
 */
public class ListTagCommand : GitCommand<List<Ref>> {
	private readonly RevWalk rw;

	private RevCommit commit;

	/*
	 * Constructor for ListTagCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal ListTagCommand(Repository repo) : base(repo) {
		rw = new RevWalk(repo);
	}

	/*
	 * Only list tags which contain the specified commit.
	 *
	 * @param commit
	 *            the specified commit
	 * @return this command
	 * @throws IOException
	 *             if an IO error occurred
	 * @throws IncorrectObjectTypeException
	 *             if commit has an incorrect object type
	 * @throws MissingObjectException
	 *             if the commit is missing
	 *
	 * @since 6.6
	 */
	public virtual ListTagCommand SetContains(AnyObjectId commit) {
		CheckCallable();
		this.commit = rw.ParseCommit(commit);
		return this;
	}

	public override List<Ref> Call() {
		CheckCallable();
		List<Ref> tags;
		try {
			List<Ref> refList = repo.GetRefDatabase().GetRefsByPrefix(Constants.R_TAGS);
			if (commit != null) {
				// if body is retained #getMergedInto needs to access data not
				// available in commit graph which is slower
				rw.SetRetainBody(false);
				tags = rw.GetMergedInto(commit, refList);
			}
			else {
				tags = new ArrayList<Ref>(refList);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		finally {
			rw.Close();
		}
		Collections.Sort<Ref>(tags, new ComparatorLambda<Ref>((o1, o2) => o1.GetName().CompareToOrdinal(o2.GetName())));
		SetCallable(false);
		return tags;
	}
}
