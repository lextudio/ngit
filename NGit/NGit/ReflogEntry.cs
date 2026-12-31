/*
 * Copyright (C) 2011-2013, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Parsed reflog entry</summary>
[Sharpen.JavaName("ReflogEntry")]
public interface IReflogEntry {
	/// <summary>Prefix used in reflog messages when the ref was first created.</summary>
	/// <remarks>
	/// Does not have a corresponding constant in C git, but is untranslated like
	/// the other constants.
	/// </remarks>
	[Sharpen.JavaName("PREFIX_CREATED")] public const string PrefixCreated = "created";

	//$NON-NLS-1$
	/// <summary>
	/// Prefix used in reflog messages when the ref was updated with a fast
	/// forward.
	/// </summary>
	/// <remarks>
	/// Untranslated, and exactly matches the
	/// <see href="https://git.kernel.org/pub/scm/git/git.git/tree/builtin/fetch.c?id=f3da2b79be9565779e4f76dc5812c68e156afdf0#n680">
	/// untranslated string in C git</see>.
	/// </remarks>
	[Sharpen.JavaName("PREFIX_FAST_FORWARD")] public const string PrefixFastForward = "fast-forward";

	//$NON-NLS-1$
	/// <summary>Prefix used in reflog messages when the ref was force updated.</summary>
	/// <remarks>
	/// Untranslated, and exactly matches the
	/// <see href="https://git.kernel.org/pub/scm/git/git.git/tree/builtin/fetch.c?id=f3da2b79be9565779e4f76dc5812c68e156afdf0#n695">
	/// untranslated string in C git</see>.
	/// </remarks>
	[Sharpen.JavaName("PREFIX_FORCED_UPDATE")] public const string PrefixForcedUpdate = "forced-update";

	//$NON-NLS-1$
	/// <summary>Get the commit id before the change</summary>
	/// <value>the commit id before the change</value>
	ObjectId OldId { get; }

	/// <summary>Get the commit id after the change</summary>
	/// <value>the commit id after the change</value>
	ObjectId NewId { get; }

	/// <summary>Get user performing the change</summary>
	/// <value>user performing the change</value>
	PersonIdent Who { get; }

	/// <summary>Get textual description of the change</summary>
	/// <value>textual description of the change</value>
	string Comment { get; }

	/// <summary>Parse checkout</summary>
	/// <returns>
	/// a <see cref="ICheckoutEntry"/> with parsed
	///         information about a branch switch, or null if the entry is not a
	///         checkout
	/// </returns>
	ICheckoutEntry ParseCheckout();
}
