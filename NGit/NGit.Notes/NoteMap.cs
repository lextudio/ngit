/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Notes;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;

/// <summary>
/// Index of notes from a note branch.
///
/// This class is not thread-safe, and relies on an
/// <see cref="ObjectReader"/> that it borrows/shares with the
/// caller. The reader can be used during any call, and is not released by this
/// class. The caller should arrange for releasing the shared
/// <c>ObjectReader</c> at the proper times.
/// </summary>
public class NoteMap : Iterable<Note> {
	/// <summary>Construct a new empty note map.</summary>
	/// <returns>an empty note map.</returns>
	public static NoteMap NewEmptyMap() {
		NoteMap r = new NoteMap(null);
		r.root = new LeafBucket(0);
		return r;
	}

	/// <summary>
	/// Shorten the note ref name by trimming off the
	/// <see cref="Constants.R_NOTES"/> prefix if it exists.
	/// </summary>
	/// <param name="noteRefName">a <c>java.lang.String</c> object.</param>
	/// <returns>a more user friendly note name</returns>
	public static string ShortenRefName(string noteRefName) {
		if (noteRefName.StartsWithOrdinal(Constants.R_NOTES)) {
			return noteRefName.Substring(Constants.R_NOTES.Length);
		}
		return noteRefName;
	}

	/// <summary>Load a collection of notes from a branch.</summary>
	/// <param name="reader">
	/// reader to scan the note branch with. This reader may be
	///            retained by the NoteMap for the life of the map in order to
	///            support lazy loading of entries.
	/// </param>
	/// <param name="commit">the revision of the note branch to read.</param>
	/// <returns>the note map read from the commit.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed through the reader.</exception>
	/// <exception cref="CorruptObjectException">a tree object is corrupt and cannot be read.</exception>
	/// <exception cref="IncorrectObjectTypeException">a tree object wasn't actually a tree.</exception>
	/// <exception cref="MissingObjectException">a reference tree object doesn't exist.</exception>
	public static NoteMap Read(ObjectReader reader, RevCommit commit) {
		return Read(reader, commit.Tree);
	}

	/// <summary>Load a collection of notes from a tree.</summary>
	/// <param name="reader">
	/// reader to scan the note branch with. This reader may be
	///            retained by the NoteMap for the life of the map in order to
	///            support lazy loading of entries.
	/// </param>
	/// <param name="tree">the note tree to read.</param>
	/// <returns>the note map read from the tree.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed through the reader.</exception>
	/// <exception cref="CorruptObjectException">a tree object is corrupt and cannot be read.</exception>
	/// <exception cref="IncorrectObjectTypeException">a tree object wasn't actually a tree.</exception>
	/// <exception cref="MissingObjectException">a reference tree object doesn't exist.</exception>
	public static NoteMap Read(ObjectReader reader, RevTree tree) {
		return ReadTree(reader, tree);
	}

	/// <summary>Load a collection of notes from a tree.</summary>
	/// <param name="reader">
	/// reader to scan the note branch with. This reader may be
	///            retained by the NoteMap for the life of the map in order to
	///            support lazy loading of entries.
	/// </param>
	/// <param name="treeId">the note tree to read.</param>
	/// <returns>the note map read from the tree.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed through the reader.</exception>
	/// <exception cref="CorruptObjectException">a tree object is corrupt and cannot be read.</exception>
	/// <exception cref="IncorrectObjectTypeException">a tree object wasn't actually a tree.</exception>
	/// <exception cref="MissingObjectException">a reference tree object doesn't exist.</exception>
	public static NoteMap ReadTree(ObjectReader reader, ObjectId treeId) {
		NoteMap map = new NoteMap(reader);
		map.Load(treeId);
		return map;
	}

	/// <summary>Construct a new note map from an existing note bucket.</summary>
	/// <param name="root">the root bucket of this note map</param>
	/// <param name="reader">
	/// reader to scan the note branch with. This reader may be
	///            retained by the NoteMap for the life of the map in order to
	///            support lazy loading of entries.
	/// </param>
	/// <returns>the note map built from the note bucket</returns>
	internal static NoteMap NewMap(InMemoryNoteBucket root, ObjectReader reader) {
		NoteMap map = new NoteMap(reader);
		map.root = root;
		return map;
	}

	/// <summary>Borrowed reader to access the repository.</summary>
	private readonly ObjectReader reader;

	/// <summary>All of the notes that have been loaded.</summary>
	private InMemoryNoteBucket root;

	private NoteMap(ObjectReader reader) {
		this.reader = reader;
	}

