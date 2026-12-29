/*
 * Copyright (C) 2011, Philipp Thun <philipp.thun@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Ref = NGit.Ref;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.CherryPickCommand}.
 */
public class CherryPickResult {
	/*
	 * The cherry-pick status
	 */
	public class CherryPickStatus : Sharpen.Enum {
		internal sealed class CherryPickStatus_1 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_1() {
			}

			public override string ToString() {
				return "Ok";
				//$NON-NLS-1$
			}
		}

		/* Cherry-pick succeeded */
		public static readonly CherryPickStatus OK = (CherryPickStatus)new CherryPickStatus_1().Init("OK", 0);

		internal sealed class CherryPickStatus_2 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_2() {
			}

			public override string ToString() {
				return "Failed";
				//$NON-NLS-1$
			}
		}

		/* Cherry-pick failed */
		public static readonly CherryPickStatus FAILED = (CherryPickStatus)new CherryPickStatus_2().Init("FAILED", 1);

		internal sealed class CherryPickStatus_3 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_3() {
			}

			public override string ToString() {
				return "Conflicting";
				//$NON-NLS-1$
			}
		}

		/* Cherry-pick found conflicts to be resolved */
		public static readonly CherryPickStatus CONFLICTING = (CherryPickStatus)new CherryPickStatus_3().Init("CONFLICTING", 2);

		private static readonly CherryPickStatus[] values_ = { OK, FAILED, CONFLICTING };

		public static CherryPickStatus[] Values() {
			return (CherryPickStatus[])values_.Clone();
		}

		public static CherryPickStatus ValueOf(string name) {
			return (CherryPickStatus)Sharpen.Enum.ValueOf(typeof(CherryPickStatus), name);
		}
	}

	private readonly CherryPickResult.CherryPickStatus status;

	private readonly RevCommit newHead;

	private readonly List<Ref> cherryPickedRefs;

	private readonly Map<string, ResolveMerger.MergeFailureReason> failingPaths;

	/*
	 * Constructor for CherryPickResult
	 *
	 * @param newHead
	 *            commit the head points at after this cherry-pick
	 * @param cherryPickedRefs
	 *            list of successfully cherry-picked <code>Ref</code>'s
	 */
	public CherryPickResult(RevCommit newHead, List<Ref> cherryPickedRefs) {
		this.status = CherryPickResult.CherryPickStatus.OK;
		this.newHead = newHead;
		this.cherryPickedRefs = cherryPickedRefs;
		this.failingPaths = null;
	}

	/*
	 * Constructor for CherryPickResult
	 *
	 * @param failingPaths
	 *            list of paths causing this cherry-pick to fail (see
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#getFailingPaths()}
	 *            for details)
	 */
	public CherryPickResult(Map<string, ResolveMerger.MergeFailureReason> failingPaths) {
		this.status = CherryPickResult.CherryPickStatus.FAILED;
		this.newHead = null;
		this.cherryPickedRefs = null;
		this.failingPaths = failingPaths;
	}

	private CherryPickResult(CherryPickResult.CherryPickStatus status) {
		this.status = status;
		this.newHead = null;
		this.cherryPickedRefs = null;
		this.failingPaths = null;
	}

	/*
	 * A <code>CherryPickResult</code> with status
	 * {@link CherryPickStatus#CONFLICTING}
	 */
	public static readonly CherryPickResult CONFLICT = new CherryPickResult(CherryPickResult.CherryPickStatus.CONFLICTING);

	/*
	 * Get status
	 *
	 * @return the status this cherry-pick resulted in
	 */
	public virtual CherryPickResult.CherryPickStatus GetStatus() {
		return status;
	}

	/*
	 * Get the new head after this cherry-pick
	 *
	 * @return the commit the head points at after this cherry-pick,
	 *         <code>null</code> if {@link #getStatus} is not
	 *         {@link org.eclipse.jgit.api.CherryPickResult.CherryPickStatus#OK}
	 */
	public virtual RevCommit GetNewHead() {
		return newHead;
	}

	/*
	 * Get the cherry-picked {@code Ref}s
	 *
	 * @return the list of successfully cherry-picked <code>Ref</code>'s,
	 *         <code>null</code> if {@link #getStatus} is not
	 *         {@link org.eclipse.jgit.api.CherryPickResult.CherryPickStatus#OK}
	 */
	public virtual List<Ref> GetCherryPickedRefs() {
		return cherryPickedRefs;
	}

	/*
	 * Get the list of paths causing this cherry-pick to fail
	 *
	 * @return the list of paths causing this cherry-pick to fail (see
	 *         {@link org.eclipse.jgit.merge.ResolveMerger#getFailingPaths()}
	 *         for details), <code>null</code> if {@link #getStatus} is not
	 *         {@link org.eclipse.jgit.api.CherryPickResult.CherryPickStatus#FAILED}
	 */
	public virtual Map<string, ResolveMerger.MergeFailureReason> GetFailingPaths() {
		return failingPaths;
	}
}
