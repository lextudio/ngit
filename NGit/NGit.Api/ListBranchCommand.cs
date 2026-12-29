/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com>
 * Copyright (C) 2014, Robin Stocker <robin@nibor.org> and others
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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using RevWalkUtils = NGit.Revwalk.RevWalkUtils;

/*
 * Used to obtain a list of branches.
 * <p>
 * In case HEAD is detached (it points directly to a commit), it is also
 * returned in the results.
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-branch.html"
 *      >Git documentation about Branch</a>
 */
public class ListBranchCommand : GitCommand<List<Ref>> {
	private ListBranchCommand.ListMode listMode;

	private string containsCommitish;

	/*
	 * The modes available for listing branches (corresponding to the -r and -a
	 * options)
	 */
	public class ListMode : Sharpen.Enum {
		/*
		 * Corresponds to the -a option (all branches)
		 */
		public static readonly ListMode ALL = (ListMode)new ListMode().Init("ALL", 0);

		/*
		 * Corresponds to the -r option (remote branches only)
		 */
		public static readonly ListMode REMOTE = (ListMode)new ListMode().Init("REMOTE", 1);

		private static readonly ListMode[] values_ = { ALL, REMOTE };

		public static ListMode[] Values() {
			return (ListMode[])values_.Clone();
		}

		public static ListMode ValueOf(string name) {
			return (ListMode)Sharpen.Enum.ValueOf(typeof(ListMode), name);
		}
	}

	/*
	 * Constructor for ListBranchCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal ListBranchCommand(Repository repo) : base(repo) {
	}

	public override List<Ref> Call() {
		CheckCallable();
		List<Ref> resultRefs;
		try {
			Collection<Ref> refs = new ArrayList<Ref>();
			// Also return HEAD if it's detached
			Ref head = repo.ExactRef(Constants.HEAD);
			if (head != null && head.GetLeaf().GetName().Equals(Constants.HEAD)) {
				refs.Add(head);
			}
			if (listMode == null) {
				refs.AddAll(repo.GetRefDatabase().GetRefsByPrefix(Constants.R_HEADS));
			}
			else if (listMode == ListBranchCommand.ListMode.REMOTE) {
				refs.AddAll(repo.GetRefDatabase().GetRefsByPrefix(Constants.R_REMOTES));
			}
			else {
				refs.AddAll(repo.GetRefDatabase().GetRefsByPrefix(Constants.R_HEADS, Constants.R_REMOTES));
			}
			resultRefs = new ArrayList<Ref>(FilterRefs(refs));
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		Collections.Sort<Ref>(resultRefs, new ComparatorLambda<Ref>((o1, o2) => o1.GetName().CompareToOrdinal(o2.GetName())));
		SetCallable(false);
		return resultRefs;
	}

	private Collection<Ref> FilterRefs(Collection<Ref> refs) {
		if (containsCommitish == null) {
			return refs;
		}
		using (RevWalk walk = new RevWalk(repo))
		{
			ObjectId resolved = repo.Resolve(containsCommitish);
			if (resolved == null) {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, containsCommitish));
			}
			RevCommit containsCommit = walk.ParseCommit(resolved);
			return RevWalkUtils.FindBranchesReachableFrom(containsCommit, walk, refs);
		}
	}

	/*
	 * Set the list mode
	 *
	 * @param listMode
	 *            optional: corresponds to the -r/-a options; by default, only
	 *            local branches will be listed
	 * @return this instance
	 */
	public virtual ListBranchCommand SetListMode(ListBranchCommand.ListMode listMode) {
		CheckCallable();
		this.listMode = listMode;
		return this;
	}

	/*
	 * If this is set, only the branches that contain the specified commit-ish
	 * as an ancestor are returned.
	 *
	 * @param containsCommitish
	 *            a commit ID or ref name
	 * @return this instance
	 * @since 3.4
	 */
	public virtual ListBranchCommand SetContains(string containsCommitish) {
		CheckCallable();
		this.containsCommitish = containsCommitish;
		return this;
	}
}
