/*
 * Copyright (C) 2010, Sasa Zivkov <sasa.zivkov@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Notes;

using Sharpen;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using UnionInputStream = NGit.Util.Io.UnionInputStream;

/// <summary>Default implementation of the <see cref="INoteMerger"/>.</summary>
/// <remarks>
/// <para>
/// If ours and theirs are both non-null, which means they are either both edits
/// or both adds, then this merger will simply join the content of ours and
/// theirs (in that order) and return that as the merge result.
/// </para><para>
/// If one or ours/theirs is non-null and the other one is null then the non-null
/// value is returned as the merge result. This means that an edit/delete
/// conflict is resolved by keeping the edit version.
/// </para><para>
/// If both ours and theirs are null then the result of the merge is also null.</para>
/// </remarks>
public class DefaultNoteMerger : INoteMerger {
	public virtual Note Merge(Note @base, Note ours, Note theirs, ObjectReader reader, ObjectInserter inserter) {
		if (ours == null) {
			return theirs;
		}
		if (theirs == null) {
			return ours;
		}
		if (ours.Data.Equals(theirs.Data)) {
			return ours;
		}
		ObjectLoader lo = reader.Open(ours.Data);
		ObjectLoader lt = reader.Open(theirs.Data);
		using (UnionInputStream union = new UnionInputStream(lo.OpenStream(), lt.OpenStream()))
		{
			ObjectId noteData = inserter.Insert(Constants.ObjBlob, lo.Size + lt.Size, union);
			return new Note(ours, noteData);
		}
	}
}
