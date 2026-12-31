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
using IRef = NGit.IRef;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Used to obtain a list of tags.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-tag.html"/>
public class ListTagCommand : GitCommand<List<IRef>> {
	private readonly RevWalk rw;

	private RevCommit commit;

	/// <summary>Constructor for ListTagCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal ListTagCommand(global::NGit.Repository repo) : base(repo) {
		rw = new RevWalk(repo);
	}

	/// <summary>Only list tags which contain the specified commit.</summary>
	/// <param name="commit">the specified commit</param>
	/// <returns>this command</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="IncorrectObjectTypeException">if commit has an incorrect object type</exception>
	/// <exception cref="MissingObjectException">if the commit is missing</exception>
	public virtual ListTagCommand SetContains(AnyObjectId commit) {
		CheckCallable();
		this.commit = rw.ParseCommit(commit);
		return this;
	}

	public override List<IRef> Call() {
		CheckCallable();
		List<IRef> tags;
		try {
			List<IRef> refList = repo.RefDatabase.GetRefsByPrefix(Constants.RTags);
			if (commit != null) {
				// if body is retained #getMergedInto needs to access data not
				// available in commit graph which is slower
				rw.RetainBody = false;
				tags = rw.GetMergedInto(commit, refList);
			}
			else {
				tags = new ArrayList<IRef>(refList);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		finally {
			rw.Close();
		}
		Collections.Sort<IRef>(tags, new ComparatorLambda<IRef>((o1, o2) => o1.Name.CompareToOrdinal(o2.Name)));
		SetCallable(false);
		return tags;
	}
}
