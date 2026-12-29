/*
 * Copyright (C) 2026, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Midx;

using Sharpen;
using MutableObjectId = NGit.MutableObjectId;
using PackIndex = NGit.Internal.Storage.File.PackIndex;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/*
 * Helpers for midx iterators
 */
public sealed class MidxIterators {
	/*
	 * Wrap a PackIndex iterator so it looks like a midx iterator with a fixed
	 * packId
	 *
	 * @param packName
	 *            pack name this iterator is going over
	 * @param idx
	 *            a PackIndex
	 * @return a midx iterator that returns the objects of the pack index in the
	 *         original iterator order
	 */
	public static MultiPackIndex.MidxIterator FromPackIndexIterator(string packName, PackIndex idx) {
		return new MidxIterators.MidxIteratorOverPackIndex(packName, idx);
	}

	/*
	 * Wrap a SHA-1 sorted list of {@link PackedObjectInfo} so it looks like a
	 * midx iterator with a fixed packId.
	 *
	 * @param packName
	 *            pack name this iterator is going over
	 * @param objects
	 *            objects in the pack, sorted in SHA-1 order
	 * @return a midx iterator that returns the objects in list order
	 */
	public static MultiPackIndex.MidxIterator FromObjectsToPack<T0_>(string packName, List<T0_> objects) where T0_ : PackedObjectInfo {
		return new MidxIterators.MidxIteratorOverObjectsToPack(packName, Collections.ListOf<PackedObjectInfo>(objects));
	}

	/*
	 * Merge results from multiple midx iterators.
	 * <p>
	 * This iterator can return duplicates (in ascending packId order). Wrap
	 * with {@link #dedup(MidxIterator)} to remove duplicates.
	 * <p>
	 * This iterator shifts the pack ids in iterator order. If the first
	 * iterator covers 3 packs, packIds of the second iterator are increased by
	 * 3.
	 *
	 * @param iterators
	 *            midx iterators to combine
	 * @return a unique iterator that returns the union of the iterators in sha1
	 *         order. The packIds of the entries are shi
	 */
	public static MultiPackIndex.MidxIterator Join(List<MultiPackIndex.MidxIterator> iterators) {
		return new MidxIterators.JoinMidxIterator(iterators);
	}

	/*
	 * Dedup consecutive duplicates from a midx iterator
	 *
	 * @param source
	 *            a midx iterator emitting entries in sha1 order. In case of
	 *            duplicates, the first one is returned and others skipped.
	 * @return iterator without duplicates.
	 */
	public static MultiPackIndex.MidxIterator Dedup(MultiPackIndex.MidxIterator source) {
		return new MidxIterators.DedupMidxIterator(source);
	}

	private MidxIterators() {
	}

	/*
	 * Convert a PackIndex iterator into a MidxIterator
	 */
	internal class MidxIteratorOverPackIndex : MultiPackIndex.MidxIterator {
		internal readonly List<string> packNames;

		internal readonly PackIndex idx;

		internal Iterator<PackIndex.MutableEntry> idxIt;

		internal bool peeked;

		internal readonly MultiPackIndex.MutableEntry entry = new MultiPackIndex.MutableEntry();

		internal MidxIteratorOverPackIndex(string packName, PackIndex idx) {
			this.packNames = List.Of<string>(packName);
			this.idx = idx;
			this.idxIt = idx.Iterator();
		}

		public virtual MultiPackIndex.MutableEntry Peek() {
			if (peeked) {
				return entry;
			}
			peeked = true;
			ReadNext();
			return entry;
		}

		public virtual List<string> GetPackNames() {
			return packNames;
		}

		public virtual bool HasNext() {
			if (peeked) {
				return true;
			}
			return idxIt.HasNext();
		}

		public virtual MultiPackIndex.MutableEntry Next() {
			if (peeked) {
				peeked = false;
				return entry;
			}
			ReadNext();
			return entry;
		}

		internal void ReadNext() {
			PackIndex.MutableEntry idx = idxIt.Next();
			idx.CopyOidTo(entry.oid);
			entry.packOffset.SetValues(0, idx.GetOffset());
		}

		public virtual void Reset() {
			this.idxIt = idx.Iterator();
			this.entry.Clear();
			peeked = false;
		}
	}

	/*
	 * Convert a SHA-1 sorted list of PackedObjectInfo into a MidxIterator
	 */
	internal class MidxIteratorOverObjectsToPack : MultiPackIndex.MidxIterator {
		internal readonly List<string> packNames;

		internal readonly List<PackedObjectInfo> objects;

		internal int position;

		internal readonly MultiPackIndex.MutableEntry entry = new MultiPackIndex.MutableEntry();

		internal MidxIteratorOverObjectsToPack(string packName, List<PackedObjectInfo> objects) {
			this.packNames = List.Of<string>(packName);
			this.objects = objects;
		}

		public virtual MultiPackIndex.MutableEntry Peek() {
			if (position >= objects.Size()) {
				throw new NoSuchElementException();
			}
			FillEntry(objects.Get(position));
			return entry;
		}

		public virtual List<string> GetPackNames() {
			return packNames;
		}

		public virtual bool HasNext() {
			return position < objects.Size();
		}

