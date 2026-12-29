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

/*
 * The result of a {@link org.eclipse.jgit.api.RebaseCommand} execution
 */
public class RebaseResult {
	/*
	 * The overall status
	 */
	public abstract class Status : Sharpen.Enum {
		internal sealed class Status_1 : RebaseResult.Status {
			internal Status_1() {
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Rebase was successful, HEAD points to the new commit
		 */
		public static readonly Status OK = (Status)new Status_1().Init("OK", 0);

		internal sealed class Status_2 : RebaseResult.Status {
			internal Status_2() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Aborted; the original HEAD was restored
		 */
		public static readonly Status ABORTED = (Status)new Status_2().Init("ABORTED", 1);

		internal sealed class Status_3 : RebaseResult.Status {
			internal Status_3() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Stopped due to a conflict; must either abort or resolve or skip
		 */
		public static readonly Status STOPPED = (Status)new Status_3().Init("STOPPED", 2);

		internal sealed class Status_4 : RebaseResult.Status {
			internal Status_4() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Stopped for editing in the context of an interactive rebase
		 *
		 * @since 3.2
		 */
		public static readonly Status EDIT = (Status)new Status_4().Init("EDIT", 3);

		internal sealed class Status_5 : RebaseResult.Status {
			internal Status_5() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Failed; the original HEAD was restored
		 */
		public static readonly Status FAILED = (Status)new Status_5().Init("FAILED", 4);

		internal sealed class Status_6 : RebaseResult.Status {
			internal Status_6() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * The repository contains uncommitted changes and the rebase is not a
		 * fast-forward
		 *
		 * @since 3.2
		 */
		public static readonly Status UNCOMMITTED_CHANGES = (Status)new Status_6().Init("UNCOMMITTED_CHANGES", 5);

		internal sealed class Status_7 : RebaseResult.Status {
			internal Status_7() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Conflicts: checkout of target HEAD failed
		 */
		public static readonly Status CONFLICTS = (Status)new Status_7().Init("CONFLICTS", 6);

		internal sealed class Status_8 : RebaseResult.Status {
			internal Status_8() {
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Already up-to-date
		 */
		public static readonly Status UP_TO_DATE = (Status)new Status_8().Init("UP_TO_DATE", 7);

		internal sealed class Status_9 : RebaseResult.Status {
			internal Status_9() {
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Fast-forward, HEAD points to the new commit
		 */
		public static readonly Status FAST_FORWARD = (Status)new Status_9().Init("FAST_FORWARD", 8);

		internal sealed class Status_10 : RebaseResult.Status {
			internal Status_10() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Continue with nothing left to commit (possibly want skip).
		 *
		 * @since 2.0
		 */
		public static readonly Status NOTHING_TO_COMMIT = (Status)new Status_10().Init("NOTHING_TO_COMMIT", 9);

		internal sealed class Status_11 : RebaseResult.Status {
			internal Status_11() {
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Interactive rebase has been prepared
		 * @since 3.2
		 */
		public static readonly Status INTERACTIVE_PREPARED = (Status)new Status_11().Init("INTERACTIVE_PREPARED", 10);

		internal sealed class Status_12 : RebaseResult.Status {
			internal Status_12() {
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Applying stash resulted in conflicts
		 *
		 * @since 3.2
		 */
		public static readonly Status STASH_APPLY_CONFLICTS = (Status)new Status_12().Init("STASH_APPLY_CONFLICTS", 11);

		private static readonly Status[] values_ = { OK, ABORTED, STOPPED, EDIT, FAILED, UNCOMMITTED_CHANGES, CONFLICTS, UP_TO_DATE, FAST_FORWARD, NOTHING_TO_COMMIT, INTERACTIVE_PREPARED, STASH_APPLY_CONFLICTS };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}

		/*
		 * Whether the rebase was successful
		 *
		 * @return whether the status indicates a successful result
		 */
		public abstract bool IsSuccessful();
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

	/*
	 * Create <code>RebaseResult</code>
	 *
	 * @param status
	 *            the overall rebase status
	 * @param commit
	 *            current commit
	 * @return the RebaseResult
	 */
	internal static RebaseResult Result(RebaseResult.Status status, RevCommit commit) {
		return new RebaseResult(status, commit);
	}

	/*
	 * Create <code>RebaseResult</code> with status {@link Status#FAILED}
	 *
	 * @param failingPaths
	 *            list of paths causing this rebase to fail
	 * @return the RebaseResult
	 */
	internal static RebaseResult Failed(Map<string, ResolveMerger.MergeFailureReason> failingPaths) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.FAILED);
		result.failingPaths = failingPaths;
		return result;
	}

	/*
	 * Create <code>RebaseResult</code> with status {@link Status#CONFLICTS}
	 *
	 * @param conflicts
	 *            the list of conflicting paths
	 * @return the RebaseResult
	 */
	internal static RebaseResult Conflicts(List<string> conflicts) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.CONFLICTS);
		result.conflicts = conflicts;
		return result;
	}

	/*
	 * Create <code>RebaseResult</code> with status
	 * {@link Status#UNCOMMITTED_CHANGES}
	 *
	 * @param uncommittedChanges
	 *            the list of paths
	 * @return the RebaseResult
	 */
	internal static RebaseResult UncommittedChanges(List<string> uncommittedChanges) {
		RebaseResult result = new RebaseResult(RebaseResult.Status.UNCOMMITTED_CHANGES);
		result.uncommittedChanges = uncommittedChanges;
		return result;
	}

	/*
	 * Get the status
	 *
	 * @return the overall status
	 */
	public virtual RebaseResult.Status GetStatus() {
		return status;
	}

	/*
	 * Get the current commit if status is
	 * {@link org.eclipse.jgit.api.RebaseResult.Status#STOPPED}, otherwise
	 * <code>null</code>
	 *
	 * @return the current commit if status is
	 *         {@link org.eclipse.jgit.api.RebaseResult.Status#STOPPED},
	 *         otherwise <code>null</code>
	 */
	public virtual RevCommit GetCurrentCommit() {
		return currentCommit;
	}

	/*
	 * Get the list of paths causing this rebase to fail
	 *
	 * @return the list of paths causing this rebase to fail (see
	 *         {@link org.eclipse.jgit.merge.ResolveMerger#getFailingPaths()}
	 *         for details) if status is
	 *         {@link org.eclipse.jgit.api.RebaseResult.Status#FAILED},
	 *         otherwise <code>null</code>
	 */
	public virtual Map<string, ResolveMerger.MergeFailureReason> GetFailingPaths() {
		return failingPaths;
	}

	/*
	 * Get the list of conflicts
	 *
	 * @return the list of conflicts if status is
	 *         {@link org.eclipse.jgit.api.RebaseResult.Status#CONFLICTS}
	 */
	public virtual List<string> GetConflicts() {
		return conflicts;
	}

	/*
	 * <p>Getter for the field <code>uncommittedChanges</code>.</p>
	 *
	 * @return the list of uncommitted changes if status is
	 *         {@link org.eclipse.jgit.api.RebaseResult.Status#UNCOMMITTED_CHANGES}
	 * @since 3.2
	 */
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
