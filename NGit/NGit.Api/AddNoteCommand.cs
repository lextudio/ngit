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
using CommitBuilder = NGit.CommitBuilder;
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using Note = NGit.Notes.Note;
using NoteMap = NGit.Notes.NoteMap;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;
using Ref = NGit.Ref;
using RefUpdate = NGit.RefUpdate;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Add object notes.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-notes.html"/>
public class AddNoteCommand : GitCommand<Note> {
	private RevObject id;

	private string message;

	private string notesRef = Constants.R_NOTES_COMMITS;

	/// <summary>Constructor for AddNoteCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal AddNoteCommand(global::NGit.Repository repo) : base(repo) {
	}

	public override Note Call() {
		CheckCallable();
		NoteMap map = NoteMap.NewEmptyMap();
		RevCommit notesCommit = null;
		try {
			using (RevWalk walk = new RevWalk(repo))
			using (ObjectInserter inserter = repo.NewObjectInserter())
			{
				Ref @ref = repo.FindRef(notesRef);
				// if we have a notes ref, use it
				if (@ref != null) {
					notesCommit = walk.ParseCommit(@ref.ObjectId);
					map = NoteMap.Read(walk.ObjectReader, notesCommit);
				}
				map.Set(id, message, inserter);
				CommitNoteMap(repo, notesRef, walk, map, notesCommit, inserter, "Notes added by 'git notes add'");
				//$NON-NLS-1$
				return map.GetNote(id);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/// <summary>
	/// Sets the object id of object you want a note on. If the object already
	/// has a note, the existing note will be replaced.
	/// </summary>
	/// <param name="id">a <see cref="RevObject"/></param>
	/// <returns><c>this</c></returns>
	public virtual AddNoteCommand SetObjectId(RevObject id) {
		CheckCallable();
		this.id = id;
		return this;
	}

	/// <summary>Set the notes message</summary>
	/// <param name="message">the notes message used when adding a note</param>
	/// <returns><c>this</c></returns>
	public virtual AddNoteCommand SetMessage(string message) {
		CheckCallable();
		this.message = message;
		return this;
	}

	internal static void CommitNoteMap(global::NGit.Repository r, string @ref, RevWalk walk, NoteMap map, RevCommit notesCommit, ObjectInserter inserter, string msg) {
		// commit the note
		CommitBuilder builder = new CommitBuilder();
		builder.SetTreeId(map.WriteTree(inserter));
		builder.Author = new PersonIdent(r);
		builder.Committer = builder.Author;
		builder.Message = msg;
		if (notesCommit != null) {
			builder.SetParentIds(notesCommit);
		}
		ObjectId commit = inserter.Insert(builder);
		inserter.Flush();
		RefUpdate refUpdate = r.UpdateRef(@ref);
		if (notesCommit != null) {
			refUpdate.SetExpectedOldObjectId(notesCommit);
		}
		else {
			refUpdate.SetExpectedOldObjectId(ObjectId.ZeroId());
		}
		refUpdate.SetNewObjectId(commit);
		refUpdate.Update(walk);
	}

	/// <summary>Set name of a <c>Ref</c> to read notes from</summary>
	/// <param name="notesRef">
	/// the ref to read notes from. Note, the default value of
	///            <see cref="Constants.R_NOTES_COMMITS"/> will be
	///            used if nothing is set
	/// </param>
	/// <returns><c>this</c></returns>
	/// <seealso cref="Constants.R_NOTES_COMMITS"/>
	public virtual AddNoteCommand SetNotesRef(string notesRef) {
		CheckCallable();
		this.notesRef = notesRef;
		return this;
	}
}
