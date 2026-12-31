/*
 * Copyright (C) 2008-2009, Johannes E. Schindelin <johannes.schindelin@gmx.de>
 * Copyright (C) 2009, Johannes Schindelin <johannes.schindelin@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using DiffInterruptedException = NGit.Errors.DiffInterruptedException;
using IntList = NGit.Util.IntList;
using JGitText = NGit.Internal.JGitText;
using LongList = NGit.Util.LongList;

/// <summary>
/// Diff algorithm, based on "An O(ND) Difference Algorithm and its Variations",
/// by Eugene Myers.
/// </summary>
/// <typeparam name="S">type of sequence.</typeparam>
/// <remarks>
/// <para>
/// The basic idea is to put the line numbers of text A as columns ("x") and the
/// lines of text B as rows ("y"). Now you try to find the shortest "edit path"
/// from the upper left corner to the lower right corner, where you can always go
/// horizontally or vertically, but diagonally from (x,y) to (x+1,y+1) only if
/// line x in text A is identical to line y in text B.
/// </para><para>
/// Myers' fundamental concept is the "furthest reaching D-path on diagonal k": a
/// D-path is an edit path starting at the upper left corner and containing
/// exactly D non-diagonal elements ("differences"). The furthest reaching D-path
/// on diagonal k is the one that contains the most (diagonal) elements which
/// ends on diagonal k (where k = y - x).
/// </para><para>
/// Example:
///
/// <code>
///    H E L L O   W O R L D
///    ____
///  L     \___
///  O         \___
///  W             \________
/// </code>
/// </para><para>
/// Since every D-path has exactly D horizontal or vertical elements, it can only
/// end on the diagonals -D, -D+2, ..., D-2, D.
/// </para><para>
/// Since every furthest reaching D-path contains at least one furthest reaching
/// (D-1)-path (except for D=0), we can construct them recursively.
/// </para><para>
/// Since we are really interested in the shortest edit path, we can start
/// looking for a 0-path, then a 1-path, and so on, until we find a path that
/// ends in the lower right corner.
/// </para><para>
/// To save space, we do not need to store all paths (which has quadratic space
/// requirements), but generate the D-paths simultaneously from both sides. When
/// the ends meet, we will have found "the middle" of the path. From the end
/// points of that diagonal part, we can generate the rest recursively.
/// </para><para>
/// This only requires linear space.
/// </para><para>
/// The overall (runtime) complexity is:
///
/// <code>
///     O(N * D^2 + 2 * N/2 * (D/2)^2 + 4 * N/4 * (D/4)^2 + ...)
///     = O(N * D^2 * 5 / 4) = O(N * D^2),
/// </code>
/// </para><para>
/// (With each step, we have to find the middle parts of twice as many regions as
/// before, but the regions (as well as the D) are halved.)
/// </para><para>
/// So the overall runtime complexity stays the same with linear space, albeit
/// with a larger constant factor.</para>
/// </remarks>
public class MyersDiff<S> where S : Sequence {
	/// <summary>
	/// The list of edits found during the last call to
	/// <c>calculateEdits(Edit)</c>
	/// </summary>
	protected internal EditList edits;

	/// <summary>Comparison function for sequences.</summary>
	protected internal HashedSequenceComparator<S> cmp;

	/// <summary>The first text to be compared. Referred to as "Text A" in the comments</summary>
	protected internal HashedSequence<S> a;

	/// <summary>The second text to be compared. Referred to as "Text B" in the comments</summary>
	protected internal HashedSequence<S> b;

	internal MyersDiff(EditList edits, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b, Edit region) {
		Init_();
		this.edits = edits;
		this.cmp = cmp;
		this.a = a;
		this.b = b;
		CalculateEdits(region);
	}

	// TODO: use ThreadLocal for future multi-threaded operations
	internal MyersDiff<S>.MiddleEdit middle;

	/// <summary>
	/// Entrypoint into the algorithm this class is all about. This method triggers that the
	/// differences between A and B are calculated in form of a list of edits.
	/// </summary>
	/// <param name="r">portion of the sequences to examine.</param>
	internal void CalculateEdits(Edit r) {
		middle.Initialize(r.beginA, r.endA, r.beginB, r.endB);
		if (middle.beginA >= middle.endA && middle.beginB >= middle.endB) {
			return;
		}
		CalculateEdits(middle.beginA, middle.endA, middle.beginB, middle.endB);
	}

	/// <summary>
	/// Calculates the differences between a given part of A against another
	/// given part of B
	/// </summary>
	/// <param name="beginA">
	/// start of the part of A which should be compared
	///            (0&lt;=beginA&lt;sizeof(A))
	/// </param>
	/// <param name="endA">
	/// end of the part of A which should be compared
	///            (beginA&lt;=endA&lt;sizeof(A))
	/// </param>
	/// <param name="beginB">
	/// start of the part of B which should be compared
	///            (0&lt;=beginB&lt;sizeof(B))
	/// </param>
	/// <param name="endB">
	/// end of the part of B which should be compared
	///            (beginB&lt;=endB&lt;sizeof(B))
	/// </param>
	protected internal virtual void CalculateEdits(int beginA, int endA, int beginB, int endB) {
		Edit edit = middle.Calculate(beginA, endA, beginB, endB);
		if (beginA < edit.beginA || beginB < edit.beginB) {
			int k = edit.beginB - edit.beginA;
			int x = middle.backward.Snake(k, edit.beginA);
			CalculateEdits(beginA, x, beginB, k + x);
		}
		if (edit.GetType() != Edit.Type.Empty) {
			edits.Add(edits.Size(), edit);
		}
		// after middle
		if (endA > edit.endA || endB > edit.endB) {
			int k = edit.endB - edit.endA;
			int x = middle.forward.Snake(k, edit.endA);
			CalculateEdits(x, endA, k + x, endB);
		}
	}

	/// <summary>
	/// A class to help bisecting the sequences a and b to find minimal
	/// edit paths.
	///
	/// As the arrays are reused for space efficiency, you will need one
	/// instance per thread.
	///
	/// The entry function is the calculate() method.
	/// </summary>
	internal class MiddleEdit {
		internal virtual void Initialize(int beginA, int endA, int beginB, int endB) {
			this.beginA = beginA;
			this.endA = endA;
			this.beginB = beginB;
			this.endB = endB;
			// strip common parts on either end
			int k = beginB - beginA;
			this.beginA = forward.Snake(k, beginA);
			this.beginB = k + this.beginA;
			k = endB - endA;
			this.endA = backward.Snake(k, endA);
			this.endB = k + this.endA;
		}

		/*
		 * This function calculates the "middle" Edit of the shortest
		 * edit path between the given subsequences of a and b.
		 *
		 * Once a forward path and a backward path meet, we found the
		 * middle part.  From the last snake end point on both of them,
		 * we construct the Edit.
		 *
		 * It is assumed that there is at least one edit in the range.
		 */
		// TODO: measure speed impact when this is synchronized
		internal virtual Edit Calculate(int beginA, int endA, int beginB, int endB) {
			if (beginA == endA || beginB == endB) {
				return new Edit(beginA, endA, beginB, endB);
			}
			this.beginA = beginA;
			this.endA = endA;
			this.beginB = beginB;
			this.endB = endB;
			/*
			 * Following the conventions in Myers' paper, "k" is
			 * the difference between the index into "b" and the
			 * index into "a".
			 */
			int minK = beginB - endA;
			int maxK = endB - beginA;
			forward.Initialize(beginB - beginA, beginA, minK, maxK);
			backward.Initialize(endB - endA, endA, minK, maxK);
			for (int d = 1; ; d++) {
				if (forward.Calculate(d) || backward.Calculate(d)) {
					return edit;
				}
			}
		}

		/*
		 * For each d, we need to hold the d-paths for the diagonals
		 * k = -d, -d + 2, ..., d - 2, d.  These are stored in the
		 * forward (and backward) array.
		 *
		 * As we allow subsequences, too, this needs some refinement:
		 * the forward paths start on the diagonal forwardK =
		 * beginB - beginA, and backward paths start on the diagonal
		 * backwardK = endB - endA.
		 *
		 * So, we need to hold the forward d-paths for the diagonals
		 * k = forwardK - d, forwardK - d + 2, ..., forwardK + d and
		 * the analogue for the backward d-paths.  This means that
		 * we can turn (k, d) into the forward array index using this
		 * formula:
		 *
		 *	i = (d + k - forwardK) / 2
		 *
		 * There is a further complication: the edit paths should not
		 * leave the specified subsequences, so k is bounded by
		 * minK = beginB - endA and maxK = endB - beginA.  However,
		 * (k - forwardK) _must_ be odd whenever d is odd, and it
		 * _must_ be even when d is even.
		 *
		 * The values in the "forward" and "backward" arrays are
		 * positions ("x") in the sequence a, to get the corresponding
		 * positions ("y") in the sequence b, you have to calculate
		 * the appropriate k and then y:
		 *
		 *	k = forwardK - d + i * 2
		 *	y = k + x
		 *
		 * (substitute backwardK for forwardK if you want to get the
		 * y position for an entry in the "backward" array.
		 */
		internal MyersDiff<S>.MiddleEdit.EditPaths forward;

		internal MyersDiff<S>.MiddleEdit.EditPaths backward;

		/* Some variables which are shared between methods */
		protected internal int beginA;

		protected internal int endA;

		protected internal int beginB;

		protected internal int endB;

		protected internal Edit edit;

		internal abstract class EditPaths {
			internal IntList x = new IntList();

			internal LongList snake = new LongList();

			internal int beginK;

			internal int endK;

			internal int middleK;

			internal int prevBeginK;

			internal int prevEndK;

			/* if we hit one end early, no need to look further */
			internal int minK;

			internal int maxK;

			// TODO: better explanation
			internal int GetIndex(int d, int k) {
				// TODO: remove
				if (((d + k - middleK) % 2) != 0) {
					throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().unexpectedOddResult, Integer.ValueOf(d), Integer.ValueOf(k), Integer.ValueOf(middleK)));
				}
				return (d + k - middleK) / 2;
			}

			internal int GetX(int d, int k) {
				// TODO: remove
				if (k < beginK || k > endK) {
					throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().kNotInRange, Integer.ValueOf(k), Integer.ValueOf(beginK), Integer.ValueOf(endK)));
				}
				return x.Get(GetIndex(d, k));
			}

			internal long GetSnake(int d, int k) {
				// TODO: remove
				if (k < beginK || k > endK) {
					throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().kNotInRange, Integer.ValueOf(k), Integer.ValueOf(beginK), Integer.ValueOf(endK)));
				}
				return snake.Get(GetIndex(d, k));
			}

			internal int ForceKIntoRange(int k) {
				/* if k is odd, so must be the result */
				if (k < minK) {
					return minK + ((k ^ minK) & 1);
				}
				else if (k > maxK) {
					return maxK - ((k ^ maxK) & 1);
				}
				return k;
			}

			internal virtual void Initialize(int k, int x, int minK, int maxK) {
				this.minK = minK;
				this.maxK = maxK;
				beginK = endK = middleK = k;
				this.x.Clear();
				this.x.Add(x);
				snake.Clear();
				snake.Add(NewSnake(k, x));
			}

			internal abstract int Snake(int k, int x);

			internal abstract int GetLeft(int x);

			internal abstract int GetRight(int x);

			internal abstract bool IsBetter(int left, int right);

			internal abstract void AdjustMinMaxK(int k, int x);

			internal abstract bool Meets(int d, int k, int x, long snake);

			internal long NewSnake(int k, int x) {
				long y = (long)k + x;
				long ret = ((long)x) << 32;
				return ret | y;
			}

			internal int Snake2x(long snake) {
				return (int)(snake >>> 32);
			}

			internal int Snake2y(long snake) {
				return (int)snake;
			}

			internal bool MakeEdit(long snake1, long snake2) {
				int x1 = Snake2x(snake1);
				int x2 = Snake2x(snake2);
				int y1 = Snake2y(snake1);
				int y2 = Snake2y(snake2);
				/*
				 * Check for incompatible partial edit paths:
				 * when there are ambiguities, we might have
				 * hit incompatible (i.e. non-overlapping)
				 * forward/backward paths.
				 *
				 * In that case, just pretend that we have
				 * an empty edit at the end of one snake; this
				 * will force a decision which path to take
				 * in the next recursion step.
				 */
				if (x1 > x2 || y1 > y2) {
					x1 = x2;
					y1 = y2;
				}
				outer_.edit = new Edit(x1, x2, y1, y2);
				return true;
			}

			internal virtual bool Calculate(int d) {
				prevBeginK = beginK;
				prevEndK = endK;
				beginK = ForceKIntoRange(middleK - d);
				endK = ForceKIntoRange(middleK + d);
				// TODO: handle i more efficiently
				// TODO: walk snake(k, getX(d, k)) only once per (d, k)
				// TODO: move end points out of the loop to avoid conditionals inside the loop
				// go backwards so that we can avoid temp vars
				for (int k = endK; k >= beginK; k -= 2) {
					if (Thread.Interrupted()) {
						throw new DiffInterruptedException();
					}
					int left = -1;
					int right = -1;
					long leftSnake = -1L;
					long rightSnake = -1L;
					// TODO: refactor into its own function
					if (k > prevBeginK) {
						int i = GetIndex(d - 1, k - 1);
						left = x.Get(i);
						int end = Snake(k - 1, left);
						leftSnake = left != end ? NewSnake(k - 1, end) : snake.Get(i);
						if (Meets(d, k - 1, end, leftSnake)) {
							return true;
						}
						left = GetLeft(end);
					}
					if (k < prevEndK) {
						int i = GetIndex(d - 1, k + 1);
						right = x.Get(i);
						int end = Snake(k + 1, right);
						rightSnake = right != end ? NewSnake(k + 1, end) : snake.Get(i);
						if (Meets(d, k + 1, end, rightSnake)) {
							return true;
						}
						right = GetRight(end);
					}
					int newX;
					long newSnake;
					if (k >= prevEndK || (k > prevBeginK && IsBetter(left, right))) {
						newX = left;
						newSnake = leftSnake;
					}
					else {
						newX = right;
						newSnake = rightSnake;
					}
					if (Meets(d, k, newX, newSnake)) {
						return true;
					}
					AdjustMinMaxK(k, newX);
					int i_1 = GetIndex(d, k);
					x.Set(i_1, newX);
					snake.Set(i_1, newSnake);
				}
				return false;
			}

			protected internal EditPaths(MyersDiff<S>.MiddleEdit outer_) {
				this.outer_ = outer_;
			}

			internal readonly MyersDiff<S>.MiddleEdit outer_;
		}

		internal class ForwardEditPaths : MyersDiff<S>.MiddleEdit.EditPaths {
			internal sealed override int Snake(int k, int x) {
				for (; x < outer_.endA && k + x < outer_.endB; x++) {
					if (!outer_.outer_.cmp.Equals(outer_.outer_.a, x, outer_.outer_.b, k + x)) {
						break;
					}
				}
				return x;
			}

			internal sealed override int GetLeft(int x) {
				return x;
			}

			internal sealed override int GetRight(int x) {
				return x + 1;
			}

			internal sealed override bool IsBetter(int left, int right) {
				return left > right;
			}

			internal sealed override void AdjustMinMaxK(int k, int x) {
				if (x >= outer_.endA || k + x >= outer_.endB) {
					if (k > outer_.backward.middleK) {
						maxK = k;
					}
					else {
						minK = k;
					}
				}
			}

			internal sealed override bool Meets(int d, int k, int x, long snake) {
				if (k < outer_.backward.beginK || k > outer_.backward.endK) {
					return false;
				}
				// TODO: move out of loop
				if (((d - 1 + k - outer_.backward.middleK) % 2) != 0) {
					return false;
				}
				if (x < outer_.backward.GetX(d - 1, k)) {
					return false;
				}
				MakeEdit(snake, outer_.backward.GetSnake(d - 1, k));
				return true;
			}

			public ForwardEditPaths(MyersDiff<S>.MiddleEdit outer_) : base(outer_) {
				this.outer_ = outer_;
			}

			internal readonly MyersDiff<S>.MiddleEdit outer_;
		}

		internal class BackwardEditPaths : MyersDiff<S>.MiddleEdit.EditPaths {
			internal sealed override int Snake(int k, int x) {
				for (; x > outer_.beginA && k + x > outer_.beginB; x--) {
					if (!outer_.outer_.cmp.Equals(outer_.outer_.a, x - 1, outer_.outer_.b, k + x - 1)) {
						break;
					}
				}
				return x;
			}

			internal sealed override int GetLeft(int x) {
				return x - 1;
			}

			internal sealed override int GetRight(int x) {
				return x;
			}

			internal sealed override bool IsBetter(int left, int right) {
				return left < right;
			}

			internal sealed override void AdjustMinMaxK(int k, int x) {
				if (x <= outer_.beginA || k + x <= outer_.beginB) {
					if (k > outer_.forward.middleK) {
						maxK = k;
					}
					else {
						minK = k;
					}
				}
			}

			internal sealed override bool Meets(int d, int k, int x, long snake) {
				if (k < outer_.forward.beginK || k > outer_.forward.endK) {
					return false;
				}
				// TODO: move out of loop
				if (((d + k - outer_.forward.middleK) % 2) != 0) {
					return false;
				}
				if (x > outer_.forward.GetX(d, k)) {
					return false;
				}
				MakeEdit(outer_.forward.GetSnake(d, k), snake);
				return true;
			}

			public BackwardEditPaths(MyersDiff<S>.MiddleEdit outer_) : base(outer_) {
				this.outer_ = outer_;
			}

			internal readonly MyersDiff<S>.MiddleEdit outer_;
		}

		public MiddleEdit(MyersDiff<S> outer_) {
			this.outer_ = outer_;
			Init_();
		}

		private void Init_() {
			forward = new MyersDiff<S>.MiddleEdit.ForwardEditPaths(this);
			backward = new MyersDiff<S>.MiddleEdit.BackwardEditPaths(this);
		}

		internal readonly MyersDiff<S> outer_;
	}

	private void Init_() {
		middle = new MyersDiff<S>.MiddleEdit(this);
	}
}

