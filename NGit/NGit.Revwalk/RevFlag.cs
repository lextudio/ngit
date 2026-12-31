/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Application level mark bit for <see cref="RevObject"/>s.</summary>
/// <remarks>
/// To create a flag use
/// <see cref="RevWalk.NewFlag"/>.
/// </remarks>
public class RevFlag {
	/// <summary>Uninteresting by <see cref="RevWalk.MarkUninteresting"/>.</summary>
	/// <remarks>
	/// <para>
	/// We flag commits as uninteresting if the caller does not want commits
	/// reachable from a commit to <see cref="RevWalk.MarkUninteresting"/>.
	/// This flag is always carried into the commit's parents and is a key part
	/// of the "rev-list B --not A" feature; A is marked UNINTERESTING.
	/// </para><para>
	/// This is a static flag. Its RevWalk is not available.</para>
	/// </remarks>
	[Sharpen.JavaName("UNINTERESTING")] public static readonly RevFlag Uninteresting = new RevFlag.StaticRevFlag("UNINTERESTING", RevWalk.Uninteresting);

	//$NON-NLS-1$
	/// <summary>Set on RevCommit instances added to <c>RevWalk.pending</c> queue.</summary>
	/// <remarks>
	/// <para>
	/// We use this flag to avoid adding the same commit instance twice to our
	/// queue, especially if we reached it by more than one path.
	/// </para><para>
	/// This is a static flag. Its RevWalk is not available.</para>
	/// </remarks>
	[Sharpen.JavaName("SEEN")] public static readonly RevFlag Seen = new RevFlag.StaticRevFlag("SEEN", RevWalk.Seen);

	//$NON-NLS-1$
	/// <summary>Set on RevObject instances when generating a navigation for unshallow request.</summary>
	/// <remarks>
	/// Commits which used to be shallow in the client, but which are
	/// being extended as part of this fetch.  These commits should be
	/// returned to the caller as UNINTERESTING so that their blobs/trees
	/// can be marked appropriately in the pack writer.
	/// </remarks>
	[Sharpen.JavaName("UNSHALLOW")] public static readonly RevFlag Unshallow = new RevFlag.StaticRevFlag("UNSHALLOW", RevWalk.Unshallow);

	//$NON-NLS-1$
	internal readonly RevWalk walker;

	internal readonly string name;

	internal readonly int mask;

	internal RevFlag(RevWalk w, string n, int m) {
		walker = w;
		name = n;
		mask = m;
	}

	/// <summary>Get the revision walk instance this flag was created from.</summary>
	/// <returns>the walker this flag was allocated out of, and belongs to.</returns>
	public virtual RevWalk GetRevWalk() {
		return walker;
	}

	public override string ToString() {
		return name;
	}

	internal class StaticRevFlag : RevFlag {
		internal StaticRevFlag(string n, int m) : base(null, n, m) {
		}

		public override RevWalk GetRevWalk() {
			throw new System.NotSupportedException(MessageFormat.Format(JGitText.Get().isAStaticFlagAndHasNorevWalkInstance, ToString()));
		}
	}
}