	public virtual global::Sharpen.Iterator<Note> Iterator() {
		try {
			return root.Iterator(new MutableObjectId(), reader);
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
	}

	/// <summary>Lookup a note for a specific ObjectId.</summary>
	/// <param name="id">the object to look for.</param>
	/// <returns>the note's blob ObjectId, or null if no note exists.</returns>
	/// <exception cref="System.IO.IOException">a portion of the note space is not accessible.</exception>
	public virtual ObjectId Get(AnyObjectId id) {
		Note n = root.GetNote(id, reader);
		return n == null ? null : n.Data;
	}

	/// <summary>Lookup a note for a specific ObjectId.</summary>
	/// <param name="id">the object to look for.</param>
	/// <returns>the note for the given object id, or null if no note exists.</returns>
	/// <exception cref="System.IO.IOException">a portion of the note space is not accessible.</exception>
	public virtual Note GetNote(AnyObjectId id) {
		return root.GetNote(id, reader);
	}

	/// <summary>Determine if a note exists for the specified ObjectId.</summary>
	/// <param name="id">the object to look for.</param>
	/// <returns>true if a note exists; false if there is no note.</returns>
	/// <exception cref="System.IO.IOException">a portion of the note space is not accessible.</exception>
	public virtual bool Contains(AnyObjectId id) {
		return Get(id) != null;
	}

	/// <summary>
	/// Open and return the content of an object's note.
	///
	/// This method assumes the note is fairly small and can be accessed
	/// efficiently. Larger notes should be accessed by streaming:
	/// </summary>
	/// <param name="id">object to lookup the note of.</param>
	/// <param name="sizeLimit">
	/// maximum number of bytes to return. If the note data size is
	///            larger than this limit, LargeObjectException will be thrown.
	/// </param>
	/// <returns>
	/// if a note is defined for <c>id</c>, the note content. If no note
	///         is defined, null.
	/// </returns>
	/// <exception cref="LargeObjectException">the note data is larger than <c>sizeLimit</c>.</exception>
	/// <exception cref="MissingObjectException">the note's blob does not exist in the repository.</exception>
	/// <exception cref="System.IO.IOException">the note's blob cannot be read from the repository</exception>
	/// <remarks>
	/// <code>
	/// ObjectId dataId = thisMap.get(id);
	/// if (dataId != null)
	/// 	reader.open(dataId).openStream();
	/// </code>
	/// </remarks>
	public virtual byte[] GetCachedBytes(AnyObjectId id, int sizeLimit) {
		ObjectId dataId = Get(id);
		if (dataId != null) {
			return reader.Open(dataId).GetCachedBytes(sizeLimit);
		}
		return null;
	}

	/// <summary>
	/// Attach (or remove) a note on an object.
	///
	/// If no note exists, a new note is stored. If a note already exists for the
	/// given object, it is replaced (or removed).
	///
	/// This method only updates the map in memory.
	///
	/// If the caller wants to attach a UTF-8 encoded string message to an
	/// object, <see cref="NoteMap.Set"/> is a convenient
	/// way to encode and update a note in one step.
	/// </summary>
	/// <param name="noteOn">
	/// the object to attach the note to. This same ObjectId can later
	///            be used as an argument to <see cref="NoteMap.Get"/> or
	///            <see cref="NoteMap.GetCachedBytes"/> to read back the
	///            <c>noteData</c>.
	/// </param>
	/// <param name="noteData">
	/// data to associate with the note. This must be the ObjectId of
	///            a blob that already exists in the repository. If null the note
	///            will be deleted, if present.
	/// </param>
	/// <exception cref="System.IO.IOException">a portion of the note space is not accessible.</exception>
	public virtual void Set(AnyObjectId noteOn, ObjectId noteData) {
		InMemoryNoteBucket newRoot = root.Set(noteOn, noteData, reader);
		if (newRoot == null) {
			newRoot = new LeafBucket(0);
			newRoot.nonNotes = root.nonNotes;
		}
		root = newRoot;
	}

	/// <summary>
	/// Attach a note to an object.
	///
	/// If no note exists, a new note is stored. If a note already exists for the
	/// given object, it is replaced (or removed).
	/// </summary>
	/// <param name="noteOn">
	/// the object to attach the note to. This same ObjectId can later
	///            be used as an argument to <see cref="NoteMap.Get"/> or
	///            <see cref="NoteMap.GetCachedBytes"/> to read back the
	///            <c>noteData</c>.
	/// </param>
	/// <param name="noteData">
	/// text to store in the note. The text will be UTF-8 encoded when
	///            stored in the repository. If null the note will be deleted, if
	///            the empty string a note with the empty string will be stored.
	/// </param>
	/// <param name="ins">
	/// inserter to write the encoded <c>noteData</c> out as a blob.
	///            The caller must ensure the inserter is flushed before the
	///            updated note map is made available for reading.
	/// </param>
	/// <exception cref="System.IO.IOException">the note data could not be stored in the repository.</exception>
	public virtual void Set(AnyObjectId noteOn, string noteData, ObjectInserter ins) {
		ObjectId dataId;
		if (noteData != null) {
			byte[] dataUTF8 = Constants.Encode(noteData);
			dataId = ins.Insert(Constants.OBJ_BLOB, dataUTF8);
		}
		else {
			dataId = null;
		}
		Set(noteOn, dataId);
	}

	/// <summary>
	/// Remove a note from an object.
	///
	/// If no note exists, no action is performed.
	///
	/// This method only updates the map in memory.
	/// </summary>
	/// <param name="noteOn">the object to remove the note from.</param>
	/// <exception cref="System.IO.IOException">a portion of the note space is not accessible.</exception>
	public virtual void Remove(AnyObjectId noteOn) {
		Set(noteOn, null);
	}

	/// <summary>Write this note map as a tree.</summary>
	/// <param name="inserter">
	/// inserter to use when writing trees to the object database.
	///            Caller is responsible for flushing the inserter before trying
	///            to read the objects, or exposing them through a reference.
	/// </param>
	/// <returns>the top level tree.</returns>
	/// <exception cref="System.IO.IOException">a tree could not be written.</exception>
	public virtual ObjectId WriteTree(ObjectInserter inserter) {
		return root.WriteTree(inserter);
	}

	/// <summary>Get the root note bucket</summary>
	/// <value>the root note bucket</value>
	internal virtual InMemoryNoteBucket Root => root;

	private void Load(ObjectId rootTree) {
		AbbreviatedObjectId none = AbbreviatedObjectId.FromString("");
		//$NON-NLS-1$
		root = NoteParser.Parse(none, rootTree, reader);
	}
}
