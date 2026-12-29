/*
 * Copyright (C) 2008-2009, Johannes E. Schindelin <johannes.schindelin@gmx.de> and others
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
 * A modified region detected between two versions of roughly the same content.
 * <p>
 * An edit covers the modified region only. It does not cover a common region.
 * <p>
 * Regions should be specified using 0 based notation, so add 1 to the start and
 * end marks for line numbers in a file.
 * <p>
 * An edit where {@code beginA == endA && beginB < endB} is an insert edit, that
 * is sequence B inserted the elements in region <code>[beginB, endB)</code> at
 * <code>beginA</code>.
 * <p>
 * An edit where {@code beginA < endA && beginB == endB} is a delete edit, that
 * is sequence B has removed the elements between <code>[beginA, endA)</code>.
 * <p>
 * An edit where {@code beginA < endA && beginB < endB} is a replace edit, that
 * is sequence B has replaced the range of elements between
 * <code>[beginA, endA)</code> with those found in <code>[beginB, endB)</code>.
 */
public class Edit {
	/* Type of edit */
	public class Type : Sharpen.Enum {
		/* Sequence B has inserted the region. */
		public static readonly Type INSERT = (Type)new Type().Init("INSERT", 0);

		/* Sequence B has removed the region. */
		public static readonly Type DELETE = (Type)new Type().Init("DELETE", 1);

		/* Sequence B has replaced the region with different content. */
		public static readonly Type REPLACE = (Type)new Type().Init("REPLACE", 2);

		/* Sequence A and B have zero length, describing nothing. */
		public static readonly Type EMPTY = (Type)new Type().Init("EMPTY", 3);

		private static readonly Type[] values_ = { INSERT, DELETE, REPLACE, EMPTY };

		public static Type[] Values() {
			return (Type[])values_.Clone();
		}

		public static Type ValueOf(string name) {
			return (Type)Sharpen.Enum.ValueOf(typeof(Type), name);
		}
	}

	internal int beginA;

	internal int endA;

	internal int beginB;

	internal int endB;

	/*
	 * Create a new empty edit.
	 *
	 * @param as
	 *            beginA: start and end of region in sequence A; 0 based.
	 * @param bs
	 *            beginB: start and end of region in sequence B; 0 based.
	 */
	public Edit(int @as, int bs) : this(@as, @as, bs, bs) {
	}

	/*
	 * Create a new edit.
	 *
	 * @param as
	 *            beginA: start of region in sequence A; 0 based.
	 * @param ae
	 *            endA: end of region in sequence A; must be &gt;= as.
	 * @param bs
	 *            beginB: start of region in sequence B; 0 based.
	 * @param be
	 *            endB: end of region in sequence B; must be &gt; = bs.
	 */
	public Edit(int @as, int ae, int bs, int be) {
		beginA = @as;
		endA = ae;
		beginB = bs;
		endB = be;
	}

	/*
	 * Get type
	 *
	 * @return the type of this region
	 */
	public Edit.Type GetType() {
		if (beginA < endA) {
			if (beginB < endB) {
				return Edit.Type.REPLACE;
			}
			return Edit.Type.DELETE;
		}
		if (beginB < endB) {
			return Edit.Type.INSERT;
		}
		// beginB == endB)
		return Edit.Type.EMPTY;
	}

	/*
	 * Whether edit is empty
	 *
	 * @return {@code true} if the edit is empty (lengths of both a and b is
	 *         zero)
	 */
	public bool IsEmpty() {
		return beginA == endA && beginB == endB;
	}

	/*
	 * Get start point in sequence A
	 *
	 * @return start point in sequence A
	 */
	public int GetBeginA() {
		return beginA;
	}

	/*
	 * Get end point in sequence A
	 *
	 * @return end point in sequence A
	 */
	public int GetEndA() {
		return endA;
	}

	/*
	 * Get start point in sequence B
	 *
	 * @return start point in sequence B
	 */
	public int GetBeginB() {
		return beginB;
	}

	/*
	 * Get end point in sequence B
	 *
	 * @return end point in sequence B
	 */
	public int GetEndB() {
		return endB;
	}

	/*
	 * Get length of the region in A
	 *
	 * @return length of the region in A
	 */
	public int GetLengthA() {
		return endA - beginA;
	}

	/*
	 * Get length of the region in B
	 *
	 * @return return length of the region in B
	 */
	public int GetLengthB() {
		return endB - beginB;
	}

	/*
	 * Move the edit region by the specified amount.
	 *
	 * @param amount
	 *            the region is shifted by this amount, and can be positive or
	 *            negative.
	 * @since 4.8
	 */
	public void Shift(int amount) {
		beginA += amount;
		endA += amount;
		beginB += amount;
		endB += amount;
	}

	/*
	 * Construct a new edit representing the region before cut.
	 *
	 * @param cut
	 *            the cut point. The beginning A and B points are used as the
	 *            end points of the returned edit.
	 * @return an edit representing the slice of {@code this} edit that occurs
	 *         before {@code cut} starts.
	 */
	public Edit Before(Edit cut) {
		return new Edit(beginA, cut.beginA, beginB, cut.beginB);
	}

	/*
	 * Construct a new edit representing the region after cut.
	 *
	 * @param cut
	 *            the cut point. The ending A and B points are used as the
	 *            starting points of the returned edit.
	 * @return an edit representing the slice of {@code this} edit that occurs
	 *         after {@code cut} ends.
	 */
	public Edit After(Edit cut) {
		return new Edit(cut.endA, endA, cut.endB, endB);
	}

	/*
	 * Increase {@link #getEndA()} by 1.
	 */
	public virtual void ExtendA() {
		endA++;
	}

	/*
	 * Increase {@link #getEndB()} by 1.
	 */
	public virtual void ExtendB() {
		endB++;
	}

	/*
	 * Swap A and B, so the edit goes the other direction.
	 */
	public virtual void Swap() {
		int sBegin = beginA;
		int sEnd = endA;
		beginA = beginB;
		endA = endB;
		beginB = sBegin;
		endB = sEnd;
	}

	public override int GetHashCode() {
		return beginA ^ endA;
	}

	public override bool Equals(object o) {
		if (o is Edit) {
			Edit e = (Edit)o;
			return this.beginA == e.beginA && this.endA == e.endA && this.beginB == e.beginB && this.endB == e.endB;
		}
		return false;
	}

	public override string ToString() {
		Edit.Type t = GetType();
		return t + "(" + beginA + "-" + endA + "," + beginB + "-" + endB + ")";
	}
}
