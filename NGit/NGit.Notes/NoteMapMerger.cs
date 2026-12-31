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
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AnyObjectId = NGit.AnyObjectId;
using MergeStrategy = NGit.Merge.MergeStrategy;
using Merger = NGit.Merge.Merger;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using Repository = NGit.Repository;
using ThreeWayMerger = NGit.Merge.ThreeWayMerger;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Three-way note tree merge.</summary>
/// <remarks>
/// Direct implementation of NoteMap merger without using
/// <see cref="TreeWalk"/> and
/// <see cref="AbstractTreeIterator"/>
/// </remarks>
public class NoteMapMerger {
	[Sharpen.JavaName("EMPTY_FANOUT")] private static readonly FanoutBucket EmptyFanout = new FanoutBucket(0);

	[Sharpen.JavaName("EMPTY_LEAF")] private static readonly LeafBucket EmptyLeaf = new LeafBucket(0);

	private readonly Repository db;

	private readonly INoteMerger noteMerger;

	private readonly MergeStrategy nonNotesMergeStrategy;

	private readonly ObjectReader reader;

	private readonly ObjectInserter inserter;

	private readonly MutableObjectId objectIdPrefix;

	/// <summary>
	/// Constructs a NoteMapMerger with custom
	/// <see cref="INoteMerger"/> and custom
	/// <see cref="MergeStrategy"/>.
	/// </summary>
	/// <param name="db">Git repository</param>
	/// <param name="noteMerger">note merger for merging conflicting changes on a note</param>
	/// <param name="nonNotesMergeStrategy">merge strategy for merging non-note entries</param>
	public NoteMapMerger(Repository db, INoteMerger noteMerger, MergeStrategy nonNotesMergeStrategy) {
		this.db = db;
		this.reader = db.NewObjectReader();
		this.inserter = db.NewObjectInserter();
		this.noteMerger = noteMerger;
		this.nonNotesMergeStrategy = nonNotesMergeStrategy;
		this.objectIdPrefix = new MutableObjectId();
	}

	/// <summary>
	/// Constructs a NoteMapMerger with
	/// <see cref="DefaultNoteMerger"/> as the merger for notes
	/// and the <see cref="MergeStrategy.Resolve"/> as the
	/// strategy for resolving conflicts on non-notes
	/// </summary>
	/// <param name="db">Git repository</param>
	public NoteMapMerger(Repository db) : this(db, new DefaultNoteMerger(), MergeStrategy.Resolve) {
	}

