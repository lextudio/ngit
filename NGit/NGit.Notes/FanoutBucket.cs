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
using FileMode = NGit.FileMode;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using TreeFormatter = NGit.TreeFormatter;

/// <summary>
/// A note tree holding only note subtrees, each named using a 2 digit hex name.
///
/// The fanout buckets/trees contain on average 256 subtrees, naming the subtrees
/// by a slice of the ObjectId contained within them, from "00" through "ff".
///
/// Each fanout bucket has a <c>prefixLen</c> that defines how many digits it
/// skips in an ObjectId before it gets to the digits matching <c>table</c>.
///
/// The root tree has <c>prefixLen == 0</c>, and thus does not skip any digits.
/// For ObjectId "c0ffee...", the note (if it exists) will be stored within the
/// bucket <c>table[0xc0]</c>.
///
/// The first level tree has <c>prefixLen == 2</c>, and thus skips the first two
/// digits. For the same example "c0ffee..." object, its note would be found
/// within the <c>table[0xff]</c> bucket (as first 2 digits "c0" are skipped).
///
/// Each subtree is loaded on-demand, reducing startup latency for reads that
/// only need to examine a few objects. However, due to the rather uniform
/// distribution of the SHA-1 hash that is used for ObjectIds, accessing 256
/// objects is very likely to load all of the subtrees into memory.
///
/// A FanoutBucket must be parsed from a tree object by <see cref="NoteParser"/>.
/// </summary>
internal class FanoutBucket : InMemoryNoteBucket {
	/// <summary>
	/// Fan-out table similar to the PackIndex structure.
	///
	/// Notes for an object are stored within the sub-bucket that is held here as
	/// <c>table[ objectId.getByte( prefixLen / 2 ) ]</c>. If the slot is null
	/// there are no notes with that prefix.
	/// </summary>
	private readonly NoteBucket[] table;

	/// <summary>Number of non-null slots in <c>table</c>.</summary>
	private int cnt;

	internal FanoutBucket(int prefixLen) : base(prefixLen) {
		table = new NoteBucket[256];
	}

	internal virtual void SetBucket(int cell, ObjectId id) {
		table[cell] = new FanoutBucket.LazyNoteBucket(this, id);
		cnt++;
	}

	internal virtual void SetBucket(int cell, InMemoryNoteBucket bucket) {
		table[cell] = bucket;
		cnt++;
	}

	internal override Note GetNote(AnyObjectId objId, ObjectReader or) {
		NoteBucket b = table[Cell(objId)];
		return b != null ? b.GetNote(objId, or) : null;
	}

	internal virtual NoteBucket GetBucket(int cell) {
		return table[cell];
	}

	internal static InMemoryNoteBucket LoadIfLazy(NoteBucket b, AnyObjectId prefix, ObjectReader or) {
		if (b == null) {
			return null;
		}
		if (b is InMemoryNoteBucket) {
			return (InMemoryNoteBucket)b;
		}
		return ((FanoutBucket.LazyNoteBucket)b).Load(prefix, or);
	}

	internal sealed class Iterator_1 : global::Sharpen.Iterator<Note> {
		internal Iterator_1(FanoutBucket outer_, MutableObjectId val_id, ObjectReader val_reader) {
			this.outer_ = outer_;
			this.val_id = val_id;
			this.val_reader = val_reader;
		}

		internal int cell;

		internal global::Sharpen.Iterator<Note> itr;

		public bool HasNext() {
			if (itr != null && itr.HasNext()) {
				return true;
			}
			for (; cell < outer_.table.Length; cell++) {
				NoteBucket b = outer_.table[cell];
				if (b == null) {
					continue;
				}
				try {
					val_id.SetByte(outer_.prefixLen >> 1, cell);
					itr = b.Iterator(val_id, val_reader);
				}
				catch (System.IO.IOException err) {
					throw new Sharpen.RuntimeException(Throwables.TextOf(err), err);
				}
				if (itr.HasNext()) {
					cell++;
					return true;
				}
			}
			return false;
		}

		public Note Next() {
			if (HasNext()) {
				return itr.Next();
			}
			throw new NoSuchElementException();
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly MutableObjectId val_id;

		internal readonly ObjectReader val_reader;

		internal readonly FanoutBucket outer_;
	}

	internal override global::Sharpen.Iterator<Note> Iterator(AnyObjectId objId, ObjectReader reader) {
		MutableObjectId id = new MutableObjectId();
		id.FromObjectId(objId);
		return new Iterator_1(this, id, reader);
	}

	internal override int EstimateSize(AnyObjectId noteOn, ObjectReader or) {
		// If most of this fan-out is full, estimate it should still be split.
		if (LeafBucket.MAX_SIZE * 3 / 4 <= cnt) {
			return 1 + LeafBucket.MAX_SIZE;
		}
		// Due to the uniform distribution of ObjectIds, having less nodes full
		// indicates a good chance the total number of children below here
		// is less than the MAX_SIZE split point. Get a more accurate count.
		MutableObjectId id = new MutableObjectId();
		id.FromObjectId(noteOn);
		int sz = 0;
		for (int cell = 0; cell < 256; cell++) {
			NoteBucket b = table[cell];
			if (b == null) {
				continue;
			}
			id.SetByte(prefixLen >> 1, cell);
			sz += b.EstimateSize(id, or);
			if (LeafBucket.MAX_SIZE < sz) {
				break;
			}
		}
		return sz;
	}

