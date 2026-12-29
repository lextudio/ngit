/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Ref = NGit.Ref;
using ReflogEntry = NGit.ReflogEntry;

/*
 * Merges multiple reference tables together.
 * <p>
 * A {@link org.eclipse.jgit.internal.storage.reftable.MergedReftable}
 * merge-joins multiple
 * {@link org.eclipse.jgit.internal.storage.reftable.ReftableReader} on the fly.
 * Tables higher/later in the stack shadow lower/earlier tables, hiding
 * references that been updated/replaced.
 * <p>
 * By default deleted references are skipped and not returned to the caller.
 * {@link #setIncludeDeletes(boolean)} can be used to modify this behavior if
 * the caller needs to preserve deletions during partial compaction.
 * <p>
 * A {@code MergedReftable} is not thread-safe.
 */
public class MergedReftable : Reftable {
	private readonly ReftableReader[] tables;

	/*
	 * Initialize a merged table reader.
	 *
	 * @param tableStack
	 *            stack of tables to read from. The base of the stack is at
	 *            index 0, the most recent should be at the top of the stack at
	 *            {@code tableStack.size() - 1}. The top of the stack (higher
	 *            index) shadows the base of the stack (lower index).
	 */
	public MergedReftable(List<ReftableReader> tableStack) {
		tables = tableStack.ToArray<ReftableReader>(new ReftableReader[0]);
		// Tables must expose deletes to this instance to correctly
		// shadow references from lower tables.
		foreach (ReftableReader t in tables) {
			t.SetIncludeDeletes(true);
		}
	}

	/*
	 * {@inheritDoc}
	 */
	public override long MaxUpdateIndex() {
		if (tables.Length == 0) {
			return 0;
		}
		long maxUpdateIndex = tables[tables.Length - 1].MaxUpdateIndex();
		for (int i = tables.Length - 2; i >= 0; i--) {
			if (maxUpdateIndex < tables[i].MaxUpdateIndex()) {
				maxUpdateIndex = tables[i].MaxUpdateIndex();
			}
		}
		return maxUpdateIndex;
	}

	/*
	 * {@inheritDoc}
	 */
	public override long MinUpdateIndex() {
		if (tables.Length == 0) {
			return 0;
		}
		long minUpdateIndex = tables[0].MinUpdateIndex();
		for (int i = 1; i < tables.Length; i++) {
			if (tables[i].MinUpdateIndex() < minUpdateIndex) {
				minUpdateIndex = tables[i].MinUpdateIndex();
			}
		}
		return minUpdateIndex;
	}

	public override bool HasObjectMap() {
		bool has = true;
		for (int i = 0; has && i < tables.Length; i++) {
			has = has && tables[i].HasObjectMap();
		}
		return has;
	}

