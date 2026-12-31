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
		[Sharpen.JavaName("OK")] public static readonly Status Ok = (Status)new Status_1().Init("OK", 0);

		internal sealed class Status_2 : RebaseResult.Status {
			internal Status_2() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Aborted; the original HEAD was restored</summary>
		[Sharpen.JavaName("ABORTED")] public static readonly Status Aborted = (Status)new Status_2().Init("ABORTED", 1);

		internal sealed class Status_3 : RebaseResult.Status {
			internal Status_3() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Stopped due to a conflict; must either abort or resolve or skip</summary>
		[Sharpen.JavaName("STOPPED")] public static readonly Status Stopped = (Status)new Status_3().Init("STOPPED", 2);

		internal sealed class Status_4 : RebaseResult.Status {
			internal Status_4() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Stopped for editing in the context of an interactive rebase</summary>
		[Sharpen.JavaName("EDIT")] public static readonly Status Edit = (Status)new Status_4().Init("EDIT", 3);

		internal sealed class Status_5 : RebaseResult.Status {
			internal Status_5() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Failed; the original HEAD was restored</summary>
		[Sharpen.JavaName("FAILED")] public static readonly Status Failed = (Status)new Status_5().Init("FAILED", 4);

		internal sealed class Status_6 : RebaseResult.Status {
			internal Status_6() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>
		/// The repository contains uncommitted changes and the rebase is not a
		/// fast-forward
		/// </summary>
		[Sharpen.JavaName("UNCOMMITTED_CHANGES")] public static readonly Status UncommittedChanges = (Status)new Status_6().Init("UNCOMMITTED_CHANGES", 5);

		internal sealed class Status_7 : RebaseResult.Status {
			internal Status_7() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Conflicts: checkout of target HEAD failed</summary>
		[Sharpen.JavaName("CONFLICTS")] public static readonly Status Conflicts = (Status)new Status_7().Init("CONFLICTS", 6);

		internal sealed class Status_8 : RebaseResult.Status {
			internal Status_8() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Already up-to-date</summary>
		[Sharpen.JavaName("UP_TO_DATE")] public static readonly Status UpToDate = (Status)new Status_8().Init("UP_TO_DATE", 7);

		internal sealed class Status_9 : RebaseResult.Status {
			internal Status_9() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Fast-forward, HEAD points to the new commit</summary>
		[Sharpen.JavaName("FAST_FORWARD")] public static readonly Status FastForward = (Status)new Status_9().Init("FAST_FORWARD", 8);

		internal sealed class Status_10 : RebaseResult.Status {
			internal Status_10() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Continue with nothing left to commit (possibly want skip).</summary>
		[Sharpen.JavaName("NOTHING_TO_COMMIT")] public static readonly Status NothingToCommit = (Status)new Status_10().Init("NOTHING_TO_COMMIT", 9);

		internal sealed class Status_11 : RebaseResult.Status {
			internal Status_11() {
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Interactive rebase has been prepared</summary>
		[Sharpen.JavaName("INTERACTIVE_PREPARED")] public static readonly Status InteractivePrepared = (Status)new Status_11().Init("INTERACTIVE_PREPARED", 10);

		internal sealed class Status_12 : RebaseResult.Status {
			internal Status_12() {
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Applying stash resulted in conflicts</summary>
		[Sharpen.JavaName("STASH_APPLY_CONFLICTS")] public static readonly Status StashApplyConflicts = (Status)new Status_12().Init("STASH_APPLY_CONFLICTS", 11);

		private static readonly Status[] values_ = { Ok, Aborted, Stopped, Edit, Failed, UncommittedChanges, Conflicts, UpToDate, FastForward, NothingToCommit, InteractivePrepared, StashApplyConflicts };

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

	[Sharpen.JavaName("OK_RESULT")] internal static readonly RebaseResult OkResult = new RebaseResult(RebaseResult.Status.Ok);

	[Sharpen.JavaName("ABORTED_RESULT")] internal static readonly RebaseResult AbortedResult = new RebaseResult(RebaseResult.Status.Aborted);

	[Sharpen.JavaName("UP_TO_DATE_RESULT")] internal static readonly RebaseResult UpToDateResult = new RebaseResult(RebaseResult.Status.UpToDate);

	[Sharpen.JavaName("FAST_FORWARD_RESULT")] internal static readonly RebaseResult FastForwardResult = new RebaseResult(RebaseResult.Status.FastForward);

	[Sharpen.JavaName("NOTHING_TO_COMMIT_RESULT")] internal static readonly RebaseResult NothingToCommitResult = new RebaseResult(RebaseResult.Status.NothingToCommit);

	[Sharpen.JavaName("INTERACTIVE_PREPARED_RESULT")] internal static readonly RebaseResult InteractivePreparedResult = new RebaseResult(RebaseResult.Status.InteractivePrepared);

	[Sharpen.JavaName("STASH_APPLY_CONFLICTS_RESULT")] internal static readonly RebaseResult StashApplyConflictsResult = new RebaseResult(RebaseResult.Status.StashApplyConflicts);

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

	/// <summary>Create <c>RebaseResult</c> with status <see cref="RebaseResult.Status.Failed"/></summary>
	/// <param name="failingPaths">list of paths causing this rebase to fail</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult Failed(Map<string, ResolveMerger.MergeFailureReason> failingPaths) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.Failed);
		result.failingPaths = failingPaths;
		return result;
	}

	/// <summary>Create <c>RebaseResult</c> with status <see cref="RebaseResult.Status.Conflicts"/></summary>
	/// <param name="conflicts">the list of conflicting paths</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult Conflicts(List<string> conflicts) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.Conflicts);
		result.conflicts = conflicts;
		return result;
	}

	/// <summary>
	/// Create <c>RebaseResult</c> with status
	/// <see cref="RebaseResult.Status.UncommittedChanges"/>
	/// </summary>
	/// <param name="uncommittedChanges">the list of paths</param>
	/// <returns>the RebaseResult</returns>
	internal static RebaseResult UncommittedChanges(List<string> uncommittedChanges) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.UncommittedChanges);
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
	/// <see cref="RebaseResult.Status.Stopped"/>, otherwise
	/// <c>null</c>
	/// </summary>
	/// <value>
	/// the current commit if status is
	///         <see cref="RebaseResult.Status.Stopped"/>,
	///         otherwise <c>null</c>
	/// </value>
	public virtual RevCommit CurrentCommit => currentCommit;

	/// <summary>Get the list of paths causing this rebase to fail</summary>
	/// <value>
	/// the list of paths causing this rebase to fail (see
	///         <see cref="ResolveMerger.GetFailingPaths"/>
	///         for details) if status is
	///         <see cref="RebaseResult.Status.Failed"/>,
	///         otherwise <c>null</c>
	/// </value>
	public virtual Map<string, ResolveMerger.MergeFailureReason> FailingPaths => failingPaths;

	/// <summary>Get the list of conflicts</summary>
	/// <returns>
	/// the list of conflicts if status is
	///         <see cref="RebaseResult.Status.Conflicts"/>
	/// </returns>
	public virtual List<string> GetConflicts() {
		return conflicts;
	}

	/// <summary>Getter for the field <c>uncommittedChanges</c>.</summary>
	/// <returns>
	/// the list of uncommitted changes if status is
	///         <see cref="RebaseResult.Status.UncommittedChanges"/>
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
