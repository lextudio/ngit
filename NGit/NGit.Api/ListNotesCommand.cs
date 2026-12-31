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
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>List object notes.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-notes.html"/>
public class ListNotesCommand : GitCommand<List<Note>> {
	private string notesRef = Constants.R_NOTES_COMMITS;

	/// <summary>Constructor for ListNotesCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal ListNotesCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override List<Note> Call() {
		CheckCallable();
		List<Note> notes = new ArrayList<Note>();
		NoteMap map = NoteMap.NewEmptyMap();
		try {
			using (RevWalk walk = new RevWalk(repo))
			{
				Ref @ref = repo.FindRef(notesRef);
				// if we have a notes ref, use it
				if (@ref != null) {
					RevCommit notesCommit = walk.ParseCommit(@ref.ObjectId);
					map = NoteMap.Read(walk.ObjectReader, notesCommit);
				}
				Iterator<Note> i = map.Iterator();
				while (i.HasNext()) {
					notes.Add(i.Next());
				}
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		return notes;
	}

	/// <summary>Set the <c>Ref</c> to read notes from</summary>
	/// <param name="notesRef">
	/// the name of the <c>Ref</c> to read notes from. Note, the
	///            default value of
	///            <see cref="Constants.R_NOTES_COMMITS"/> will be
	///            used if nothing is set
	/// </param>
	/// <returns><c>this</c></returns>
	/// <seealso cref="Constants.R_NOTES_COMMITS"/>
	public virtual ListNotesCommand SetNotesRef(string notesRef) {
		CheckCallable();
		this.notesRef = notesRef;
		return this;
	}
}
