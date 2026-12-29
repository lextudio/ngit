/*
 * Copyright (C) 2023, GerritForge Ltd
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/*
 * A queue of commits sorted by commit time order using a Java PriorityQueue.
 * For the commits with the same commit time insertion order will be preserved.
 */
internal class DateRevPriorityQueue : DateRevQueue {
	private PriorityQueue<DateRevPriorityQueue.RevCommitEntry> queue;

	private readonly AtomicInteger sequence = new AtomicInteger(1);

	/*
	 * Create an empty queue of commits sorted by commit time order.
	 */
	public DateRevPriorityQueue() : this(false) {
	}

	/*
	 * Create an empty queue of commits sorted by commit time order.
	 *
	 * @param firstParent
	 *            treat first element as a parent
	 */
	internal DateRevPriorityQueue(bool firstParent) : base(firstParent) {
		InitPriorityQueue();
	}

	internal DateRevPriorityQueue(Generator s) : this(s.firstParent) {
		for (; ; ) {
			RevCommit c = s.Next();
			if (c == null) {
				break;
			}
			Add(c);
		}
	}

	private void InitPriorityQueue() {
		sequence.Set(1);
		queue = new PriorityQueue<DateRevPriorityQueue.RevCommitEntry>(Comparator.ComparingInt<DateRevPriorityQueue.RevCommitEntry>(new ToIntFunctionLambda<DateRevPriorityQueue.RevCommitEntry>((ent) => ent.GetEntry().GetCommitTime())).Reversed().ThenComparingInt(new ToIntFunctionLambda<DateRevPriorityQueue.RevCommitEntry>((a0_) => a0_.GetInsertSequenceNumber())));
	}

	public override void Add(RevCommit c) {
		// PriorityQueue does not accept null values. To keep the same behaviour
		// do the same check and throw the same exception before creating entry
		if (c == null) {
			throw new System.NullReferenceException(JGitText.Get().nullRevCommit);
		}
		queue.Add(new DateRevPriorityQueue.RevCommitEntry(sequence.GetAndIncrement(), c));
	}

	public override RevCommit Next() {
		DateRevPriorityQueue.RevCommitEntry entry = queue.Poll();
		return entry == null ? null : entry.GetEntry();
	}

	/*
	 * Peek at the next commit, without removing it.
	 *
	 * @return the next available commit; null if there are no commits left.
	 */
	public override RevCommit Peek() {
		DateRevPriorityQueue.RevCommitEntry entry = queue.Peek();
		return entry == null ? null : entry.GetEntry();
	}

	/*
	 * {@inheritDoc}
	 */
	public override void Clear() {
		sequence.Set(1);
		queue.Clear();
	}

	internal override bool EverbodyHasFlag(int f) {
		return ((Collection<DateRevPriorityQueue.RevCommitEntry>)queue).Stream().Map<RevCommit>(new FunctionLambda<DateRevPriorityQueue.RevCommitEntry, RevCommit>((a0_) => a0_.GetEntry())).NoneMatch(new PredicateLambda<RevCommit>((c) => (c.flags & f) == 0));
	}

	internal override bool AnybodyHasFlag(int f) {
		return ((Collection<DateRevPriorityQueue.RevCommitEntry>)queue).Stream().Map<RevCommit>(new FunctionLambda<DateRevPriorityQueue.RevCommitEntry, RevCommit>((a0_) => a0_.GetEntry())).AnyMatch(new PredicateLambda<RevCommit>((c) => (c.flags & f) != 0));
	}

	internal override int OutputType() {
		return outputType | Generator.SORT_COMMIT_TIME_DESC;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		foreach (DateRevPriorityQueue.RevCommitEntry e in queue) {
			AbstractRevQueue.Describe(s, e.GetEntry());
		}
		return s.ToString();
	}

	internal class RevCommitEntry {
		internal readonly int insertSequenceNumber;

		internal readonly RevCommit entry;

		public RevCommitEntry(int insertSequenceNumber, RevCommit entry) {
			this.insertSequenceNumber = insertSequenceNumber;
			this.entry = entry;
		}

		public virtual int GetInsertSequenceNumber() {
			return insertSequenceNumber;
		}

		public virtual RevCommit GetEntry() {
			return entry;
		}
	}
}