	/// <summary>Performs the merge.</summary>
	/// <param name="base">base version of the note tree</param>
	/// <param name="ours">ours version of the note tree</param>
	/// <param name="theirs">theirs version of the note tree</param>
	/// <returns>merge result as a new NoteMap</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual NoteMap Merge(NoteMap @base, NoteMap ours, NoteMap theirs) {
		try {
			InMemoryNoteBucket mergedBucket = Merge(0, @base.Root, ours.Root, theirs.Root);
			inserter.Flush();
			return NoteMap.NewMap(mergedBucket, reader);
		}
		finally {
			reader.Close();
			inserter.Close();
		}
	}

	/// <summary>
	/// This method is called only when it is known that there is some difference
	/// between base, ours and theirs.
	/// </summary>
	/// <param name="treeDepth">depth of the tree</param>
	/// <param name="base">base version</param>
	/// <param name="ours">ours version</param>
	/// <param name="theirs">theirs version</param>
	/// <returns>merge result as an InMemoryBucket</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private InMemoryNoteBucket Merge(int treeDepth, InMemoryNoteBucket @base, InMemoryNoteBucket ours, InMemoryNoteBucket theirs) {
		InMemoryNoteBucket result;
		if (@base is FanoutBucket || ours is FanoutBucket || theirs is FanoutBucket) {
			result = MergeFanoutBucket(treeDepth, AsFanout(@base), AsFanout(ours), AsFanout(theirs));
		}
		else {
			result = MergeLeafBucket(treeDepth, (LeafBucket)@base, (LeafBucket)ours, (LeafBucket)theirs);
		}
		result.nonNotes = MergeNonNotes(NonNotes(@base), NonNotes(ours), NonNotes(theirs));
		return result;
	}

	private FanoutBucket AsFanout(InMemoryNoteBucket bucket) {
		if (bucket == null) {
			return EmptyFanout;
		}
		if (bucket is FanoutBucket) {
			return (FanoutBucket)bucket;
		}
		return ((LeafBucket)bucket).Split();
	}

	private static NonNoteEntry NonNotes(InMemoryNoteBucket b) {
		return b == null ? null : b.nonNotes;
	}

	private InMemoryNoteBucket MergeFanoutBucket(int treeDepth, FanoutBucket @base, FanoutBucket ours, FanoutBucket theirs) {
		FanoutBucket result = new FanoutBucket(treeDepth * 2);
		// walking through entries of base, ours, theirs
		for (int i = 0; i < 256; i++) {
			NoteBucket b = @base.GetBucket(i);
			NoteBucket o = ours.GetBucket(i);
			NoteBucket t = theirs.GetBucket(i);
			if (Equals(o, t)) {
				AddIfNotNull(result, i, o);
			}
			else if (Equals(b, o)) {
				AddIfNotNull(result, i, t);
			}
			else if (Equals(b, t)) {
				AddIfNotNull(result, i, o);
			}
			else {
				objectIdPrefix.SetByte(treeDepth, i);
				InMemoryNoteBucket mergedBucket = Merge(treeDepth + 1, FanoutBucket.LoadIfLazy(b, objectIdPrefix, reader), FanoutBucket.LoadIfLazy(o, objectIdPrefix, reader), FanoutBucket.LoadIfLazy(t, objectIdPrefix, reader));
				result.SetBucket(i, mergedBucket);
			}
		}
		return result.ContractIfTooSmall(objectIdPrefix, reader);
	}

	private static bool Equals(NoteBucket a, NoteBucket b) {
		if (a == null && b == null) {
			return true;
		}
		return a != null && b != null && a.TreeId.Equals(b.TreeId);
	}

	private void AddIfNotNull(FanoutBucket b, int cell, NoteBucket child) {
		if (child == null) {
			return;
		}
		if (child is InMemoryNoteBucket) {
			b.SetBucket(cell, child.WriteTree(inserter));
		}
		else {
			b.SetBucket(cell, child.TreeId);
		}
	}

	private InMemoryNoteBucket MergeLeafBucket(int treeDepth, LeafBucket bb, LeafBucket ob, LeafBucket tb) {
		bb = NotNullOrEmpty(bb);
		ob = NotNullOrEmpty(ob);
		tb = NotNullOrEmpty(tb);
		InMemoryNoteBucket result = new LeafBucket(treeDepth * 2);
		int bi = 0;
		int oi = 0;
		int ti = 0;
		while (bi < bb.Size() || oi < ob.Size() || ti < tb.Size()) {
			Note b = Get(bb, bi);
			Note o = Get(ob, oi);
			Note t = Get(tb, ti);
			Note min = Min(b, o, t);
			b = SameNoteOrNull(min, b);
			o = SameNoteOrNull(min, o);
			t = SameNoteOrNull(min, t);
			if (SameContent(o, t)) {
				result = AddIfNotNull(result, o);
			}
			else if (SameContent(b, o)) {
				result = AddIfNotNull(result, t);
			}
			else if (SameContent(b, t)) {
				result = AddIfNotNull(result, o);
			}
			else {
				result = AddIfNotNull(result, noteMerger.Merge(b, o, t, reader, inserter));
			}
			if (b != null) {
				bi++;
			}
			if (o != null) {
				oi++;
			}
			if (t != null) {
				ti++;
			}
		}
		return result;
	}

	private static LeafBucket NotNullOrEmpty(LeafBucket b) {
		return b != null ? b : EmptyLeaf;
	}

	private static Note Get(LeafBucket b, int i) {
		return i < b.Size() ? b.Get(i) : null;
	}

	private static Note Min(Note b, Note o, Note t) {
		Note min = b;
		if (min == null || (o != null && o.CompareTo(min) < 0)) {
			min = o;
		}
		if (min == null || (t != null && t.CompareTo(min) < 0)) {
			min = t;
		}
		return min;
	}

	private static Note SameNoteOrNull(Note min, Note other) {
		return SameNote(min, other) ? other : null;
	}

	private static bool SameNote(Note a, Note b) {
		if (a == null && b == null) {
			return true;
		}
		return a != null && b != null && AnyObjectId.IsEqual(a, b);
	}

	private static bool SameContent(Note a, Note b) {
		if (a == null && b == null) {
			return true;
		}
		return a != null && b != null && AnyObjectId.IsEqual(a.Data, b.Data);
	}

	private static InMemoryNoteBucket AddIfNotNull(InMemoryNoteBucket result, Note note) {
		if (note != null) {
			return result.Append(note);
		}
		return result;
	}

	private NonNoteEntry MergeNonNotes(NonNoteEntry baseList, NonNoteEntry oursList, NonNoteEntry theirsList) {
		if (baseList == null && oursList == null && theirsList == null) {
			return null;
		}
		ObjectId baseId = Write(baseList);
		ObjectId oursId = Write(oursList);
		ObjectId theirsId = Write(theirsList);
		inserter.Flush();
		Merger m = nonNotesMergeStrategy.NewMerger(db, true);
		if (m is ThreeWayMerger) {
			((ThreeWayMerger)m).SetBase(baseId);
		}
		if (!m.Merge(oursId, theirsId)) {
			throw new NotesMergeConflictException(baseList, oursList, theirsList);
		}
		ObjectId resultTreeId = m.ResultTreeId;
		AbbreviatedObjectId none = AbbreviatedObjectId.FromString("");
		//$NON-NLS-1$
		return NoteParser.Parse(none, resultTreeId, reader).nonNotes;
	}

	private ObjectId Write(NonNoteEntry list) {
		LeafBucket b = new LeafBucket(0);
		b.nonNotes = list;
		return b.WriteTree(inserter);
	}
}
