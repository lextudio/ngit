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
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Show an object note.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-notes.html"
 *      >Git documentation about Notes</a>
 */
public class ShowNoteCommand : GitCommand<Note> {
	private RevObject id;

	private string notesRef = Constants.R_NOTES_COMMITS;

	/*
	 * Constructor for ShowNoteCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal ShowNoteCommand(Repository repo) : base(repo) {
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
					notesCommit = walk.ParseCommit(@ref.GetObjectId());
					map = NoteMap.Read(walk.GetObjectReader(), notesCommit);
				}
				return map.GetNote(id);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/*
	 * Sets the object id of object you want a note on
	 *
	 * @param id
	 *            the {@link org.eclipse.jgit.revwalk.RevObject} to show notes
	 *            for.
	 * @return {@code this}
	 */
	public virtual ShowNoteCommand SetObjectId(RevObject id) {
		CheckCallable();
		this.id = id;
		return this;
	}

	/*
	 * Set the {@code Ref} to read notes from.
	 *
	 * @param notesRef
	 *            the ref to read notes from. Note, the default value of
	 *            {@link org.eclipse.jgit.lib.Constants#R_NOTES_COMMITS} will be
	 *            used if nothing is set
	 * @return {@code this}
	 * @see Constants#R_NOTES_COMMITS
	 */
	public virtual ShowNoteCommand SetNotesRef(string notesRef) {
		CheckCallable();
		this.notesRef = notesRef;
		return this;
	}
}
