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
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;

/// <summary>Three-way note merge operation.</summary>
/// <remarks>
/// This operation takes three versions of a note: base, ours and theirs,
/// performs the three-way merge and returns the merge result.
/// </remarks>
[Sharpen.JavaName("NoteMerger")]
public interface INoteMerger {
	/// <summary>Merges the conflicting note changes.</summary>
	/// <param name="base">version of the Note</param>
	/// <param name="ours">version of the Note</param>
	/// <param name="their">version of the Note</param>
	/// <param name="reader">the object reader that must be used to read Git objects</param>
	/// <param name="inserter">the object inserter that must be used to insert Git objects</param>
	/// <returns>the merge result</returns>
	/// <exception cref="NotesMergeConflictException">
	/// in case there was a merge conflict which this note merger
	///             couldn't resolve
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// in case the reader or the inserter would throw an
	///             java.io.IOException the implementor will most likely want to
	///             propagate it as it can't do much to recover from it
	/// </exception>
	/// <remarks>base, ours and their are all notes on the same object.</remarks>
	Note Merge(Note @base, Note ours, Note their, ObjectReader reader, ObjectInserter inserter);
}

public sealed class NoteMergerLambda(System.Func<Note, Note, Note, ObjectReader, ObjectInserter, Note> body) : INoteMerger {
	public Note Merge(Note a0, Note a1, Note a2, ObjectReader a3, ObjectInserter a4) {
		return body(a0, a1, a2, a3, a4);
	}
}
