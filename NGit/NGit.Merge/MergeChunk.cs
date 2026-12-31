/*
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;

/// <summary>
/// One chunk from a merge result. Each chunk contains a range from a
/// single sequence. In case of conflicts multiple chunks are reported for one
/// conflict. The conflictState tells when conflicts start and end.
/// </summary>
public class MergeChunk {
	/// <summary>
	/// A state telling whether a MergeChunk belongs to a conflict or not. The
	/// first chunk of a conflict is reported with a special state to be able to
	/// distinguish the border between two consecutive conflicts
	/// </summary>
	public class ConflictState : Sharpen.Enum {
		/// <summary>This chunk does not belong to a conflict</summary>
		[Sharpen.JavaName("NO_CONFLICT")] public static readonly ConflictState NoConflict = (ConflictState)new ConflictState().Init("NO_CONFLICT", 0);

		/// <summary>
		/// This chunk does belong to a conflict and is the ours section of the
		/// conflicting chunks
		/// </summary>
		[Sharpen.JavaName("FIRST_CONFLICTING_RANGE")] public static readonly ConflictState FirstConflictingRange = (ConflictState)new ConflictState().Init("FIRST_CONFLICTING_RANGE", 1);

		/// <summary>
		/// This chunk does belong to a conflict and is the base section of the
		/// conflicting chunks
		/// </summary>
		[Sharpen.JavaName("BASE_CONFLICTING_RANGE")] public static readonly ConflictState BaseConflictingRange = (ConflictState)new ConflictState().Init("BASE_CONFLICTING_RANGE", 2);

		/// <summary>
		/// This chunk does belong to a conflict and is the theirs section of
		/// the conflicting chunks. It's a subsequent one.
		/// </summary>
		[Sharpen.JavaName("NEXT_CONFLICTING_RANGE")] public static readonly ConflictState NextConflictingRange = (ConflictState)new ConflictState().Init("NEXT_CONFLICTING_RANGE", 3);

		private static readonly ConflictState[] values_ = { NoConflict, FirstConflictingRange, BaseConflictingRange, NextConflictingRange };

		public static ConflictState[] Values() {
			return (ConflictState[])values_.Clone();
		}

		public static ConflictState ValueOf(string name) {
			return (ConflictState)Sharpen.Enum.ValueOf(typeof(ConflictState), name);
		}
	}

	private readonly int sequenceIndex;

	private readonly int begin;

	private readonly int end;

	private readonly MergeChunk.ConflictState conflictState;

	/// <summary>Creates a new empty MergeChunk</summary>
	/// <param name="sequenceIndex">
	/// determines to which sequence this chunks belongs to. Same as
	///            in <see cref="MergeResult.Add"/>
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
	/// the state of this chunk. See
	///            <see cref="MergeChunk.ConflictState"/>
	/// </param>
	protected internal MergeChunk(int sequenceIndex, int begin, int end, MergeChunk.ConflictState conflictState) {
		this.sequenceIndex = sequenceIndex;
		this.begin = begin;
		this.end = end;
		this.conflictState = conflictState;
	}

	/// <summary>Get the index of the sequence to which this sequence chunks belongs to.</summary>
	/// <value>
	/// the index of the sequence to which this sequence chunks belongs
	///         to. Same as in <see cref="MergeResult.Add"/>
	/// </value>
	public virtual int SequenceIndex => sequenceIndex;

	/// <summary>
	/// Get the first element from the specified sequence which should be
	/// included in the merge result.
	/// </summary>
	/// <value>
	/// the first element from the specified sequence which should be
	///         included in the merge result. Indexes start with 0.
	/// </value>
	public virtual int Begin => begin;

	/// <summary>Get the end of the range of this chunk.</summary>
	/// <value>
	/// the end of the range of this chunk. The element this index points
	///         to is the first element which not added to the merge result. All
	///         elements between begin (including begin) and this element are
	///         added.
	/// </value>
	public virtual int End => end;

	/// <summary>Get the state of this chunk.</summary>
	/// <returns>
	/// the state of this chunk. See
	///         <see cref="MergeChunk.ConflictState"/>
	/// </returns>
	public virtual MergeChunk.ConflictState GetConflictState() {
		return conflictState;
	}
}
