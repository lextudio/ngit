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
	[Sharpen.JavaName("EMPTY_QUEUE")] internal static readonly AbstractRevQueue EmptyQueue = new AbstractRevQueue.AlwaysEmptyQueue();

	/// <summary>Current output flags set for this generator instance.</summary>
	internal int outputType;

	internal AbstractRevQueue(bool firstParent) : base(firstParent) {
	}

	/// <summary>Add a commit to the queue.</summary>
	/// <param name="c">commit to add.</param>
	/// <remarks>
	/// This method always adds the commit, even if it is already in the queue or
	/// previously was in the queue but has already been removed. To control
	/// queue admission use <see cref="AbstractRevQueue.Add"/>.
	/// </remarks>
	public abstract void Add(RevCommit c);

	/// <summary>Add a commit if it does not have a flag set yet, then set the flag.</summary>
	/// <param name="c">commit to add.</param>
	/// <param name="queueControl">flag that controls admission to the queue.</param>
	/// <remarks>
	/// This method permits the application to test if the commit has the given
	/// flag; if it does not already have the flag than the commit is added to
	/// the queue and the flag is set. This later will prevent the commit from
	/// being added twice.
	/// </remarks>
	public void Add(RevCommit c, RevFlag queueControl) {
		if (!c.Has(queueControl)) {
			c.Add(queueControl);
			Add(c);
		}
	}

	/// <summary>Add a commit's parents if one does not have a flag set yet.</summary>
	/// <param name="c">commit whose parents should be added.</param>
	/// <param name="queueControl">flag that controls admission to the queue.</param>
	/// <remarks>
	/// This method permits the application to test if the commit has the given
	/// flag; if it does not already have the flag than the commit is added to
	/// the queue and the flag is set. This later will prevent the commit from
	/// being added twice.
	/// </remarks>
	public void AddParents(RevCommit c, RevFlag queueControl) {
		RevCommit[] pList = c.Parents;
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

	/// <summary>Remove the first commit from the queue.</summary>
	public abstract override RevCommit Next();

	/// <summary>Remove all entries from this queue.</summary>
	public abstract void Clear();

	internal abstract bool EverbodyHasFlag(int f);

	internal abstract bool AnybodyHasFlag(int f);

	internal override int OutputType() {
		return outputType;
	}

	/// <summary>Describe this queue</summary>
	/// <param name="s">a StringBuilder</param>
	/// <param name="c">a <see cref="RevCommit"/></param>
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
