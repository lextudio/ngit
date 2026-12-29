/*
 * Copyright (C) 2008, Mike Ralphson <mike@abacus.co.uk>
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg.lists@dewire.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/*
 * Important state of the repository that affects what can and cannot bed
 * done. This is things like unhandled conflicted merges and unfinished rebase.
 *
 * The granularity and set of states are somewhat arbitrary. The methods
 * on the state are the only supported means of deciding what to do.
 */
public abstract class RepositoryState : Sharpen.Enum {
	internal sealed class RepositoryState_1 : RepositoryState {
		internal RepositoryState_1() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return false;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_bare;
		}
	}

	/* Has no work tree and cannot be used for normal editing. */
	public static readonly RepositoryState BARE = (RepositoryState)new RepositoryState_1().Init("BARE", 0);

	internal sealed class RepositoryState_2 : RepositoryState {
		internal RepositoryState_2() {
		}

		public override bool CanCheckout() {
			return true;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_normal;
		}
	}

	/*
	 * A safe state for working normally
	 * */
	public static readonly RepositoryState SAFE = (RepositoryState)new RepositoryState_2().Init("SAFE", 1);

	internal sealed class RepositoryState_3 : RepositoryState {
		internal RepositoryState_3() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return false;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_conflicts;
		}
	}

	/* An unfinished merge. Must resolve or reset before continuing normally
	 */
	public static readonly RepositoryState MERGING = (RepositoryState)new RepositoryState_3().Init("MERGING", 2);

	internal sealed class RepositoryState_4 : RepositoryState {
		internal RepositoryState_4() {
		}

		public override bool CanCheckout() {
			return true;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_merged;
		}
	}

	/*
	 * An merge where all conflicts have been resolved. The index does not
	 * contain any unmerged paths.
	 */
	public static readonly RepositoryState MERGING_RESOLVED = (RepositoryState)new RepositoryState_4().Init("MERGING_RESOLVED", 3);

	internal sealed class RepositoryState_5 : RepositoryState {
		internal RepositoryState_5() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return false;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_conflicts;
		}
	}

	/* An unfinished cherry-pick. Must resolve or reset before continuing normally
	 */
	public static readonly RepositoryState CHERRY_PICKING = (RepositoryState)new RepositoryState_5().Init("CHERRY_PICKING", 4);

	internal sealed class RepositoryState_6 : RepositoryState {
		internal RepositoryState_6() {
		}

		public override bool CanCheckout() {
			return true;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_merged;
		}
	}

	/*
	 * A cherry-pick where all conflicts have been resolved. The index does not
	 * contain any unmerged paths.
	 */
	public static readonly RepositoryState CHERRY_PICKING_RESOLVED = (RepositoryState)new RepositoryState_6().Init("CHERRY_PICKING_RESOLVED", 5);

	internal sealed class RepositoryState_7 : RepositoryState {
		internal RepositoryState_7() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return false;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_conflicts;
		}
	}

	/* An unfinished revert. Must resolve or reset before continuing normally
	 */
	public static readonly RepositoryState REVERTING = (RepositoryState)new RepositoryState_7().Init("REVERTING", 6);

	internal sealed class RepositoryState_8 : RepositoryState {
		internal RepositoryState_8() {
		}

		public override bool CanCheckout() {
			return true;
		}

		public override bool CanResetHead() {
			return true;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_merged;
		}
	}

	/*
	 * A revert where all conflicts have been resolved. The index does not
	 * contain any unmerged paths.
	 */
	public static readonly RepositoryState REVERTING_RESOLVED = (RepositoryState)new RepositoryState_8().Init("REVERTING_RESOLVED", 7);

	internal sealed class RepositoryState_9 : RepositoryState {
		internal RepositoryState_9() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return true;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_rebaseOrApplyMailbox;
		}
	}

	/*
	 * An unfinished rebase or am. Must resolve, skip or abort before normal work can take place
	 */
	public static readonly RepositoryState REBASING = (RepositoryState)new RepositoryState_9().Init("REBASING", 8);

	internal sealed class RepositoryState_10 : RepositoryState {
		internal RepositoryState_10() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return true;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_rebase;
		}
	}

	/*
	 * An unfinished rebase. Must resolve, skip or abort before normal work can take place
	 */
	public static readonly RepositoryState REBASING_REBASING = (RepositoryState)new RepositoryState_10().Init("REBASING_REBASING", 9);

	internal sealed class RepositoryState_11 : RepositoryState {
		internal RepositoryState_11() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_applyMailbox;
		}
	}

	/*
	 * An unfinished apply. Must resolve, skip or abort before normal work can take place
	 */
	public static readonly RepositoryState APPLY = (RepositoryState)new RepositoryState_11().Init("APPLY", 10);

	internal sealed class RepositoryState_12 : RepositoryState {
		internal RepositoryState_12() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return true;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_rebaseWithMerge;
		}
	}

	/*
	 * An unfinished rebase with merge. Must resolve, skip or abort before normal work can take place
	 */
	public static readonly RepositoryState REBASING_MERGE = (RepositoryState)new RepositoryState_12().Init("REBASING_MERGE", 11);

	internal sealed class RepositoryState_13 : RepositoryState {
		internal RepositoryState_13() {
		}

		public override bool CanCheckout() {
			return false;
		}

		public override bool CanResetHead() {
			return false;
		}

		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return true;
		}

		public override bool IsRebasing() {
			return true;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_rebaseInteractive;
		}
	}

	/*
	 * An unfinished interactive rebase. Must resolve, skip or abort before normal work can take place
	 */
	public static readonly RepositoryState REBASING_INTERACTIVE = (RepositoryState)new RepositoryState_13().Init("REBASING_INTERACTIVE", 12);

	internal sealed class RepositoryState_14 : RepositoryState {
		internal RepositoryState_14() {
		}

		/* Changing head is a normal operation when bisecting */
		public override bool CanCheckout() {
			return true;
		}

		/* Do not reset, checkout instead */
		public override bool CanResetHead() {
			return false;
		}

		/* Commit during bisect is useful */
		public override bool CanCommit() {
			return true;
		}

		public override bool CanAmend() {
			return false;
		}

		public override bool IsRebasing() {
			return false;
		}

		public override string GetDescription() {
			return JGitText.Get().repositoryState_bisecting;
		}
	}

	/*
	 * Bisecting being done. Normal work may continue but is discouraged
	 */
	public static readonly RepositoryState BISECTING = (RepositoryState)new RepositoryState_14().Init("BISECTING", 13);

	private static readonly RepositoryState[] values_ = { BARE, SAFE, MERGING, MERGING_RESOLVED, CHERRY_PICKING, CHERRY_PICKING_RESOLVED, REVERTING, REVERTING_RESOLVED, REBASING, REBASING_REBASING, APPLY, REBASING_MERGE, REBASING_INTERACTIVE, BISECTING };

	public static RepositoryState[] Values() {
		return (RepositoryState[])values_.Clone();
	}

	public static RepositoryState ValueOf(string name) {
		return (RepositoryState)Sharpen.Enum.ValueOf(typeof(RepositoryState), name);
	}

	/*
	 * Whether checkout can be done.
	 *
	 * @return whether checkout can be done.
	 */
	public abstract bool CanCheckout();

	/*
	 * Whether we can commit
	 *
	 * @return true if we can commit
	 */
	public abstract bool CanCommit();

	/*
	 * Whether reset to another HEAD is considered SAFE
	 *
	 * @return true if reset to another HEAD is considered SAFE
	 */
	public abstract bool CanResetHead();

	/*
	 * Whether amending is considered SAFE
	 *
	 * @return true if amending is considered SAFE
	 */
	public abstract bool CanAmend();

	/*
	 * Whether a rebase is in progress
	 *
	 * @return true if the repository is currently in a rebase
	 * @since 3.0
	 */
	public abstract bool IsRebasing();

	/*
	 * Get a human readable description of the state
	 *
	 * @return a human readable description of the state.
	 */
	public abstract string GetDescription();
}