public static class MyersDiff {
	internal sealed class LowLevelDiffAlgorithm_1 : LowLevelDiffAlgorithm {
		internal LowLevelDiffAlgorithm_1() {
		}

		public override void DiffNonCommon<S>(EditList edits, HashedSequenceComparator<S> cmp, HashedSequence<S> a, HashedSequence<S> b, Edit region) {
			new MyersDiff<S>(edits, cmp, a, b, region);
		}
	}

	/// <summary>Singleton instance of MyersDiff.</summary>
	[Sharpen.JavaName("INSTANCE")] public static readonly DiffAlgorithm Instance = new LowLevelDiffAlgorithm_1();

	/// <summary>Main method</summary>
	/// <param name="args">two filenames specifying the contents to be diffed</param>
	public static void Main(string[] args) {
		if (args.Length != 2) {
			MyersDiff.Err().Println(JGitText.Get().need2Arguments);
			JavaSystem.Exit(1);
		}
		try {
			RawText a = new RawText(new File(args[0]));
			RawText b = new RawText(new File(args[1]));
			EditList r = MyersDiff.Instance.Diff<RawText>(RawTextComparator.Default, a, b);
			JavaSystem.@out.Println(r.ToString());
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			PrintWriter err = MyersDiff.Err();
			err.Println(e.Message);
			e.PrintStackTrace(err);
		}
	}

	internal static PrintWriter Err() {
		return new PrintWriter(new OutputStreamWriter(JavaSystem.err, StandardCharsets.UTF_8));
	}
}
