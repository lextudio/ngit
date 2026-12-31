/*
 * Copyright (C) 2011-2013, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using ICheckoutEntry = NGit.ICheckoutEntry;
using IReflogEntry = NGit.IReflogEntry;

/// <summary>Parsed information about a checkout.</summary>
public class CheckoutEntryImpl : ICheckoutEntry {
	[Sharpen.JavaName("CHECKOUT_MOVING_FROM")] internal const string CheckoutMovingFrom = "checkout: moving from ";

	//$NON-NLS-1$
	private string from;

	private string to;

	internal CheckoutEntryImpl(IReflogEntry reflogEntry) {
		string comment = reflogEntry.Comment;
		int p1 = CheckoutMovingFrom.Length;
		int p2 = comment.IndexOfOrdinal(" to ", p1);
		//$NON-NLS-1$
		int p3 = comment.Length;
		from = comment.SubstringTo(p1, p2);
		to = comment.SubstringTo(p2 + " to ".Length, p3);
		//$NON-NLS-1$
	}

	public virtual string FromBranch => from;

	public virtual string ToBranch => to;
}
