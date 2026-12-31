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
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Custom tree parser to select note bucket type and load it.</summary>
internal sealed class NoteParser : CanonicalTreeParser {
	/// <summary>
	/// Parse a tree object into a <see cref="NoteBucket"/> instance.
	///
	/// The type of note tree is automatically detected by examining the items
	/// within the tree, and allocating the proper storage type based on the
	/// first note-like entry encountered. Since the method parses by guessing
	/// the type on the first element, malformed note trees can be read as the
	/// wrong type of tree.
	///
	/// This method is not recursive, it parses the one tree given to it and
	/// returns the bucket. If there are subtrees for note storage, they are
	/// setup as lazy pointers that will be resolved at a later time.
	/// </summary>
	/// <param name="prefix">
	/// common hex digits that all notes within this tree share. The
	///            root tree has <c>prefix.length() == 0</c>, the first-level
	///            subtrees should be <c>prefix.length()==2</c>, etc.
	/// </param>
	/// <param name="treeId">the tree to read from the repository.</param>
	/// <param name="reader">reader to access the tree object.</param>
	/// <returns>bucket to holding the notes of the specified tree.</returns>
	/// <exception cref="System.IO.IOException"><c>treeId</c> cannot be accessed.</exception>
	internal static InMemoryNoteBucket Parse(AbbreviatedObjectId prefix, ObjectId treeId, ObjectReader reader) {
		return (new NoteParser(prefix, reader, treeId)).Parse();
	}

	private readonly int prefixLen;

	private readonly int pathPadding;

	private NonNoteEntry firstNonNote;

	private NonNoteEntry lastNonNote;

	private NoteParser(AbbreviatedObjectId prefix, ObjectReader r, ObjectId t) : base(Constants.EncodeASCII(prefix.Name()), r, t) {
		prefixLen = prefix.Length();
		// Our path buffer has a '/' that we don't want after the prefix.
		// Drop it by shifting the path down one position.
		pathPadding = 0 < prefixLen ? 1 : 0;
		if (0 < pathPadding) {
			JavaSystem.Arraycopy(path, 0, path, pathPadding, prefixLen);
		}
	}

	private InMemoryNoteBucket Parse() {
		InMemoryNoteBucket r = ParseTree();
		r.nonNotes = firstNonNote;
		return r;
	}

	private InMemoryNoteBucket ParseTree() {
		for (; !Eof(); Next(1)) {
			if (pathLen == pathPadding + Constants.OBJECT_ID_STRING_LENGTH && IsHex) {
				return ParseLeafTree();
			}
			else if (NameLength == 2 && IsHex && IsTree) {
				return ParseFanoutTree();
			}
			else {
				StoreNonNote();
			}
		}
		// If we cannot determine the style used, assume its a leaf.
		return new LeafBucket(prefixLen);
	}

	private LeafBucket ParseLeafTree() {
		LeafBucket leaf = new LeafBucket(prefixLen);
		MutableObjectId idBuf = new MutableObjectId();
		for (; !Eof(); Next(1)) {
			if (ParseObjectId(idBuf)) {
				leaf.ParseOneEntry(idBuf, GetEntryObjectId());
			}
			else {
				StoreNonNote();
			}
		}
		return leaf;
	}

	private bool ParseObjectId(MutableObjectId id) {
		if (pathLen == pathPadding + Constants.OBJECT_ID_STRING_LENGTH) {
			try {
				id.FromString(path, pathPadding);
				return true;
			}
			catch (System.IndexOutOfRangeException notHex) {
				return false;
			}
		}
		return false;
	}

	private FanoutBucket ParseFanoutTree() {
		FanoutBucket fanout = new FanoutBucket(prefixLen);
		for (; !Eof(); Next(1)) {
			int cell = ParseFanoutCell();
			if (0 <= cell) {
				fanout.SetBucket(cell, GetEntryObjectId());
			}
			else {
				StoreNonNote();
			}
		}
		return fanout;
	}

	private int ParseFanoutCell() {
		if (NameLength == 2 && IsTree) {
			try {
				return (RawParseUtils.ParseHexInt4(path[pathOffset + 0]) << 4) | RawParseUtils.ParseHexInt4(path[pathOffset + 1]);
			}
			catch (System.IndexOutOfRangeException notHex) {
				return -1;
			}
		}
		return -1;
	}

	private void StoreNonNote() {
		ObjectId id = GetEntryObjectId();
		FileMode fileMode = EntryFileMode;
		byte[] name = new byte[NameLength];
		GetName(name, 0);
		NonNoteEntry ent = new NonNoteEntry(name, fileMode, id);
		if (firstNonNote == null) {
			firstNonNote = ent;
		}
		if (lastNonNote != null) {
			lastNonNote.next = ent;
		}
		lastNonNote = ent;
	}

	private bool IsTree => FileMode.TREE.Equals(mode);

	private bool IsHex {
		get {
			try {
				for (int i = pathOffset; i < pathLen; i++) {
					RawParseUtils.ParseHexInt4(path[i]);
				}
				return true;
			}
			catch (System.IndexOutOfRangeException fail) {
				return false;
			}
		}
	}
}
