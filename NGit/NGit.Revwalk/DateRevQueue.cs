/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>,
 * Copyright (C) 2013, Gustaf Lundh <gustaf.lundh@sonymobile.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

/// <summary>A queue of commits sorted by commit time order.</summary>
public class DateRevQueue : AbstractRevQueue {
	[Sharpen.JavaName("REBUILD_INDEX_COUNT")] private const int RebuildIndexCount = 1000;

	private DateRevQueue.Entry head;

	private DateRevQueue.Entry free;

	private int inQueue;

	private int sinceLastIndex;

	private DateRevQueue.Entry[] index;

	private int first;

	private int last = -1;

	/// <summary>Create an empty DateRevQueue.</summary>
	public DateRevQueue() : base(false) {
	}

	/// <summary>Create an empty DateRevQueue.</summary>
	/// <param name="firstParent">treat first element as a parent</param>
	internal DateRevQueue(bool firstParent) : base(firstParent) {
	}

	internal DateRevQueue(Generator s) : base(s.firstParent) {
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			Add(c);
		}
	}

	public override void Add(RevCommit c) {
		sinceLastIndex++;
		if (++inQueue > RebuildIndexCount && sinceLastIndex > RebuildIndexCount) {
			BuildIndex();
		}
		DateRevQueue.Entry q = head;
		long when = c.commitTime;
		if (first <= last && index[first].commit.commitTime > when) {
			int low = first;
			int high = last;
			while (low <= high) {
				int mid = (low + high) >>> 1;
				int t = index[mid].commit.commitTime;
				if (t < when) {
					high = mid - 1;
				}
				else if (t > when) {
					low = mid + 1;
				}
				else {
					low = mid - 1;
					break;
				}
			}
			low = JavaMath.Min(low, high);
			while (low > first && when == index[low].commit.commitTime) {
				--low;
			}
			q = index[low];
		}
		DateRevQueue.Entry n = NewEntry(c);
		if (q == null || (q == head && when > q.commit.commitTime)) {
			n.next = q;
			head = n;
		}
		else {
			DateRevQueue.Entry p = q.next;
			while (p != null && p.commit.commitTime >= when) {
				q = p;
				p = q.next;
			}
			n.next = q.next;
			q.next = n;
		}
	}

	public override RevCommit Next() {
		DateRevQueue.Entry q = head;
		if (q == null) {
			return null;
		}
		if (index != null && q == index[first]) {
			index[first++] = null;
		}
		inQueue--;
		head = q.next;
		FreeEntry(q);
		return q.commit;
	}

	private void BuildIndex() {
		sinceLastIndex = 0;
		first = 0;
		index = new DateRevQueue.Entry[inQueue / 100 + 1];
		int qi = 0;
		int ii = 0;
		for (DateRevQueue.Entry q = head; q != null; q = q.next) {
			if (++qi % 100 == 0) {
				index[ii++] = q;
			}
		}
		last = ii - 1;
	}

	/// <summary>Peek at the next commit, without removing it.</summary>
	/// <returns>the next available commit; null if there are no commits left.</returns>
	public virtual RevCommit Peek() {
		return head != null ? head.commit : null;
	}

	public override void Clear() {
		head = null;
		free = null;
		index = null;
		inQueue = 0;
		sinceLastIndex = 0;
		last = -1;
	}

	internal override bool EverbodyHasFlag(int f) {
		for (DateRevQueue.Entry q = head; q != null; q = q.next) {
			if ((q.commit.flags & f) == 0) {
				return false;
			}
		}
		return true;
	}

	internal override bool AnybodyHasFlag(int f) {
		for (DateRevQueue.Entry q = head; q != null; q = q.next) {
			if ((q.commit.flags & f) != 0) {
				return true;
			}
		}
		return false;
	}

	internal override int OutputType() {
		return outputType | Generator.SortCommitTimeDesc;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		for (DateRevQueue.Entry q = head; q != null; q = q.next) {
			AbstractRevQueue.Describe(s, q.commit);
		}
		return s.ToString();
	}

	private DateRevQueue.Entry NewEntry(RevCommit c) {
		DateRevQueue.Entry r = free;
		if (r == null) {
			r = new DateRevQueue.Entry();
		}
		else {
			free = r.next;
		}
		r.commit = c;
		return r;
	}

	private void FreeEntry(DateRevQueue.Entry e) {
		e.next = free;
		free = e;
	}

	internal class Entry {
		internal DateRevQueue.Entry next;

		internal RevCommit commit;
	}
}
