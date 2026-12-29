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

/*
 * One chunk from a merge result. Each chunk contains a range from a
 * single sequence. In case of conflicts multiple chunks are reported for one
 * conflict. The conflictState tells when conflicts start and end.
 */
public class MergeChunk {
	/*
	 * A state telling whether a MergeChunk belongs to a conflict or not. The
	 * first chunk of a conflict is reported with a special state to be able to
	 * distinguish the border between two consecutive conflicts
	 */
	public class ConflictState : Sharpen.Enum {
		/*
		 * This chunk does not belong to a conflict
		 */
		public static readonly ConflictState NO_CONFLICT = (ConflictState)new ConflictState().Init("NO_CONFLICT", 0);

		/*
		 * This chunk does belong to a conflict and is the ours section of the
		 * conflicting chunks
		 */
		public static readonly ConflictState FIRST_CONFLICTING_RANGE = (ConflictState)new ConflictState().Init("FIRST_CONFLICTING_RANGE", 1);

		/*
		 * This chunk does belong to a conflict and is the base section of the
		 * conflicting chunks
		 *
		 * @since 6.7
		 */
		public static readonly ConflictState BASE_CONFLICTING_RANGE = (ConflictState)new ConflictState().Init("BASE_CONFLICTING_RANGE", 2);

		/*
		 * This chunk does belong to a conflict and is the theirs section of
		 * the conflicting chunks. It's a subsequent one.
		 */
		public static readonly ConflictState NEXT_CONFLICTING_RANGE = (ConflictState)new ConflictState().Init("NEXT_CONFLICTING_RANGE", 3);

		private static readonly ConflictState[] values_ = { NO_CONFLICT, FIRST_CONFLICTING_RANGE, BASE_CONFLICTING_RANGE, NEXT_CONFLICTING_RANGE };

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

	/*
	 * Creates a new empty MergeChunk
	 *
	 * @param sequenceIndex
	 *            determines to which sequence this chunks belongs to. Same as
	 *            in {@link org.eclipse.jgit.merge.MergeResult#add}
	 * @param begin
	 *            the first element from the specified sequence which should be
	 *            included in the merge result. Indexes start with 0.
	 * @param end
	 *            specifies the end of the range to be added. The element this
	 *            index points to is the first element which not added to the
	 *            merge result. All elements between begin (including begin) and
	 *            this element are added.
	 * @param conflictState
	 *            the state of this chunk. See
	 *            {@link org.eclipse.jgit.merge.MergeChunk.ConflictState}
	 */
	protected internal MergeChunk(int sequenceIndex, int begin, int end, MergeChunk.ConflictState conflictState) {
		this.sequenceIndex = sequenceIndex;
		this.begin = begin;
		this.end = end;
		this.conflictState = conflictState;
	}

	/*
	 * Get the index of the sequence to which this sequence chunks belongs to.
	 *
	 * @return the index of the sequence to which this sequence chunks belongs
	 *         to. Same as in {@link org.eclipse.jgit.merge.MergeResult#add}
	 */
	public virtual int GetSequenceIndex() {
		return sequenceIndex;
	}

	/*
	 * Get the first element from the specified sequence which should be
	 * included in the merge result.
	 *
	 * @return the first element from the specified sequence which should be
	 *         included in the merge result. Indexes start with 0.
	 */
	public virtual int GetBegin() {
		return begin;
	}

	/*
	 * Get the end of the range of this chunk.
	 *
	 * @return the end of the range of this chunk. The element this index points
	 *         to is the first element which not added to the merge result. All
	 *         elements between begin (including begin) and this element are
	 *         added.
	 */
	public virtual int GetEnd() {
		return end;
	}

	/*
	 * Get the state of this chunk.
	 *
	 * @return the state of this chunk. See
	 *         {@link org.eclipse.jgit.merge.MergeChunk.ConflictState}
	 */
	public virtual MergeChunk.ConflictState GetConflictState() {
		return conflictState;
	}
}
