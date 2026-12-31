/*
 * Copyright (C) 2011, Chris Aniszczyk <caniszczyk@gmail.com>
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using ICheckoutEntry = NGit.ICheckoutEntry;
using IReflogEntry = NGit.IReflogEntry;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Parsed reflog entry</summary>
public class ReflogEntryImpl : IReflogEntry {
	private ObjectId oldId;

	private ObjectId newId;

	private PersonIdent who;

	private string comment;

	internal ReflogEntryImpl(byte[] raw, int pos) {
		oldId = ObjectId.FromString(raw, pos);
		pos += Constants.ObjectIdStringLength;
		if (raw[pos++] != ' ') {
			throw new System.ArgumentException(JGitText.Get().rawLogMessageDoesNotParseAsLogEntry);
		}
		newId = ObjectId.FromString(raw, pos);
		pos += Constants.ObjectIdStringLength;
		if (raw[pos++] != ' ') {
			throw new System.ArgumentException(JGitText.Get().rawLogMessageDoesNotParseAsLogEntry);
		}
		who = RawParseUtils.ParsePersonIdentOnly(raw, pos);
		int p0 = RawParseUtils.Next(raw, pos, '\t');
		if (p0 >= raw.Length) {
			comment = "";
		}
		else {
			int p1 = RawParseUtils.NextLF(raw, p0);
			comment = p1 > p0 ? RawParseUtils.Decode(raw, p0, p1 - 1) : "";
			//$NON-NLS-1$
		}
	}

	public virtual ObjectId OldId => oldId;

	public virtual ObjectId NewId => newId;

	public virtual PersonIdent Who => who;

	public virtual string Comment => comment;

	public override string ToString() {
		return "Entry[" + oldId.Name() + ", " + newId.Name() + ", " + Who + ", " + Comment + "]";
	}

	public virtual ICheckoutEntry ParseCheckout() {
		if (Comment.StartsWithOrdinal(CheckoutEntryImpl.CheckoutMovingFrom)) {
			return new CheckoutEntryImpl(this);
		}
		return null;
	}
}
