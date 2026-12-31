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
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using TreeFormatter = NGit.TreeFormatter;

/// <summary>
/// A note tree holding only notes, with no subtrees.
///
/// The leaf bucket contains on average less than 256 notes, all of whom share
/// the same leading prefix. If a notes branch has less than 256 notes, the top
/// level tree of the branch should be a LeafBucket. Once a notes branch has more
/// than 256 notes, the root should be a <see cref="FanoutBucket"/> and the LeafBucket
/// will appear only as a cell of a FanoutBucket.
///
/// Entries within the LeafBucket are stored sorted by ObjectId, and lookup is
/// performed using binary search. As the entry list should contain fewer than
/// 256 elements, the average number of compares to find an element should be
/// less than 8 due to the O(log N) lookup behavior.
///
/// A LeafBucket must be parsed from a tree object by <see cref="NoteParser"/>.
/// </summary>
internal class LeafBucket : InMemoryNoteBucket {
	[Sharpen.JavaName("MAX_SIZE")] internal const int MaxSize = 256;

	/// <summary>All note blobs in this bucket, sorted sequentially.</summary>
	private Note[] notes;

	/// <summary>Number of items in <c>notes</c>.</summary>
	private int cnt;

	internal LeafBucket(int prefixLen) : base(prefixLen) {
		notes = new Note[4];
	}

	private int Search(AnyObjectId objId) {
		int low = 0;
		int high = cnt;
		while (low < high) {
			int mid = (low + high) >>> 1;
			int cmp = objId.CompareTo(notes[mid]);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				return mid;
			}
			else {
				low = mid + 1;
			}
		}
		return -(low + 1);
	}

	internal override Note GetNote(AnyObjectId objId, ObjectReader or) {
		int idx = Search(objId);
		return 0 <= idx ? notes[idx] : null;
	}

	internal virtual Note Get(int index) {
		return notes[index];
	}

	internal virtual int Size() {
		return cnt;
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<Note> {
		internal Iterator_1(LeafBucket outer_) {
			this.outer_ = outer_;
		}

		internal int idx;

		public bool HasNext() {
			return idx < outer_.cnt;
		}

		public Note Next() {
			if (HasNext()) {
				return outer_.notes[idx++];
			}
			throw new NoSuchElementException();
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly LeafBucket outer_;
	}

	internal override global::Sharpen.Iterator<Note> Iterator(AnyObjectId objId, ObjectReader reader) {
		return new Iterator_1(this);
	}

	internal override int EstimateSize(AnyObjectId noteOn, ObjectReader or) {
		return cnt;
	}

	internal override InMemoryNoteBucket Set(AnyObjectId noteOn, AnyObjectId noteData, ObjectReader or) {
		int p = Search(noteOn);
		if (0 <= p) {
			if (noteData != null) {
				notes[p].SetData(noteData.Copy());
				return this;
			}
			JavaSystem.Arraycopy(notes, p + 1, notes, p, cnt - p - 1);
			cnt--;
			return 0 < cnt ? this : null;
		}
		else if (noteData != null) {
			if (ShouldSplit()) {
				return Split().Set(noteOn, noteData, or);
			}
			GrowIfFull();
			p = -(p + 1);
			if (p < cnt) {
				JavaSystem.Arraycopy(notes, p, notes, p + 1, cnt - p);
			}
			notes[p] = new Note(noteOn, noteData.Copy());
			cnt++;
			return this;
		}
		else {
			return this;
		}
	}

	internal override ObjectId WriteTree(ObjectInserter inserter) {
		return inserter.Insert(Build());
	}

	internal override ObjectId TreeId {
		get {
			using (ObjectInserter.Formatter f = new ObjectInserter.Formatter())
			{
				return f.IdFor(Build());
			}
		}
	}

	private TreeFormatter Build() {
		byte[] nameBuf = new byte[Constants.ObjectIdStringLength];
		int nameLen = Constants.ObjectIdStringLength - prefixLen;
		TreeFormatter fmt = new TreeFormatter(TreeSize(nameLen));
		NonNoteEntry e = nonNotes;
		for (int i = 0; i < cnt; i++) {
			Note n = notes[i];
			n.CopyTo(nameBuf, 0);
			while (e != null && e.PathCompare(nameBuf, prefixLen, nameLen, FileMode.RegularFile) < 0) {
				e.Format(fmt);
				e = e.next;
			}
			fmt.Append(nameBuf, prefixLen, nameLen, FileMode.RegularFile, n.Data);
		}
		for (; e != null; e = e.next) {
			e.Format(fmt);
		}
		return fmt;
	}

	private int TreeSize(int nameLen) {
		int sz = cnt * TreeFormatter.EntrySize(FileMode.RegularFile, nameLen);
		for (NonNoteEntry e = nonNotes; e != null; e = e.next) {
			sz += e.TreeEntrySize();
		}
		return sz;
	}

	internal virtual void ParseOneEntry(AnyObjectId noteOn, AnyObjectId noteData) {
		GrowIfFull();
		notes[cnt++] = new Note(noteOn, noteData.Copy());
	}

	internal override InMemoryNoteBucket Append(Note note) {
		if (ShouldSplit()) {
			return Split().Append(note);
		}
		GrowIfFull();
		notes[cnt++] = note;
		return this;
	}

	private void GrowIfFull() {
		if (notes.Length == cnt) {
			Note[] n = new Note[notes.Length * 2];
			JavaSystem.Arraycopy(notes, 0, n, 0, cnt);
			notes = n;
		}
	}

	private bool ShouldSplit() {
		return MaxSize <= cnt && prefixLen + 2 < Constants.ObjectIdStringLength;
	}

	internal virtual FanoutBucket Split() {
		FanoutBucket n = new FanoutBucket(prefixLen);
		for (int i = 0; i < cnt; i++) {
			n.Append(notes[i]);
		}
		n.nonNotes = nonNotes;
		return n;
	}
}
