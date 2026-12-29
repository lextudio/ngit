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
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * List object notes.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-notes.html"
 *      >Git documentation about Notes</a>
 */
public class ListNotesCommand : GitCommand<List<Note>> {
	private string notesRef = Constants.R_NOTES_COMMITS;

	/*
	 * Constructor for ListNotesCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal ListNotesCommand(Repository repo) : base(repo) {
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
					RevCommit notesCommit = walk.ParseCommit(@ref.GetObjectId());
					map = NoteMap.Read(walk.GetObjectReader(), notesCommit);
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

	/*
	 * Set the {@code Ref} to read notes from
	 *
	 * @param notesRef
	 *            the name of the {@code Ref} to read notes from. Note, the
	 *            default value of
	 *            {@link org.eclipse.jgit.lib.Constants#R_NOTES_COMMITS} will be
	 *            used if nothing is set
	 * @return {@code this}
	 * @see Constants#R_NOTES_COMMITS
	 */
	public virtual ListNotesCommand SetNotesRef(string notesRef) {
		CheckCallable();
		this.notesRef = notesRef;
		return this;
	}
}
