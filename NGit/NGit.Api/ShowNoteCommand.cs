/*
 * Copyright (C) 2011, Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using Note = NGit.Notes.Note;
using NoteMap = NGit.Notes.NoteMap;
using Ref = NGit.Ref;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Show an object note.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-notes.html"/>
public class ShowNoteCommand : GitCommand<Note> {
	private RevObject id;

	private string notesRef = Constants.R_NOTES_COMMITS;

	/// <summary>Constructor for ShowNoteCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal ShowNoteCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override Note Call() {
		CheckCallable();
		NoteMap map = NoteMap.NewEmptyMap();
		RevCommit notesCommit = null;
		try {
			using (RevWalk walk = new RevWalk(repo))
			{
				Ref @ref = repo.ExactRef(notesRef);
				// if we have a notes ref, use it
				if (@ref != null) {
					notesCommit = walk.ParseCommit(@ref.ObjectId);
					map = NoteMap.Read(walk.ObjectReader, notesCommit);
				}
				return map.GetNote(id);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>Sets the object id of object you want a note on</summary>
	/// <param name="id">
	/// the <see cref="RevObject"/> to show notes
	///            for.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ShowNoteCommand SetObjectId(RevObject id) {
		CheckCallable();
		this.id = id;
		return this;
	}

	/// <summary>Set the <c>Ref</c> to read notes from.</summary>
	/// <param name="notesRef">
	/// the ref to read notes from. Note, the default value of
	///            <see cref="Constants.R_NOTES_COMMITS"/> will be
	///            used if nothing is set
	/// </param>
	/// <returns><c>this</c></returns>
	/// <seealso cref="Constants.R_NOTES_COMMITS"/>
	public virtual ShowNoteCommand SetNotesRef(string notesRef) {
		CheckCallable();
		this.notesRef = notesRef;
		return this;
	}
}
