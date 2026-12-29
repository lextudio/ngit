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
using JGitText = NGit.Internal.JGitText;

/*
 * This exception will be thrown from the
 * {@link org.eclipse.jgit.notes.NoteMerger} when a conflict on Notes content is
 * found during merge.
 */
public class NotesMergeConflictException : System.IO.IOException {
	/*
	 * Construct a NotesMergeConflictException for the specified base, ours and
	 * theirs note versions.
	 *
	 * @param base
	 *            note version
	 * @param ours
	 *            note version
	 * @param theirs
	 *            note version
	 */
	public NotesMergeConflictException(Note @base, Note ours, Note theirs) : base(MessageFormat.Format(JGitText.Get().mergeConflictOnNotes, NoteOn(@base, ours, theirs), NoteData(@base), NoteData(ours), NoteData(theirs))) {
	}

	/*
	 * Constructs a NotesMergeConflictException for the specified base, ours and
	 * theirs versions of the root note tree.
	 *
	 * @param base
	 *            version of the root note tree
	 * @param ours
	 *            version of the root note tree
	 * @param theirs
	 *            version of the root note tree
	 */
	public NotesMergeConflictException(NonNoteEntry @base, NonNoteEntry ours, NonNoteEntry theirs) : base(MessageFormat.Format(JGitText.Get().mergeConflictOnNonNoteEntries, Name(@base), Name(ours), Name(theirs))) {
	}

	private static string NoteOn(Note @base, Note ours, Note theirs) {
		if (@base != null) {
			return @base.Name();
		}
		if (ours != null) {
			return ours.Name();
		}
		return theirs.Name();
	}

	private static string NoteData(Note n) {
		if (n != null) {
			return n.GetData().Name();
		}
		return "";
		//$NON-NLS-1$
	}

	private static string Name(NonNoteEntry e) {
		return e != null ? e.Name() : "";
		//$NON-NLS-1$
	}
}