	internal override InMemoryNoteBucket Set(AnyObjectId noteOn, AnyObjectId noteData, ObjectReader or) {
		int cell = Cell(noteOn);
		NoteBucket b = table[cell];
		if (b == null) {
			if (noteData == null) {
				return this;
			}
			LeafBucket n = new LeafBucket(prefixLen + 2);
			table[cell] = n.Set(noteOn, noteData, or);
			cnt++;
			return this;
		}
		NoteBucket n_1 = b.Set(noteOn, noteData, or);
		if (n_1 == null) {
			table[cell] = null;
			cnt--;
			if (cnt == 0) {
				return null;
			}
			return ContractIfTooSmall(noteOn, or);
		}
		else if (n_1 != b) {
			table[cell] = n_1;
		}
		return this;
	}

	internal virtual InMemoryNoteBucket ContractIfTooSmall(AnyObjectId noteOn, ObjectReader or) {
		if (EstimateSize(noteOn, or) < LeafBucket.MAX_SIZE) {
			// We are small enough to just contract to a single leaf.
			InMemoryNoteBucket r = new LeafBucket(prefixLen);
			for (global::Sharpen.Iterator<Note> i = Iterator(noteOn, or); i.HasNext(); ) {
				r = r.Append(i.Next());
			}
			r.nonNotes = nonNotes;
			return r;
		}
		return this;
	}

	private static readonly byte[] hexchar = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')), unchecked((byte)('a')), unchecked((byte)('b')), unchecked((byte)('c')), unchecked((byte)('d')), unchecked((byte)('e')), unchecked((byte)('f')) };

	internal override ObjectId WriteTree(ObjectInserter inserter) {
		return inserter.Insert(Build(true, inserter));
	}

	internal override ObjectId TreeId {
		get {
			try {
				using (ObjectInserter.Formatter f = new ObjectInserter.Formatter())
				{
					return f.IdFor(Build(false, null));
				}
			}
			catch (System.IO.IOException e) {
				// should never happen as we are not inserting
				throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
			}
		}
	}

	private TreeFormatter Build(bool insert, ObjectInserter inserter) {
		byte[] nameBuf = new byte[2];
		TreeFormatter fmt = new TreeFormatter(TreeSize());
		NonNoteEntry e = nonNotes;
		for (int cell = 0; cell < 256; cell++) {
			NoteBucket b = table[cell];
			if (b == null) {
				continue;
			}
			nameBuf[0] = hexchar[cell >>> 4];
			nameBuf[1] = hexchar[cell & 0x0f];
			while (e != null && e.PathCompare(nameBuf, 0, 2, FileMode.TREE) < 0) {
				e.Format(fmt);
				e = e.next;
			}
			ObjectId id;
			if (insert) {
				id = b.WriteTree(inserter);
			}
			else {
				id = b.TreeId;
			}
			fmt.Append(nameBuf, 0, 2, FileMode.TREE, id);
		}
		for (; e != null; e = e.next) {
			e.Format(fmt);
		}
		return fmt;
	}

	private int TreeSize() {
		int sz = cnt * TreeFormatter.EntrySize(FileMode.TREE, 2);
		for (NonNoteEntry e = nonNotes; e != null; e = e.next) {
			sz += e.TreeEntrySize();
		}
		return sz;
	}

	internal override InMemoryNoteBucket Append(Note note) {
		int cell = Cell(note);
		InMemoryNoteBucket b = (InMemoryNoteBucket)table[cell];
		if (b == null) {
			LeafBucket n = new LeafBucket(prefixLen + 2);
			table[cell] = n.Append(note);
			cnt++;
		}
		else {
			InMemoryNoteBucket n = b.Append(note);
			if (n != b) {
				table[cell] = n;
			}
		}
		return this;
	}

	private int Cell(AnyObjectId id) {
		return id.GetByte(prefixLen >> 1);
	}

	internal class LazyNoteBucket : NoteBucket {
		internal readonly ObjectId treeId;

		internal LazyNoteBucket(FanoutBucket outer_, ObjectId treeId) {
			this.outer_ = outer_;
			this.treeId = treeId;
		}

		internal override Note GetNote(AnyObjectId objId, ObjectReader or) {
			return Load(objId, or).GetNote(objId, or);
		}

		internal override global::Sharpen.Iterator<Note> Iterator(AnyObjectId objId, ObjectReader reader) {
			return Load(objId, reader).Iterator(objId, reader);
		}

		internal override int EstimateSize(AnyObjectId objId, ObjectReader or) {
			return Load(objId, or).EstimateSize(objId, or);
		}

		internal override InMemoryNoteBucket Set(AnyObjectId noteOn, AnyObjectId noteData, ObjectReader or) {
			return Load(noteOn, or).Set(noteOn, noteData, or);
		}

		internal override ObjectId WriteTree(ObjectInserter inserter) {
			return treeId;
		}

		internal override ObjectId TreeId => treeId;

		internal InMemoryNoteBucket Load(AnyObjectId prefix, ObjectReader or) {
			AbbreviatedObjectId p = prefix.Abbreviate(outer_.prefixLen + 2);
			InMemoryNoteBucket self = NoteParser.Parse(p, treeId, or);
			outer_.table[outer_.Cell(prefix)] = self;
			return self;
		}

		internal readonly FanoutBucket outer_;
	}
}
