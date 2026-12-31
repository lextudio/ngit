/*
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using IntList = NGit.Util.IntList;
using Sequence = NGit.Diff.Sequence;

/// <summary>
/// The result of merging a number of <see cref="Sequence"/>
/// objects. These sequences have one common predecessor sequence. The result of
/// a merge is a list of MergeChunks. Each MergeChunk contains either a range (a
/// subsequence) from one of the merged sequences, a range from the common
/// predecessor or a conflicting range from one of the merged sequences. A
/// conflict will be reported as multiple chunks, one for each conflicting range.
/// The first chunk for a conflict is marked specially to distinguish the border
/// between two consecutive conflicts.
/// </summary>
/// <remarks>
/// This class does not know anything about how to present the merge result to
/// the end-user. MergeFormatters have to be used to construct something human
/// readable.
/// </remarks>
public class MergeResult : Iterable<MergeChunk> {
	private readonly List<Sequence> sequences;

	internal readonly IntList chunks = new IntList();

	private bool containsConflicts = false;

	/// <summary>Creates a new empty MergeResult</summary>
	/// <param name="sequences">
	/// contains the common predecessor sequence at position 0
	///            followed by the merged sequences. This list should not be
	///            modified anymore during the lifetime of this
	///            <see cref="MergeResult"/>.
	/// </param>
	public MergeResult(List<Sequence> sequences) {
		this.sequences = sequences;
	}

	/// <summary>
	/// Adds a new range from one of the merged sequences or from the common
	/// predecessor. This method can add conflicting and non-conflicting ranges
	/// controlled by the conflictState parameter
	/// </summary>
	/// <param name="srcIdx">
	/// determines from which sequence this range comes. An index of
	///            x specifies the x+1 element in the list of sequences
	///            specified to the constructor
	/// </param>
	/// <param name="begin">
	/// the first element from the specified sequence which should be
	///            included in the merge result. Indexes start with 0.
	/// </param>
	/// <param name="end">
	/// specifies the end of the range to be added. The element this
	///            index points to is the first element which not added to the
	///            merge result. All elements between begin (including begin) and
	///            this element are added.
	/// </param>
	/// <param name="conflictState">
	/// when set to NO_CONLICT a non-conflicting range is added.
	///            This will end implicitly all open conflicts added before.
	/// </param>
	public virtual void Add(int srcIdx, int begin, int end, MergeChunk.ConflictState conflictState) {
		chunks.Add(conflictState.Ordinal());
		chunks.Add(srcIdx);
		chunks.Add(begin);
		chunks.Add(end);
		if (conflictState != MergeChunk.ConflictState.NO_CONFLICT) {
			containsConflicts = true;
		}
	}

	/// <summary>
	/// Returns the common predecessor sequence and the merged sequence in one
	/// list. The common predecessor is the first element in the list
	/// </summary>
	/// <value>
	/// the common predecessor at position 0 followed by the merged
	///         sequences.
	/// </value>
	public virtual List<Sequence> Sequences => sequences;

	internal static readonly MergeChunk.ConflictState[] states = MergeChunk.ConflictState.Values();

	internal sealed class Iterator_1 : global::Sharpen.Iterator<MergeChunk> {
		internal Iterator_1(MergeResult outer_) {
			this.outer_ = outer_;
		}

		internal int idx;

		public bool HasNext() {
			return (idx < outer_.chunks.Size());
		}

		public MergeChunk Next() {
			MergeChunk.ConflictState state = states[outer_.chunks.Get(idx++)];
			int srcIdx = outer_.chunks.Get(idx++);
			int begin = outer_.chunks.Get(idx++);
			int end = outer_.chunks.Get(idx++);
			return new MergeChunk(srcIdx, begin, end, state);
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		internal readonly MergeResult outer_;
	}

	public virtual global::Sharpen.Iterator<MergeChunk> Iterator() {
		return new Iterator_1(this);
	}

	/// <summary>Whether this merge result contains conflicts</summary>
	/// <returns>true if this merge result contains conflicts</returns>
	public virtual bool ContainsConflicts() {
		return containsConflicts;
	}

	/// <summary>
	/// Sets explicitly whether this merge should be seen as containing a
	/// conflict or not. Needed because during RecursiveMerger we want to do
	/// content-merges and take the resulting content (even with conflict
	/// markers!) as new conflict-free content
	/// </summary>
	/// <param name="containsConflicts">
	/// whether this merge should be seen as containing a conflict or
	///            not.
	/// </param>
	protected internal virtual void SetContainsConflicts(bool containsConflicts) {
		this.containsConflicts = containsConflicts;
	}
}
