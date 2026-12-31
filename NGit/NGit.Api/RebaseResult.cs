/*
 * Copyright (C) 2010, 2013, Mathias Kinzler <mathias.kinzler@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ResolveMerger = NGit.Merge.ResolveMerger;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>The result of a <see cref="RebaseCommand"/> execution</summary>
public class RebaseResult {
	/// <summary>The overall status</summary>
	public abstract class Status : Sharpen.Enum {
		internal sealed class Status_1 : RebaseResult.Status {
			internal Status_1() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Rebase was successful, HEAD points to the new commit</summary>
		public static readonly Status OK = (Status)new Status_1().Init("OK", 0);

		internal sealed class Status_2 : RebaseResult.Status {
			internal Status_2() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Aborted; the original HEAD was restored</summary>
		public static readonly Status ABORTED = (Status)new Status_2().Init("ABORTED", 1);

		internal sealed class Status_3 : RebaseResult.Status {
			internal Status_3() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Stopped due to a conflict; must either abort or resolve or skip</summary>
		public static readonly Status STOPPED = (Status)new Status_3().Init("STOPPED", 2);

		internal sealed class Status_4 : RebaseResult.Status {
			internal Status_4() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Stopped for editing in the context of an interactive rebase</summary>
		public static readonly Status EDIT = (Status)new Status_4().Init("EDIT", 3);

		internal sealed class Status_5 : RebaseResult.Status {
			internal Status_5() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Failed; the original HEAD was restored</summary>
		public static readonly Status FAILED = (Status)new Status_5().Init("FAILED", 4);

		internal sealed class Status_6 : RebaseResult.Status {
			internal Status_6() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>
		/// The repository contains uncommitted changes and the rebase is not a
		/// fast-forward
		/// </summary>
		public static readonly Status UNCOMMITTED_CHANGES = (Status)new Status_6().Init("UNCOMMITTED_CHANGES", 5);

		internal sealed class Status_7 : RebaseResult.Status {
			internal Status_7() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Conflicts: checkout of target HEAD failed</summary>
		public static readonly Status CONFLICTS = (Status)new Status_7().Init("CONFLICTS", 6);

		internal sealed class Status_8 : RebaseResult.Status {
			internal Status_8() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Already up-to-date</summary>
		public static readonly Status UP_TO_DATE = (Status)new Status_8().Init("UP_TO_DATE", 7);

		internal sealed class Status_9 : RebaseResult.Status {
			internal Status_9() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Fast-forward, HEAD points to the new commit</summary>
		public static readonly Status FAST_FORWARD = (Status)new Status_9().Init("FAST_FORWARD", 8);

		internal sealed class Status_10 : RebaseResult.Status {
			internal Status_10() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Continue with nothing left to commit (possibly want skip).</summary>
		public static readonly Status NOTHING_TO_COMMIT = (Status)new Status_10().Init("NOTHING_TO_COMMIT", 9);

		internal sealed class Status_11 : RebaseResult.Status {
			internal Status_11() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Interactive rebase has been prepared</summary>
		public static readonly Status INTERACTIVE_PREPARED = (Status)new Status_11().Init("INTERACTIVE_PREPARED", 10);

		internal sealed class Status_12 : RebaseResult.Status {
			internal Status_12() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Applying stash resulted in conflicts</summary>
		public static readonly Status STASH_APPLY_CONFLICTS = (Status)new Status_12().Init("STASH_APPLY_CONFLICTS", 11);

		private static readonly Status[] values_ = { OK, ABORTED, STOPPED, EDIT, FAILED, UNCOMMITTED_CHANGES, CONFLICTS, UP_TO_DATE, FAST_FORWARD, NOTHING_TO_COMMIT, INTERACTIVE_PREPARED, STASH_APPLY_CONFLICTS };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}

		/// <summary>Whether the rebase was successful</summary>
		/// <value>whether the status indicates a successful result</value>
		public abstract bool IsSuccessful { get; }
	}

	internal static readonly RebaseResult OK_RESULT = new RebaseResult(RebaseResult.Status.OK);

	internal static readonly RebaseResult ABORTED_RESULT = new RebaseResult(RebaseResult.Status.ABORTED);

	internal static readonly RebaseResult UP_TO_DATE_RESULT = new RebaseResult(RebaseResult.Status.UP_TO_DATE);

	internal static readonly RebaseResult FAST_FORWARD_RESULT = new RebaseResult(RebaseResult.Status.FAST_FORWARD);

	internal static readonly RebaseResult NOTHING_TO_COMMIT_RESULT = new RebaseResult(RebaseResult.Status.NOTHING_TO_COMMIT);

	internal static readonly RebaseResult INTERACTIVE_PREPARED_RESULT = new RebaseResult(RebaseResult.Status.INTERACTIVE_PREPARED);

	internal static readonly RebaseResult STASH_APPLY_CONFLICTS_RESULT = new RebaseResult(RebaseResult.Status.STASH_APPLY_CONFLICTS);

	private readonly RebaseResult.Status status;

	private readonly RevCommit currentCommit;

	private Map<string, ResolveMerger.MergeFailureReason> failingPaths;

	private List<string> conflicts;

	private List<string> uncommittedChanges;

	private RebaseResult(RebaseResult.Status status) {
		this.status = status;
		currentCommit = null;
	}

	private RebaseResult(RebaseResult.Status status, RevCommit commit) {
		this.status = status;
		currentCommit = commit;
	}

	/// <summary>Create <c>RebaseResult</c></summary>
	/// <param name="status">the overall rebase status</param>
	/// <param name="commit">current commit</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult Result(RebaseResult.Status status, RevCommit commit) {
		return new RebaseResult(status, commit);
	}

	/// <summary>Create <c>RebaseResult</c> with status <see cref="RebaseResult.Status.FAILED"/></summary>
	/// <param name="failingPaths">list of paths causing this rebase to fail</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult Failed(Map<string, ResolveMerger.MergeFailureReason> failingPaths) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.FAILED);
		result.failingPaths = failingPaths;
		return result;
	}

	/// <summary>Create <c>RebaseResult</c> with status <see cref="RebaseResult.Status.CONFLICTS"/></summary>
	/// <param name="conflicts">the list of conflicting paths</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult Conflicts(List<string> conflicts) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.CONFLICTS);
		result.conflicts = conflicts;
		return result;
	}

	/// <summary>
	/// Create <c>RebaseResult</c> with status
	/// <see cref="RebaseResult.Status.UNCOMMITTED_CHANGES"/>
	/// </summary>
	/// <param name="uncommittedChanges">the list of paths</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult UncommittedChanges(List<string> uncommittedChanges) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.UNCOMMITTED_CHANGES);
		result.uncommittedChanges = uncommittedChanges;
		return result;
	}

	/// <summary>Get the status</summary>
	/// <returns>the overall status</returns>
	public virtual RebaseResult.Status GetStatus() {
		return status;
	}

	/// <summary>
	/// Get the current commit if status is
	/// <see cref="RebaseResult.Status.STOPPED"/>, otherwise
	/// <c>null</c>
	/// </summary>
	/// <value>
	/// the current commit if status is
	///         <see cref="RebaseResult.Status.STOPPED"/>,
	///         otherwise <c>null</c>
	/// </value>
	public virtual RevCommit CurrentCommit => currentCommit;

	/// <summary>Get the list of paths causing this rebase to fail</summary>
	/// <value>
	/// the list of paths causing this rebase to fail (see
	///         <see cref="ResolveMerger.GetFailingPaths"/>
	///         for details) if status is
	///         <see cref="RebaseResult.Status.FAILED"/>,
	///         otherwise <c>null</c>
	/// </value>
	public virtual Map<string, ResolveMerger.MergeFailureReason> FailingPaths => failingPaths;

	/// <summary>Get the list of conflicts</summary>
	/// <returns>
	/// the list of conflicts if status is
	///         <see cref="RebaseResult.Status.CONFLICTS"/>
	/// </returns>
	public virtual List<string> GetConflicts() {
		return conflicts;
	}

	/// <summary>Getter for the field <c>uncommittedChanges</c>.</summary>
	/// <returns>
	/// the list of uncommitted changes if status is
	///         <see cref="RebaseResult.Status.UNCOMMITTED_CHANGES"/>
	/// </returns>
	public virtual List<string> GetUncommittedChanges() {
		return uncommittedChanges;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder("RebaseResult[");
		sb.Append(status);
		switch (status.Ordinal()) {
		case 6 /* CONFLICTS */:
			sb.Append(" Conflicts: ");
			sb.Append(conflicts.Size());
			break;
		case 2 /* STOPPED */:
			sb.Append(" At commit : ");
			sb.Append(currentCommit);
			break;
		case 4 /* FAILED */:
			sb.Append(" Failed Paths : ");
			sb.Append(failingPaths.Size());
			sb.Append(", reasons ");
			sb.Append(EnumSet.CopyOf<ResolveMerger.MergeFailureReason>(failingPaths.Values()));
			break;
		case 5 /* UNCOMMITTED_CHANGES */:
			sb.Append(" Uncommitted Changes :");
			sb.Append(uncommittedChanges.Size());
			break;
		default:
			break;
		}
		sb.Append("]");
		return sb.ToString();
	}
}
