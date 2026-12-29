/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;

public abstract class AbstractRevQueue : Generator {
	internal static readonly AbstractRevQueue EMPTY_QUEUE = new AbstractRevQueue.AlwaysEmptyQueue();

	/* Current output flags set for this generator instance. */
	internal int outputType;

	internal AbstractRevQueue(bool firstParent) : base(firstParent) {
	}

	/*
	 * Add a commit to the queue.
	 * <p>
	 * This method always adds the commit, even if it is already in the queue or
	 * previously was in the queue but has already been removed. To control
	 * queue admission use {@link #add(RevCommit, RevFlag)}.
	 *
	 * @param c
	 *            commit to add.
	 */
	public abstract void Add(RevCommit c);

	/*
	 * Add a commit if it does not have a flag set yet, then set the flag.
	 * <p>
	 * This method permits the application to test if the commit has the given
	 * flag; if it does not already have the flag than the commit is added to
	 * the queue and the flag is set. This later will prevent the commit from
	 * being added twice.
	 *
	 * @param c
	 *            commit to add.
	 * @param queueControl
	 *            flag that controls admission to the queue.
	 */
	public void Add(RevCommit c, RevFlag queueControl) {
		if (!c.Has(queueControl)) {
			c.Add(queueControl);
			Add(c);
		}
	}

	/*
	 * Add a commit's parents if one does not have a flag set yet.
	 * <p>
	 * This method permits the application to test if the commit has the given
	 * flag; if it does not already have the flag than the commit is added to
	 * the queue and the flag is set. This later will prevent the commit from
	 * being added twice.
	 *
	 * @param c
	 *            commit whose parents should be added.
	 * @param queueControl
	 *            flag that controls admission to the queue.
	 */
	public void AddParents(RevCommit c, RevFlag queueControl) {
		RevCommit[] pList = c.GetParents();
		if (pList == null) {
			return;
		}
		for (int i = 0; i < pList.Length; i++) {
			if (firstParent && i > 0) {
				break;
			}
			Add(pList[i], queueControl);
		}
	}

	/*
	 * Remove the first commit from the queue.
	 */
	public abstract override RevCommit Next();

	/*
	 * Remove all entries from this queue.
	 */
	public abstract void Clear();

	internal abstract bool EverbodyHasFlag(int f);

	internal abstract bool AnybodyHasFlag(int f);

	internal override int OutputType() {
		return outputType;
	}

	/*
	 * Describe this queue
	 *
	 * @param s
	 *            a StringBuilder
	 * @param c
	 *            a {@link org.eclipse.jgit.revwalk.RevCommit}
	 */
	protected internal static void Describe(StringBuilder s, RevCommit c) {
		s.Append(c.ToString());
		s.Append('\n');
	}

	internal class AlwaysEmptyQueue : AbstractRevQueue {
		internal AlwaysEmptyQueue() : base(false) {
		}

		public override void Add(RevCommit c) {
			throw new System.NotSupportedException();
		}

		public override RevCommit Next() {
			return null;
		}

		internal override bool AnybodyHasFlag(int f) {
			return false;
		}

		internal override bool EverbodyHasFlag(int f) {
			return true;
		}

		public override void Clear() {
			// Nothing to clear, we have no state.
		}
	}
}
