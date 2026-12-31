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
using IRef = NGit.IRef;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using RevWalkUtils = NGit.Revwalk.RevWalkUtils;

/// <summary>Used to obtain a list of branches.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-branch.html"/>
/// <remarks>
/// In case HEAD is detached (it points directly to a commit), it is also
/// returned in the results.
/// </remarks>
public class ListBranchCommand : GitCommand<List<IRef>> {
	private ListBranchCommand.ListMode listMode;

	private string containsCommitish;

	/// <summary>
	/// The modes available for listing branches (corresponding to the -r and -a
	/// options)
	/// </summary>
	public class ListMode : Sharpen.Enum {
		/// <summary>Corresponds to the -a option (all branches)</summary>
		public static readonly ListMode ALL = (ListMode)new ListMode().Init("ALL", 0);

		/// <summary>Corresponds to the -r option (remote branches only)</summary>
		[Sharpen.JavaName("REMOTE")] public static readonly ListMode Remote = (ListMode)new ListMode().Init("REMOTE", 1);

		private static readonly ListMode[] values_ = { ALL, Remote };

		public static ListMode[] Values() {
			return (ListMode[])values_.Clone();
		}

		public static ListMode ValueOf(string name) {
			return (ListMode)Sharpen.Enum.ValueOf(typeof(ListMode), name);
		}
	}

	/// <summary>Constructor for ListBranchCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal ListBranchCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override List<IRef> Call() {
		CheckCallable();
		List<IRef> resultRefs;
		try {
			Collection<IRef> refs = new ArrayList<IRef>();
			// Also return HEAD if it's detached
			IRef head = repo.ExactRef(Constants.Head);
			if (head != null && head.Leaf.Name.Equals(Constants.Head)) {
				refs.Add(head);
			}
			if (listMode == null) {
				refs.AddAll(repo.RefDatabase.GetRefsByPrefix(Constants.RHeads));
			}
			else if (listMode == ListBranchCommand.ListMode.Remote) {
				refs.AddAll(repo.RefDatabase.GetRefsByPrefix(Constants.RRemotes));
			}
			else {
				refs.AddAll(repo.RefDatabase.GetRefsByPrefix(Constants.RHeads, Constants.RRemotes));
			}
			resultRefs = new ArrayList<IRef>(FilterRefs(refs));
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		Collections.Sort<IRef>(resultRefs, new ComparatorLambda<IRef>((o1, o2) => o1.Name.CompareToOrdinal(o2.Name)));
		SetCallable(false);
		return resultRefs;
	}

	private Collection<IRef> FilterRefs(Collection<IRef> refs) {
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

	/// <summary>Set the list mode</summary>
	/// <param name="listMode">
	/// optional: corresponds to the -r/-a options; by default, only
	///            local branches will be listed
	/// </param>
	/// <returns>this instance</returns>
	public virtual ListBranchCommand SetListMode(ListBranchCommand.ListMode listMode) {
		CheckCallable();
		this.listMode = listMode;
		return this;
	}

	/// <summary>
	/// If this is set, only the branches that contain the specified commit-ish
	/// as an ancestor are returned.
	/// </summary>
	/// <param name="containsCommitish">a commit ID or ref name</param>
	/// <returns>this instance</returns>
	public virtual ListBranchCommand SetContains(string containsCommitish) {
		CheckCallable();
		this.containsCommitish = containsCommitish;
		return this;
	}
}
