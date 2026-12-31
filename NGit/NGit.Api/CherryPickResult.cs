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
using IRef = NGit.IRef;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>Encapsulates the result of a <see cref="CherryPickCommand"/>.</summary>
public class CherryPickResult {
	/// <summary>The cherry-pick status</summary>
	public class CherryPickStatus : Sharpen.Enum {
		internal sealed class CherryPickStatus_1 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_1() {
			}

			public override string ToString() {
				return "Ok";
				//$NON-NLS-1$
			}
		}

		/// <summary>Cherry-pick succeeded</summary>
		[Sharpen.JavaName("OK")] public static readonly CherryPickStatus Ok = (CherryPickStatus)new CherryPickStatus_1().Init("OK", 0);

		internal sealed class CherryPickStatus_2 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_2() {
			}

			public override string ToString() {
				return "Failed";
				//$NON-NLS-1$
			}
		}

		/// <summary>Cherry-pick failed</summary>
		[Sharpen.JavaName("FAILED")] public static readonly CherryPickStatus Failed = (CherryPickStatus)new CherryPickStatus_2().Init("FAILED", 1);

		internal sealed class CherryPickStatus_3 : CherryPickResult.CherryPickStatus {
			internal CherryPickStatus_3() {
			}

			public override string ToString() {
				return "Conflicting";
				//$NON-NLS-1$
			}
		}

		/// <summary>Cherry-pick found conflicts to be resolved</summary>
		[Sharpen.JavaName("CONFLICTING")] public static readonly CherryPickStatus Conflicting = (CherryPickStatus)new CherryPickStatus_3().Init("CONFLICTING", 2);

		private static readonly CherryPickStatus[] values_ = { Ok, Failed, Conflicting };

		public static CherryPickStatus[] Values() {
			return (CherryPickStatus[])values_.Clone();
		}

		public static CherryPickStatus ValueOf(string name) {
			return (CherryPickStatus)Sharpen.Enum.ValueOf(typeof(CherryPickStatus), name);
		}
	}

	private readonly CherryPickResult.CherryPickStatus status;

	private readonly RevCommit newHead;

	private readonly List<IRef> cherryPickedRefs;

	private readonly Map<string, ResolveMerger.MergeFailureReason> failingPaths;

	/// <summary>Constructor for CherryPickResult</summary>
	/// <param name="newHead">commit the head points at after this cherry-pick</param>
	/// <param name="cherryPickedRefs">list of successfully cherry-picked <c>Ref</c>'s</param>
	public CherryPickResult(RevCommit newHead, List<IRef> cherryPickedRefs) {
		this.status = CherryPickResult.CherryPickStatus.Ok;
		this.newHead = newHead;
		this.cherryPickedRefs = cherryPickedRefs;
		this.failingPaths = null;
	}

	/// <summary>Constructor for CherryPickResult</summary>
	/// <param name="failingPaths">
	/// list of paths causing this cherry-pick to fail (see
	///            <see cref="ResolveMerger.GetFailingPaths"/>
	///            for details)
	/// </param>
	public CherryPickResult(Map<string, ResolveMerger.MergeFailureReason> failingPaths) {
		this.status = CherryPickResult.CherryPickStatus.Failed;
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

	/// <summary>
	/// A <c>CherryPickResult</c> with status
	/// <see cref="CherryPickResult.CherryPickStatus.Conflicting"/>
	/// </summary>
	[Sharpen.JavaName("CONFLICT")] public static readonly CherryPickResult Conflict = new CherryPickResult(CherryPickResult.CherryPickStatus.Conflicting);

	/// <summary>Get status</summary>
	/// <value>the status this cherry-pick resulted in</value>
	public virtual CherryPickResult.CherryPickStatus Status => status;

	/// <summary>Get the new head after this cherry-pick</summary>
	/// <value>
	/// the commit the head points at after this cherry-pick,
	///         <c>null</c> if <see cref="CherryPickResult.Status"/> is not
	///         <see cref="CherryPickResult.CherryPickStatus.Ok"/>
	/// </value>
	public virtual RevCommit NewHead => newHead;

	/// <summary>Get the cherry-picked <c>Ref</c>s</summary>
	/// <value>
	/// the list of successfully cherry-picked <c>Ref</c>'s,
	///         <c>null</c> if <see cref="CherryPickResult.Status"/> is not
	///         <see cref="CherryPickResult.CherryPickStatus.Ok"/>
	/// </value>
	public virtual List<IRef> CherryPickedRefs => cherryPickedRefs;

	/// <summary>Get the list of paths causing this cherry-pick to fail</summary>
	/// <value>
	/// the list of paths causing this cherry-pick to fail (see
	///         <see cref="ResolveMerger.GetFailingPaths"/>
	///         for details), <c>null</c> if <see cref="CherryPickResult.Status"/> is not
	///         <see cref="CherryPickResult.CherryPickStatus.Failed"/>
	/// </value>
	public virtual Map<string, ResolveMerger.MergeFailureReason> FailingPaths => failingPaths;
}
