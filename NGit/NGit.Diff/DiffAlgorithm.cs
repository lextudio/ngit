/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;

/*
 * Compares two {@link org.eclipse.jgit.diff.Sequence}s to create an
 * {@link org.eclipse.jgit.diff.EditList} of changes.
 * <p>
 * An algorithm's {@code diff} method must be callable from concurrent threads
 * without data collisions. This permits some algorithms to use a singleton
 * pattern, with concurrent invocations using the same singleton. Other
 * algorithms may support parameterization, in which case the caller can create
 * a unique instance per thread.
 */
public abstract class DiffAlgorithm {
	/*
	 * Supported diff algorithm
	 */
	public class SupportedAlgorithm : Sharpen.Enum {
		/*
		 * Myers diff algorithm
		 */
		public static readonly SupportedAlgorithm MYERS = (SupportedAlgorithm)new SupportedAlgorithm().Init("MYERS", 0);

		/*
		 * Histogram diff algorithm
		 */
		public static readonly SupportedAlgorithm HISTOGRAM = (SupportedAlgorithm)new SupportedAlgorithm().Init("HISTOGRAM", 1);

		private static readonly SupportedAlgorithm[] values_ = { MYERS, HISTOGRAM };

		public static SupportedAlgorithm[] Values() {
			return (SupportedAlgorithm[])values_.Clone();
		}

		public static SupportedAlgorithm ValueOf(string name) {
			return (SupportedAlgorithm)Sharpen.Enum.ValueOf(typeof(SupportedAlgorithm), name);
		}
	}

	/*
	 * Get diff algorithm
	 *
	 * @param alg
	 *            the diff algorithm for which an implementation should be
	 *            returned
	 * @return an implementation of the specified diff algorithm
	 */
	public static DiffAlgorithm GetAlgorithm(DiffAlgorithm.SupportedAlgorithm alg) {
		switch (alg.Ordinal()) {
		case 0 /* MYERS */:
			return MyersDiff.INSTANCE;
		case 1 /* HISTOGRAM */:
			return new HistogramDiff();
		default:
			throw new System.ArgumentException();
		}
	}

	/*
	 * Compare two sequences and identify a list of edits between them.
	 *
	 * @param <S>
	 *            type of sequence being compared.
	 * @param cmp
	 *            the comparator supplying the element equivalence function.
	 * @param a
	 *            the first (also known as old or pre-image) sequence. Edits
	 *            returned by this algorithm will reference indexes using the
	 *            'A' side: {@link org.eclipse.jgit.diff.Edit#getBeginA()},
	 *            {@link org.eclipse.jgit.diff.Edit#getEndA()}.
	 * @param b
	 *            the second (also known as new or post-image) sequence. Edits
	 *            returned by this algorithm will reference indexes using the
	 *            'B' side: {@link org.eclipse.jgit.diff.Edit#getBeginB()},
	 *            {@link org.eclipse.jgit.diff.Edit#getEndB()}.
	 * @return a modifiable edit list comparing the two sequences. If empty, the
	 *         sequences are identical according to {@code cmp}'s rules. The
	 *         result list is never null.
	 */
	public virtual EditList Diff<S>(SequenceComparator<S> cmp, S a, S b) where S : Sequence {
		Edit region = cmp.ReduceCommonStartEnd(a, b, CoverEdit<S>(a, b));
		switch (region.GetType().Ordinal()) {
		case 0 /* INSERT */:
		case 1 /* DELETE */:
			return EditList.Singleton(region);
		case 2 /* REPLACE */:
			{
				if (region.GetLengthA() == 1 && region.GetLengthB() == 1) {
					return EditList.Singleton(region);
				}
				SubsequenceComparator<S> cs = new SubsequenceComparator<S>(cmp);
				Subsequence<S> @as = Subsequence.A<S>(a, region);
				Subsequence<S> bs = Subsequence.B<S>(b, region);
				EditList e = Subsequence.ToBase<S>(DiffNonCommon<Subsequence<S>>(cs, @as, bs), @as, bs);
				return Normalize<S>(cmp, e, a, b);
			}
		case 3 /* EMPTY */:
			return new EditList(0);
		default:
			throw new System.InvalidOperationException();
		}
	}

	private static Edit CoverEdit<S>(S a, S b) where S : Sequence {
		return new Edit(0, a.Size(), 0, b.Size());
	}