	public override RefCursor AllRefs() {
		MergedReftable.MergedRefCursor m = new MergedReftable.MergedRefCursor(this);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.RefQueueEntry(tables[i].AllRefs(), i));
		}
		return m;
	}

	public override RefCursor SeekRef(string name) {
		MergedReftable.MergedRefCursor m = new MergedReftable.MergedRefCursor(this);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.RefQueueEntry(tables[i].SeekRef(name), i));
		}
		return m;
	}

	public override RefCursor SeekRefsWithPrefix(string prefix) {
		MergedReftable.MergedRefCursor m = new MergedReftable.MergedRefCursor(this);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.RefQueueEntry(tables[i].SeekRefsWithPrefix(prefix), i));
		}
		return m;
	}

	public override RefCursor ByObjectId(AnyObjectId name) {
		MergedReftable.MergedRefCursor m = new MergedReftable.FilteringMergedRefCursor(this, name);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.RefQueueEntry(tables[i].ByObjectId(name), i));
		}
		return m;
	}

	public override LogCursor AllLogs() {
		MergedReftable.MergedLogCursor m = new MergedReftable.MergedLogCursor(this);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.LogQueueEntry(tables[i].AllLogs(), i));
		}
		return m;
	}

	public override LogCursor SeekLog(string refName, long updateIdx) {
		MergedReftable.MergedLogCursor m = new MergedReftable.MergedLogCursor(this);
		for (int i = 0; i < tables.Length; i++) {
			m.Add(new MergedReftable.LogQueueEntry(tables[i].SeekLog(refName, updateIdx), i));
		}
		return m;
	}

	internal virtual int QueueSize() {
		return JavaMath.Max(1, tables.Length);
	}

	internal class MergedRefCursor : RefCursor {
		internal readonly PriorityQueue<MergedReftable.RefQueueEntry> queue;

		internal MergedReftable.RefQueueEntry head;

		internal Ref @ref;

		internal MergedRefCursor(MergedReftable outer_) {
			this.outer_ = outer_;
			queue = new PriorityQueue<MergedReftable.RefQueueEntry>(outer_.QueueSize(), new ComparatorLambda<MergedReftable.RefQueueEntry>((a0_, a1_) => MergedReftable.RefQueueEntry.Compare(a0_, a1_)));
		}

		internal virtual void Add(MergedReftable.RefQueueEntry t) {
			// Common case is many iterations over the same RefQueueEntry
			// for the bottom of the stack (scanning all refs). Its almost
			// always less than the top of the queue. Avoid the queue's
			// O(log N) insertion and removal costs for this common case.
			if (!t.rc.Next()) {
				t.rc.Close();
			}
			else if (head == null) {
				MergedReftable.RefQueueEntry p = queue.Peek();
				if (p == null || MergedReftable.RefQueueEntry.Compare(t, p) < 0) {
					head = t;
				}
				else {
					head = queue.Poll();
					queue.Add(t);
				}
			}
			else if (MergedReftable.RefQueueEntry.Compare(t, head) > 0) {
				queue.Add(t);
			}
			else {
				queue.Add(head);
				head = t;
			}
		}

		public override bool Next() {
			for (; ; ) {
				MergedReftable.RefQueueEntry t = Poll();
				if (t == null) {
					return false;
				}
				@ref = t.rc.GetRef();
				bool include = outer_.includeDeletes || !t.rc.WasDeleted();
				Add(t);
				SkipShadowedRefs(@ref.GetName());
				if (include) {
					return true;
				}
			}
		}

		public override void SeekPastPrefix(string prefixName) {
			List<MergedReftable.RefQueueEntry> entriesToAdd = new ArrayList<MergedReftable.RefQueueEntry>();
			entriesToAdd.AddAll(queue);
			if (head != null) {
				entriesToAdd.Add(head);
			}
			head = null;
			queue.Clear();
			foreach (MergedReftable.RefQueueEntry entry in entriesToAdd) {
				entry.rc.SeekPastPrefix(prefixName);
				Add(entry);
			}
		}

		internal MergedReftable.RefQueueEntry Poll() {
			MergedReftable.RefQueueEntry e = head;
			if (e != null) {
				head = null;
				return e;
			}
			return queue.Poll();
		}

		internal void SkipShadowedRefs(string name) {
			for (; ; ) {
				MergedReftable.RefQueueEntry t = head != null ? head : queue.Peek();
				if (t != null && name.Equals(t.Name())) {
					Add(Poll());
				}
				else {
					break;
				}
			}
		}

		public override Ref GetRef() {
			return @ref;
		}

		public override void Close() {
			if (head != null) {
				head.rc.Close();
				head = null;
			}
			while (!queue.IsEmpty()) {
				queue.Remove().rc.Close();
			}
		}

		internal readonly MergedReftable outer_;
	}

	internal class FilteringMergedRefCursor : MergedReftable.MergedRefCursor {
		internal readonly AnyObjectId filterId;

		internal Ref filteredRef;

		internal FilteringMergedRefCursor(MergedReftable outer_, AnyObjectId id) : base(outer_) {
			this.outer_ = outer_;
			filterId = id;
			filteredRef = null;
		}

		public override Ref GetRef() {
			return filteredRef;
		}

		public override bool Next() {
			for (; ; ) {
				bool ok = base.Next();
				if (!ok) {
					return false;
				}
				string name = base.GetRef().GetName();
				using (RefCursor c = outer_.SeekRef(name))
				{
					if (c.Next()) {
						if (filterId.Equals(c.GetRef().GetObjectId())) {
							filteredRef = c.GetRef();
							return true;
						}
					}
				}
			}
		}

		internal readonly MergedReftable outer_;
	}

	internal class RefQueueEntry {
		internal static int Compare(MergedReftable.RefQueueEntry a, MergedReftable.RefQueueEntry b) {
			int cmp = a.Name().CompareToOrdinal(b.Name());
			if (cmp == 0) {
				// higher updateIndex shadows lower updateIndex.
				cmp = Long.Signum(b.UpdateIndex() - a.UpdateIndex());
			}
			if (cmp == 0) {
				// higher index shadows lower index, so higher index first.
				cmp = b.stackIdx - a.stackIdx;
			}
			return cmp;
		}

		internal readonly RefCursor rc;

		internal readonly int stackIdx;

		internal RefQueueEntry(RefCursor rc, int stackIdx) {
			this.rc = rc;
			this.stackIdx = stackIdx;
		}

		internal virtual string Name() {
			return rc.GetRef().GetName();
		}

		internal virtual long UpdateIndex() {
			return rc.GetRef().GetUpdateIndex();
		}
	}

	internal class MergedLogCursor : LogCursor {
		internal readonly PriorityQueue<MergedReftable.LogQueueEntry> queue;

		internal string refName;

		internal long updateIndex;

		internal ReflogEntry entry;

		internal MergedLogCursor(MergedReftable outer_) {
			this.outer_ = outer_;
			queue = new PriorityQueue<MergedReftable.LogQueueEntry>(outer_.QueueSize(), new ComparatorLambda<MergedReftable.LogQueueEntry>((a0_, a1_) => MergedReftable.LogQueueEntry.Compare(a0_, a1_)));
		}

		internal virtual void Add(MergedReftable.LogQueueEntry t) {
			if (t.lc.Next()) {
				queue.Add(t);
			}
			else {
				t.lc.Close();
			}
		}

		public override bool Next() {
			for (; ; ) {
				MergedReftable.LogQueueEntry t = queue.Poll();
				if (t == null) {
					return false;
				}
				refName = t.lc.GetRefName();
				updateIndex = t.lc.GetUpdateIndex();
				entry = t.lc.GetReflogEntry();
				bool include = outer_.includeDeletes || entry != null;
				SkipShadowed(refName, updateIndex);
				Add(t);
				if (include) {
					return true;
				}
			}
		}

		internal void SkipShadowed(string name, long index) {
			for (; ; ) {
				MergedReftable.LogQueueEntry t = queue.Peek();
				if (t != null && name.Equals(t.Name()) && index == t.Index()) {
					Add(queue.Remove());
				}
				else {
					break;
				}
			}
		}

		public override string GetRefName() {
			return refName;
		}

		public override long GetUpdateIndex() {
			return updateIndex;
		}

		public override ReflogEntry GetReflogEntry() {
			return entry;
		}

		public override void Close() {
			while (!queue.IsEmpty()) {
				queue.Remove().lc.Close();
			}
		}

		internal readonly MergedReftable outer_;
	}

	internal class LogQueueEntry {
		internal static int Compare(MergedReftable.LogQueueEntry a, MergedReftable.LogQueueEntry b) {
			int cmp = a.Name().CompareToOrdinal(b.Name());
			if (cmp == 0) {
				// higher update index sorts first.
				cmp = Long.Signum(b.Index() - a.Index());
			}
			if (cmp == 0) {
				// higher index comes first.
				cmp = b.stackIdx - a.stackIdx;
			}
			return cmp;
		}

		internal readonly LogCursor lc;

		internal readonly int stackIdx;

		internal LogQueueEntry(LogCursor lc, int stackIdx) {
			this.lc = lc;
			this.stackIdx = stackIdx;
		}

		internal virtual string Name() {
			return lc.GetRefName();
		}

		internal virtual long Index() {
			return lc.GetUpdateIndex();
		}
	}
}