		public virtual MultiPackIndex.MutableEntry Next() {
			if (position >= objects.Size()) {
				throw new NoSuchElementException();
			}
			FillEntry(objects.Get(position++));
			return entry;
		}

		internal void FillEntry(PackedObjectInfo obj) {
			entry.oid.FromObjectId(obj);
			entry.packOffset.SetValues(0, obj.GetOffset());
		}

		public virtual void Reset() {
			position = 0;
			entry.Clear();
		}
	}

	internal class JoinMidxIterator : MultiPackIndex.MidxIterator {
		internal readonly List<string> packNames;

		internal readonly List<MultiPackIndex.MidxIterator> indexIterators;

		internal readonly int[] packCountAgg;

		internal readonly MultiPackIndex.MutableEntry local = new MultiPackIndex.MutableEntry();

		public JoinMidxIterator(List<MultiPackIndex.MidxIterator> indexIterators) {
			this.indexIterators = indexIterators;
			packCountAgg = new int[indexIterators.Size()];
			for (int i = 1; i < indexIterators.Size(); i++) {
				packCountAgg[i] = indexIterators.Get(i - 1).GetPackNames().Size() + packCountAgg[i - 1];
			}
			packNames = indexIterators.Stream().Map<List<string>>(new FunctionLambda<MultiPackIndex.MidxIterator, List<string>>((a0_) => a0_.GetPackNames())).FlatMap<string>(new FunctionLambda<List<string>, Stream<string>>((a0_) => a0_.Stream())).ToList();
		}

		public virtual MultiPackIndex.MutableEntry Peek() {
			int p = Best();
			MultiPackIndex.MidxIterator it = indexIterators.Get(p);
			return ShiftPackId(it.Peek(), packCountAgg[p]);
		}

		public virtual List<string> GetPackNames() {
			return packNames;
		}

		public virtual bool HasNext() {
			return indexIterators.Stream().AnyMatch(new PredicateLambda<MultiPackIndex.MidxIterator>((a0_) => a0_.HasNext()));
		}

		public virtual MultiPackIndex.MutableEntry Next() {
			int p = Best();
			MultiPackIndex.MidxIterator it = indexIterators.Get(p);
			return ShiftPackId(it.Next(), packCountAgg[p]);
		}

		internal MultiPackIndex.MutableEntry ShiftPackId(MultiPackIndex.MutableEntry entry, int shift) {
			local.Fill(entry, shift);
			return local;
		}

		internal int Best() {
			int winnerPos = -1;
			int winnerPackShift = 0;
			MultiPackIndex.MidxIterator winner = null;
			for (int index = 0; index < indexIterators.Size(); index++) {
				MultiPackIndex.MidxIterator current = indexIterators.Get(index);
				if (!current.HasNext()) {
					continue;
				}
				if (winner == null || CompareEntries(current.Peek(), packCountAgg[index], winner.Peek(), winnerPackShift) < 0) {
					winner = current;
					winnerPos = index;
					winnerPackShift = packCountAgg[winnerPos];
				}
			}
			if (winner == null) {
				throw new NoSuchElementException();
			}
			return winnerPos;
		}

		internal static int CompareEntries(MultiPackIndex.MutableEntry a, int aPackShift, MultiPackIndex.MutableEntry b, int bPackShift) {
			int cmp = a.oid.CompareTo(b.oid);
			if (cmp != 0) {
				return cmp;
			}
			return Integer.Compare(a.GetPackId() + aPackShift, b.GetPackId() + bPackShift);
		}

		public virtual void Reset() {
			indexIterators.Stream().ForEach(new ConsumerLambda<MultiPackIndex.MidxIterator>((a0_) => a0_.Reset()));
			local.Clear();
		}
	}

	internal class DedupMidxIterator : MultiPackIndex.MidxIterator {
		internal readonly MultiPackIndex.MidxIterator src;

		internal readonly MutableObjectId lastOid = new MutableObjectId();

		internal MultiPackIndex.MutableEntry next;

		internal readonly MultiPackIndex.MutableEntry copy = new MultiPackIndex.MutableEntry();

		/*
		 * Iterator over sorted by sha1 entries that removes duplicates choosing
		 * the first one found.
		 *
		 * @param src
		 *            iterator in sha1 order
		 */
		internal DedupMidxIterator(MultiPackIndex.MidxIterator src) {
			this.src = src;
			ReadNext();
		}

		public virtual MultiPackIndex.MutableEntry Peek() {
			return next;
		}

		public virtual List<string> GetPackNames() {
			return src.GetPackNames();
		}

		public virtual bool HasNext() {
			return next != null;
		}

		public virtual MultiPackIndex.MutableEntry Next() {
			copy.Fill(next, 0);
			ReadNext();
			return copy;
		}

		internal void ReadNext() {
			while (true) {
				if (!src.HasNext()) {
					next = null;
					return;
				}
				next = src.Next();
				if (!lastOid.Equals(next.oid)) {
					lastOid.FromObjectId(next.oid);
					return;
				}
			}
		}

		public virtual void Reset() {
			lastOid.Clear();
			src.Reset();
			ReadNext();
		}
	}
}