	/*
	 * Reorganize an {@link EditList} for better diff consistency.
	 * <p>
	 * {@code DiffAlgorithms} may return {@link Edit.Type#INSERT} or
	 * {@link Edit.Type#DELETE} edits that can be "shifted". For
	 * example, the deleted section
	 * <pre>
	 * -a
	 * -b
	 * -c
	 *  a
	 *  b
	 *  c
	 * </pre>
	 * can be shifted down by 1, 2 or 3 locations.
	 * <p>
	 * To avoid later merge issues, we shift such edits to a
	 * consistent location. {@code normalize} uses a simple strategy of
	 * shifting such edits to their latest possible location.
	 * <p>
	 * This strategy may not always produce an aesthetically pleasing
	 * diff. For instance, it works well with
	 * <pre>
	 *  function1 {
	 *   ...
	 *  }
	 *
	 * +function2 {
	 * + ...
	 * +}
	 * +
	 * function3 {
	 * ...
	 * }
	 * </pre>
	 * but less so for
	 * <pre>
	 *  #
	 *  # comment1
	 *  #
	 *  function1() {
	 *  }
	 *
	 *  #
	 * +# comment3
	 * +#
	 * +function3() {
	 * +}
	 * +
	 * +#
	 *  # comment2
	 *  #
	 *  function2() {
	 *  }
	 * </pre>
	 * <a href="https://github.com/mhagger/diff-slider-tools">More
	 * sophisticated strategies</a> are possible, say by calculating a
	 * suitable "aesthetic cost" for each possible position and using
	 * the lowest cost, but {@code normalize} just shifts edits
	 * to the end as much as possible.
	 *
	 * @param <S>
	 *            type of sequence being compared.
	 * @param cmp
	 *            the comparator supplying the element equivalence function.
	 * @param e
	 *            a modifiable edit list comparing the provided sequences.
	 * @param a
	 *            the first (also known as old or pre-image) sequence.
	 * @param b
	 *            the second (also known as new or post-image) sequence.
	 * @return a modifiable edit list with edit regions shifted to their
	 *         latest possible location. The result list is never null.
	 * @since 4.7
	 */
	private static EditList Normalize<S>(SequenceComparator<S> cmp, EditList e, S a, S b) where S : Sequence {
		Edit prev = null;
		for (int i = e.Size() - 1; i >= 0; i--) {
			Edit cur = e.Get(i);
			Edit.Type curType = cur.GetType();
			int maxA = (prev == null) ? a.Size() : prev.beginA;
			int maxB = (prev == null) ? b.Size() : prev.beginB;
			if (curType == Edit.Type.INSERT) {
				while (cur.endA < maxA && cur.endB < maxB && cmp.Equals(b, cur.beginB, b, cur.endB)) {
					cur.Shift(1);
				}
			}
			else if (curType == Edit.Type.DELETE) {
				while (cur.endA < maxA && cur.endB < maxB && cmp.Equals(a, cur.beginA, a, cur.endA)) {
					cur.Shift(1);
				}
			}
			prev = cur;
		}
		return e;
	}

	/*
	 * Compare two sequences and identify a list of edits between them.
	 *
	 * This method should be invoked only after the two sequences have been
	 * proven to have no common starting or ending elements. The expected
	 * elimination of common starting and ending elements is automatically
	 * performed by the {@link #diff(SequenceComparator, Sequence, Sequence)}
	 * method, which invokes this method using
	 * {@link org.eclipse.jgit.diff.Subsequence}s.
	 *
	 * @param <S>
	 *            type of sequence being compared.
	 * @param cmp
	 *            the comparator supplying the element equivalence function.
	 * @param a
	 *            the first (also known as old or pre-image) sequence. Edits
	 *            returned by this algorithm will reference indexes using the
	 *            'A' side: {@link org.eclipse.jgit.diff.Edit#getBeginA()},
	 *            {@link org.eclipse.jgit.diff.Edit#getEndA()}.
	 * @param b
	 *            the second (also known as new or post-image) sequence. Edits
	 *            returned by this algorithm will reference indexes using the
	 *            'B' side: {@link org.eclipse.jgit.diff.Edit#getBeginB()},
	 *            {@link org.eclipse.jgit.diff.Edit#getEndB()}.
	 * @return a modifiable edit list comparing the two sequences.
	 */
	public abstract EditList DiffNonCommon<S>(SequenceComparator<S> cmp, S a, S b) where S : Sequence;
}
