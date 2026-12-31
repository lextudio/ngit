/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;

/// <summary>Region of the result that still needs to be computed.</summary>
/// <remarks>
/// Regions are held in a singly-linked-list by <see cref="Candidate"/> using the
/// <c>Candidate.regionList</c> field. The list is kept in sorted order by
/// <c>resultStart</c>.
/// </remarks>
internal class Region {
	/// <summary>Next entry in the region linked list.</summary>
	internal Region next;

	/// <summary>First position of this region in the result file blame is computing.</summary>
	internal int resultStart;

	/// <summary>First position in the <see cref="Candidate"/> that owns this Region.</summary>
	internal int sourceStart;

	/// <summary>Length of the region, always &gt;= 1.</summary>
	internal int length;

	internal Region(int rs, int ss, int len) {
		resultStart = rs;
		sourceStart = ss;
		length = len;
	}

	/// <summary>Copy the entire result region, but at a new source position.</summary>
	/// <param name="newSource">the new source position.</param>
	/// <returns>the same result region, but offset for a new source.</returns>
	internal virtual Region Copy(int newSource) {
		return new Region(resultStart, newSource, length);
	}

	/// <summary>Split the region, assigning a new source position to the first half.</summary>
	/// <param name="newSource">the new source position.</param>
	/// <param name="newLen">length of the new region.</param>
	/// <returns>the first half of the region, at the new source.</returns>
	internal virtual Region SplitFirst(int newSource, int newLen) {
		return new Region(resultStart, newSource, newLen);
	}

	/// <summary>Edit this region to remove the first <c>d</c> elements.</summary>
	/// <param name="d">number of elements to remove from the start of this region.</param>
	internal virtual void SlideAndShrink(int d) {
		resultStart += d;
		sourceStart += d;
		length -= d;
	}

	internal virtual Region DeepCopy() {
		Region head = new Region(resultStart, sourceStart, length);
		Region tail = head;
		for (Region n = next; n != null; n = n.next) {
			Region q = new Region(n.resultStart, n.sourceStart, n.length);
			tail.next = q;
			tail = q;
		}
		return head;
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		Region r = this;
		do {
			if (r != this) {
				buf.Append(',');
			}
			buf.Append(r.resultStart);
			buf.Append('-');
			buf.Append(r.resultStart + r.length);
			r = r.next;
		} while (r != null);
		return buf.ToString();
	}
}
