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

/// <summary>
/// Compares two <see cref="Sequence"/>s to create an
/// <see cref="EditList"/> of changes.
/// </summary>
/// <remarks>
/// An algorithm's <c>diff</c> method must be callable from concurrent threads
/// without data collisions. This permits some algorithms to use a singleton
/// pattern, with concurrent invocations using the same singleton. Other
/// algorithms may support parameterization, in which case the caller can create
/// a unique instance per thread.
/// </remarks>
public abstract class DiffAlgorithm {
	/// <summary>Supported diff algorithm</summary>
	public class SupportedAlgorithm : Sharpen.Enum {
		/// <summary>Myers diff algorithm</summary>
		[Sharpen.JavaName("MYERS")] public static readonly SupportedAlgorithm Myers = (SupportedAlgorithm)new SupportedAlgorithm().Init("MYERS", 0);

		/// <summary>Histogram diff algorithm</summary>
		[Sharpen.JavaName("HISTOGRAM")] public static readonly SupportedAlgorithm Histogram = (SupportedAlgorithm)new SupportedAlgorithm().Init("HISTOGRAM", 1);

		private static readonly SupportedAlgorithm[] values_ = { Myers, Histogram };

		public static SupportedAlgorithm[] Values() {
			return (SupportedAlgorithm[])values_.Clone();
		}

		public static SupportedAlgorithm ValueOf(string name) {
			return (SupportedAlgorithm)Sharpen.Enum.ValueOf(typeof(SupportedAlgorithm), name);
		}
	}

	/// <summary>Get diff algorithm</summary>
	/// <param name="alg">
	/// the diff algorithm for which an implementation should be
	///            returned
	/// </param>
	/// <returns>an implementation of the specified diff algorithm</returns>
	public static DiffAlgorithm GetAlgorithm(DiffAlgorithm.SupportedAlgorithm alg) {
		switch (alg.Ordinal()) {
		case 0 /* MYERS */:
			return MyersDiff.Instance;
		case 1 /* HISTOGRAM */:
			return new HistogramDiff();
		default:
			throw new System.ArgumentException();
		}
	}

	/// <summary>Compare two sequences and identify a list of edits between them.</summary>
	/// <typeparam name="S">type of sequence being compared.</typeparam>
	/// <param name="cmp">the comparator supplying the element equivalence function.</param>
	/// <param name="a">
	/// the first (also known as old or pre-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'A' side: <see cref="Edit.BeginA"/>,
	///            <see cref="Edit.EndA"/>.
	/// </param>
	/// <param name="b">
	/// the second (also known as new or post-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'B' side: <see cref="Edit.BeginB"/>,
	///            <see cref="Edit.EndB"/>.
	/// </param>
	/// <returns>
	/// a modifiable edit list comparing the two sequences. If empty, the
	///         sequences are identical according to <c>cmp</c>'s rules. The
	///         result list is never null.
	/// </returns>
	public virtual EditList Diff<S>(SequenceComparator<S> cmp, S a, S b) where S : Sequence {
		Edit region = cmp.ReduceCommonStartEnd(a, b, CoverEdit<S>(a, b));
		switch (region.GetType().Ordinal()) {
		case 0 /* INSERT */:
		case 1 /* DELETE */:
			return EditList.Singleton(region);
		case 2 /* REPLACE */:
			{
				if (region.LengthA == 1 && region.LengthB == 1) {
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

	/// <summary>Reorganize an <see cref="EditList"/> for better diff consistency.</summary>
	/// <typeparam name="S">type of sequence being compared.</typeparam>
	/// <param name="cmp">the comparator supplying the element equivalence function.</param>
	/// <param name="e">a modifiable edit list comparing the provided sequences.</param>
	/// <param name="a">the first (also known as old or pre-image) sequence.</param>
	/// <param name="b">the second (also known as new or post-image) sequence.</param>
	/// <returns>
	/// a modifiable edit list with edit regions shifted to their
	///         latest possible location. The result list is never null.
	/// </returns>
	/// <remarks>
	/// <para>
	/// <c>DiffAlgorithms</c> may return <see cref="Edit.Type.Insert"/> or
	/// <see cref="Edit.Type.Delete"/> edits that can be "shifted". For
	/// example, the deleted section
	/// <code>
	/// -a
	/// -b
	/// -c
	///  a
	///  b
	///  c
	/// </code>
	/// can be shifted down by 1, 2 or 3 locations.
	/// </para><para>
	/// To avoid later merge issues, we shift such edits to a
	/// consistent location. <c>normalize</c> uses a simple strategy of
	/// shifting such edits to their latest possible location.
	/// </para><para>
	/// This strategy may not always produce an aesthetically pleasing
	/// diff. For instance, it works well with
	/// <code>
	///  function1 {
	///   ...
	///  }
	///
	/// +function2 {
	/// + ...
	/// +}
	/// +
	/// function3 {
	/// ...
	/// }
	/// </code>
	/// but less so for
	/// <code>
	///  #
	///  # comment1
	///  #
	///  function1() {
	///  }
	///
	///  #
	/// +# comment3
	/// +#
	/// +function3() {
	/// +}
	/// +
	/// +#
	///  # comment2
	///  #
	///  function2() {
	///  }
	/// </code>
	/// <see href="https://github.com/mhagger/diff-slider-tools">More
	/// sophisticated strategies</see> are possible, say by calculating a
	/// suitable "aesthetic cost" for each possible position and using
	/// the lowest cost, but <c>normalize</c> just shifts edits
	/// to the end as much as possible.</para>
	/// </remarks>
	private static EditList Normalize<S>(SequenceComparator<S> cmp, EditList e, S a, S b) where S : Sequence {
		Edit prev = null;
		for (int i = e.Size() - 1; i >= 0; i--) {
			Edit cur = e.Get(i);
			Edit.Type curType = cur.GetType();
			int maxA = (prev == null) ? a.Size() : prev.beginA;
			int maxB = (prev == null) ? b.Size() : prev.beginB;
			if (curType == Edit.Type.Insert) {
				while (cur.endA < maxA && cur.endB < maxB && cmp.Equals(b, cur.beginB, b, cur.endB)) {
					cur.Shift(1);
				}
			}
			else if (curType == Edit.Type.Delete) {
				while (cur.endA < maxA && cur.endB < maxB && cmp.Equals(a, cur.beginA, a, cur.endA)) {
					cur.Shift(1);
				}
			}
			prev = cur;
		}
		return e;
	}

	/// <summary>
	/// Compare two sequences and identify a list of edits between them.
	///
	/// This method should be invoked only after the two sequences have been
	/// proven to have no common starting or ending elements. The expected
	/// elimination of common starting and ending elements is automatically
	/// performed by the <see cref="DiffAlgorithm.Diff"/>
	/// method, which invokes this method using
	/// <see cref="Subsequence{S}"/>s.
	/// </summary>
	/// <typeparam name="S">type of sequence being compared.</typeparam>
	/// <param name="cmp">the comparator supplying the element equivalence function.</param>
	/// <param name="a">
	/// the first (also known as old or pre-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'A' side: <see cref="Edit.BeginA"/>,
	///            <see cref="Edit.EndA"/>.
	/// </param>
	/// <param name="b">
	/// the second (also known as new or post-image) sequence. Edits
	///            returned by this algorithm will reference indexes using the
	///            'B' side: <see cref="Edit.BeginB"/>,
	///            <see cref="Edit.EndB"/>.
	/// </param>
	/// <returns>a modifiable edit list comparing the two sequences.</returns>
	public abstract EditList DiffNonCommon<S>(SequenceComparator<S> cmp, S a, S b) where S : Sequence;
}
