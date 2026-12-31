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

/// <summary>A modified region detected between two versions of roughly the same content.</summary>
/// <remarks>
/// <para>
/// An edit covers the modified region only. It does not cover a common region.
/// </para><para>
/// Regions should be specified using 0 based notation, so add 1 to the start and
/// end marks for line numbers in a file.
/// </para><para>
/// An edit where <c>beginA == endA &amp;&amp; beginB &lt; endB</c> is an insert edit, that
/// is sequence B inserted the elements in region <c>[beginB, endB)</c> at
/// <c>beginA</c>.
/// </para><para>
/// An edit where <c>beginA &lt; endA &amp;&amp; beginB == endB</c> is a delete edit, that
/// is sequence B has removed the elements between <c>[beginA, endA)</c>.
/// </para><para>
/// An edit where <c>beginA &lt; endA &amp;&amp; beginB &lt; endB</c> is a replace edit, that
/// is sequence B has replaced the range of elements between
/// <c>[beginA, endA)</c> with those found in <c>[beginB, endB)</c>.</para>
/// </remarks>
public class Edit {
	/// <summary>Type of edit</summary>
	public class Type : Sharpen.Enum {
		/// <summary>Sequence B has inserted the region.</summary>
		[Sharpen.JavaName("INSERT")] public static readonly Type Insert = (Type)new Type().Init("INSERT", 0);

		/// <summary>Sequence B has removed the region.</summary>
		[Sharpen.JavaName("DELETE")] public static readonly Type Delete = (Type)new Type().Init("DELETE", 1);

		/// <summary>Sequence B has replaced the region with different content.</summary>
		[Sharpen.JavaName("REPLACE")] public static readonly Type Replace = (Type)new Type().Init("REPLACE", 2);

		/// <summary>Sequence A and B have zero length, describing nothing.</summary>
		[Sharpen.JavaName("EMPTY")] public static readonly Type Empty = (Type)new Type().Init("EMPTY", 3);

		private static readonly Type[] values_ = { Insert, Delete, Replace, Empty };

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

	/// <summary>Create a new empty edit.</summary>
	/// <param name="as">beginA: start and end of region in sequence A; 0 based.</param>
	/// <param name="bs">beginB: start and end of region in sequence B; 0 based.</param>
	public Edit(int @as, int bs) : this(@as, @as, bs, bs) {
	}

	/// <summary>Create a new edit.</summary>
	/// <param name="as">beginA: start of region in sequence A; 0 based.</param>
	/// <param name="ae">endA: end of region in sequence A; must be &gt;= as.</param>
	/// <param name="bs">beginB: start of region in sequence B; 0 based.</param>
	/// <param name="be">endB: end of region in sequence B; must be &gt; = bs.</param>
	public Edit(int @as, int ae, int bs, int be) {
		beginA = @as;
		endA = ae;
		beginB = bs;
		endB = be;
	}

	/// <summary>Get type</summary>
	/// <returns>the type of this region</returns>
	public Edit.Type GetType() {
		if (beginA < endA) {
			if (beginB < endB) {
				return Edit.Type.Replace;
			}
			return Edit.Type.Delete;
		}
		if (beginB < endB) {
			return Edit.Type.Insert;
		}
		// beginB == endB)
		return Edit.Type.Empty;
	}

	/// <summary>Whether edit is empty</summary>
	/// <value>
	/// <c>true</c> if the edit is empty (lengths of both a and b is
	///         zero)
	/// </value>
	public bool IsEmpty => beginA == endA && beginB == endB;

	/// <summary>Get start point in sequence A</summary>
	/// <value>start point in sequence A</value>
	public int BeginA => beginA;

	/// <summary>Get end point in sequence A</summary>
	/// <value>end point in sequence A</value>
	public int EndA => endA;

	/// <summary>Get start point in sequence B</summary>
	/// <value>start point in sequence B</value>
	public int BeginB => beginB;

	/// <summary>Get end point in sequence B</summary>
	/// <value>end point in sequence B</value>
	public int EndB => endB;

	/// <summary>Get length of the region in A</summary>
	/// <value>length of the region in A</value>
	public int LengthA => endA - beginA;

	/// <summary>Get length of the region in B</summary>
	/// <value>return length of the region in B</value>
	public int LengthB => endB - beginB;

	/// <summary>Move the edit region by the specified amount.</summary>
	/// <param name="amount">
	/// the region is shifted by this amount, and can be positive or
	///            negative.
	/// </param>
	public void Shift(int amount) {
		beginA += amount;
		endA += amount;
		beginB += amount;
		endB += amount;
	}

	/// <summary>Construct a new edit representing the region before cut.</summary>
	/// <param name="cut">
	/// the cut point. The beginning A and B points are used as the
	///            end points of the returned edit.
	/// </param>
	/// <returns>
	/// an edit representing the slice of <c>this</c> edit that occurs
	///         before <c>cut</c> starts.
	/// </returns>
	public Edit Before(Edit cut) {
		return new Edit(beginA, cut.beginA, beginB, cut.beginB);
	}

	/// <summary>Construct a new edit representing the region after cut.</summary>
	/// <param name="cut">
	/// the cut point. The ending A and B points are used as the
	///            starting points of the returned edit.
	/// </param>
	/// <returns>
	/// an edit representing the slice of <c>this</c> edit that occurs
	///         after <c>cut</c> ends.
	/// </returns>
	public Edit After(Edit cut) {
		return new Edit(cut.endA, endA, cut.endB, endB);
	}

	/// <summary>Increase <see cref="Edit.EndA"/> by 1.</summary>
	public virtual void ExtendA() {
		endA++;
	}

	/// <summary>Increase <see cref="Edit.EndB"/> by 1.</summary>
	public virtual void ExtendB() {
		endB++;
	}

	/// <summary>Swap A and B, so the edit goes the other direction.</summary>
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
