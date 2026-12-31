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

/// <summary>
/// Important state of the repository that affects what can and cannot bed
/// done. This is things like unhandled conflicted merges and unfinished rebase.
///
/// The granularity and set of states are somewhat arbitrary. The methods
/// on the state are the only supported means of deciding what to do.
/// </summary>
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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_bare;
	}

	/// <summary>Has no work tree and cannot be used for normal editing.</summary>
	[Sharpen.JavaName("BARE")] public static readonly RepositoryState Bare = (RepositoryState)new RepositoryState_1().Init("BARE", 0);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_normal;
	}

	/// <summary>A safe state for working normally</summary>
	[Sharpen.JavaName("SAFE")] public static readonly RepositoryState Safe = (RepositoryState)new RepositoryState_2().Init("SAFE", 1);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_conflicts;
	}

	/// <summary>An unfinished merge. Must resolve or reset before continuing normally</summary>
	[Sharpen.JavaName("MERGING")] public static readonly RepositoryState Merging = (RepositoryState)new RepositoryState_3().Init("MERGING", 2);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_merged;
	}

	/// <summary>
	/// An merge where all conflicts have been resolved. The index does not
	/// contain any unmerged paths.
	/// </summary>
	[Sharpen.JavaName("MERGING_RESOLVED")] public static readonly RepositoryState MergingResolved = (RepositoryState)new RepositoryState_4().Init("MERGING_RESOLVED", 3);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_conflicts;
	}

	/// <summary>An unfinished cherry-pick. Must resolve or reset before continuing normally</summary>
	[Sharpen.JavaName("CHERRY_PICKING")] public static readonly RepositoryState CherryPicking = (RepositoryState)new RepositoryState_5().Init("CHERRY_PICKING", 4);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_merged;
	}

	/// <summary>
	/// A cherry-pick where all conflicts have been resolved. The index does not
	/// contain any unmerged paths.
	/// </summary>
	[Sharpen.JavaName("CHERRY_PICKING_RESOLVED")] public static readonly RepositoryState CherryPickingResolved = (RepositoryState)new RepositoryState_6().Init("CHERRY_PICKING_RESOLVED", 5);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_conflicts;
	}

	/// <summary>An unfinished revert. Must resolve or reset before continuing normally</summary>
	[Sharpen.JavaName("REVERTING")] public static readonly RepositoryState Reverting = (RepositoryState)new RepositoryState_7().Init("REVERTING", 6);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_merged;
	}

	/// <summary>
	/// A revert where all conflicts have been resolved. The index does not
	/// contain any unmerged paths.
	/// </summary>
	[Sharpen.JavaName("REVERTING_RESOLVED")] public static readonly RepositoryState RevertingResolved = (RepositoryState)new RepositoryState_8().Init("REVERTING_RESOLVED", 7);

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

		public override bool IsRebasing => true;

		public override string Description => JGitText.Get().repositoryState_rebaseOrApplyMailbox;
	}

	/// <summary>An unfinished rebase or am. Must resolve, skip or abort before normal work can take place</summary>
	[Sharpen.JavaName("REBASING")] public static readonly RepositoryState Rebasing = (RepositoryState)new RepositoryState_9().Init("REBASING", 8);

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

		public override bool IsRebasing => true;

		public override string Description => JGitText.Get().repositoryState_rebase;
	}

	/// <summary>An unfinished rebase. Must resolve, skip or abort before normal work can take place</summary>
	[Sharpen.JavaName("REBASING_REBASING")] public static readonly RepositoryState RebasingRebasing = (RepositoryState)new RepositoryState_10().Init("REBASING_REBASING", 9);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_applyMailbox;
	}

	/// <summary>An unfinished apply. Must resolve, skip or abort before normal work can take place</summary>
	[Sharpen.JavaName("APPLY")] public static readonly RepositoryState Apply = (RepositoryState)new RepositoryState_11().Init("APPLY", 10);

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

		public override bool IsRebasing => true;

		public override string Description => JGitText.Get().repositoryState_rebaseWithMerge;
	}

	/// <summary>
	/// An unfinished rebase with merge. Must resolve, skip or abort before normal work can take place
	/// </summary>
	[Sharpen.JavaName("REBASING_MERGE")] public static readonly RepositoryState RebasingMerge = (RepositoryState)new RepositoryState_12().Init("REBASING_MERGE", 11);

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

		public override bool IsRebasing => true;

		public override string Description => JGitText.Get().repositoryState_rebaseInteractive;
	}

	/// <summary>
	/// An unfinished interactive rebase. Must resolve, skip or abort before normal work can take place
	/// </summary>
	[Sharpen.JavaName("REBASING_INTERACTIVE")] public static readonly RepositoryState RebasingInteractive = (RepositoryState)new RepositoryState_13().Init("REBASING_INTERACTIVE", 12);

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

		public override bool IsRebasing => false;

		public override string Description => JGitText.Get().repositoryState_bisecting;
	}

	/// <summary>Bisecting being done. Normal work may continue but is discouraged</summary>
	[Sharpen.JavaName("BISECTING")] public static readonly RepositoryState Bisecting = (RepositoryState)new RepositoryState_14().Init("BISECTING", 13);

	private static readonly RepositoryState[] values_ = { Bare, Safe, Merging, MergingResolved, CherryPicking, CherryPickingResolved, Reverting, RevertingResolved, Rebasing, RebasingRebasing, Apply, RebasingMerge, RebasingInteractive, Bisecting };

	public static RepositoryState[] Values() {
		return (RepositoryState[])values_.Clone();
	}

	public static RepositoryState ValueOf(string name) {
		return (RepositoryState)Sharpen.Enum.ValueOf(typeof(RepositoryState), name);
	}

	/// <summary>Whether checkout can be done.</summary>
	/// <returns>whether checkout can be done.</returns>
	public abstract bool CanCheckout();

	/// <summary>Whether we can commit</summary>
	/// <returns>true if we can commit</returns>
	public abstract bool CanCommit();

	/// <summary>Whether reset to another HEAD is considered SAFE</summary>
	/// <returns>true if reset to another HEAD is considered SAFE</returns>
	public abstract bool CanResetHead();

	/// <summary>Whether amending is considered SAFE</summary>
	/// <returns>true if amending is considered SAFE</returns>
	public abstract bool CanAmend();

	/// <summary>Whether a rebase is in progress</summary>
	/// <value>true if the repository is currently in a rebase</value>
	public abstract bool IsRebasing { get; }

	/// <summary>Get a human readable description of the state</summary>
	/// <value>a human readable description of the state.</value>
	public abstract string Description { get; }
}
