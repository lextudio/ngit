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
using IPackIndex = NGit.Internal.Storage.File.IPackIndex;
using MutableObjectId = NGit.MutableObjectId;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Helpers for midx iterators</summary>
public sealed class MidxIterators {
	/// <summary>
	/// Wrap a PackIndex iterator so it looks like a midx iterator with a fixed
	/// packId
	/// </summary>
	/// <param name="packName">pack name this iterator is going over</param>
	/// <param name="idx">a PackIndex</param>
	/// <returns>
	/// a midx iterator that returns the objects of the pack index in the
	///         original iterator order
	/// </returns>
	public static IMultiPackIndex.IMidxIterator FromPackIndexIterator(string packName, IPackIndex idx) {
		return new MidxIterators.MidxIteratorOverPackIndex(packName, idx);
	}

	/// <summary>
	/// Wrap a SHA-1 sorted list of <see cref="PackedObjectInfo"/> so it looks like a
	/// midx iterator with a fixed packId.
	/// </summary>
	/// <param name="packName">pack name this iterator is going over</param>
	/// <param name="objects">objects in the pack, sorted in SHA-1 order</param>
	/// <returns>a midx iterator that returns the objects in list order</returns>
	public static IMultiPackIndex.IMidxIterator FromObjectsToPack<T0_>(string packName, List<T0_> objects) where T0_ : PackedObjectInfo {
		return new MidxIterators.MidxIteratorOverObjectsToPack(packName, Collections.ListOf<PackedObjectInfo>(objects));
	}

	/// <summary>Merge results from multiple midx iterators.</summary>
	/// <param name="iterators">midx iterators to combine</param>
	/// <returns>
	/// a unique iterator that returns the union of the iterators in sha1
	///         order. The packIds of the entries are shi
	/// </returns>
	/// <remarks>
	/// <para>
	/// This iterator can return duplicates (in ascending packId order). Wrap
	/// with <see cref="MidxIterators.Dedup"/> to remove duplicates.
	/// </para><para>
	/// This iterator shifts the pack ids in iterator order. If the first
	/// iterator covers 3 packs, packIds of the second iterator are increased by
	/// 3.</para>
	/// </remarks>
	public static IMultiPackIndex.IMidxIterator Join(List<IMultiPackIndex.IMidxIterator> iterators) {
		return new MidxIterators.JoinMidxIterator(iterators);
	}

	/// <summary>Dedup consecutive duplicates from a midx iterator</summary>
	/// <param name="source">
	/// a midx iterator emitting entries in sha1 order. In case of
	///            duplicates, the first one is returned and others skipped.
	/// </param>
	/// <returns>iterator without duplicates.</returns>
	public static IMultiPackIndex.IMidxIterator Dedup(IMultiPackIndex.IMidxIterator source) {
		return new MidxIterators.DedupMidxIterator(source);
	}

	private MidxIterators() {
	}

	/// <summary>Convert a PackIndex iterator into a MidxIterator</summary>
	internal class MidxIteratorOverPackIndex : IMultiPackIndex.IMidxIterator {
		internal readonly List<string> packNames;

		internal readonly IPackIndex idx;

		internal Iterator<IPackIndex.MutableEntry> idxIt;

		internal bool peeked;

		internal readonly IMultiPackIndex.MutableEntry entry = new IMultiPackIndex.MutableEntry();

		internal MidxIteratorOverPackIndex(string packName, IPackIndex idx) {
			this.packNames = List.Of<string>(packName);
			this.idx = idx;
			this.idxIt = idx.Iterator();
		}

		public virtual IMultiPackIndex.MutableEntry Peek() {
			if (peeked) {
				return entry;
			}
			peeked = true;
			ReadNext();
			return entry;
		}

		public virtual List<string> PackNames => packNames;

		public virtual bool HasNext() {
			if (peeked) {
				return true;
			}
			return idxIt.HasNext();
		}

		public virtual IMultiPackIndex.MutableEntry Next() {
			if (peeked) {
				peeked = false;
				return entry;
			}
			ReadNext();
			return entry;
		}

		internal void ReadNext() {
			IPackIndex.MutableEntry idx = idxIt.Next();
			idx.CopyOidTo(entry.oid);
			entry.packOffset.SetValues(0, idx.Offset);
		}

		public virtual void Reset() {
			this.idxIt = idx.Iterator();
			this.entry.Clear();
			peeked = false;
		}
	}

	/// <summary>Convert a SHA-1 sorted list of PackedObjectInfo into a MidxIterator</summary>
	internal class MidxIteratorOverObjectsToPack : IMultiPackIndex.IMidxIterator {
		internal readonly List<string> packNames;

		internal readonly List<PackedObjectInfo> objects;

		internal int position;

		internal readonly IMultiPackIndex.MutableEntry entry = new IMultiPackIndex.MutableEntry();

		internal MidxIteratorOverObjectsToPack(string packName, List<PackedObjectInfo> objects) {
			this.packNames = List.Of<string>(packName);
			this.objects = objects;
		}

		public virtual IMultiPackIndex.MutableEntry Peek() {
			if (position >= objects.Size()) {
				throw new NoSuchElementException();
			}
			FillEntry(objects.Get(position));
			return entry;
		}

		public virtual List<string> PackNames => packNames;

		public virtual bool HasNext() {
			return position < objects.Size();
		}

		public virtual IMultiPackIndex.MutableEntry Next() {
			if (position >= objects.Size()) {
				throw new NoSuchElementException();
			}
			FillEntry(objects.Get(position++));
			return entry;
		}

		internal void FillEntry(PackedObjectInfo obj) {
			entry.oid.FromObjectId(obj);
			entry.packOffset.SetValues(0, obj.Offset);
		}

		public virtual void Reset() {
			position = 0;
			entry.Clear();
		}
	}

	internal class JoinMidxIterator : IMultiPackIndex.IMidxIterator {
		internal readonly List<string> packNames;

		internal readonly List<IMultiPackIndex.IMidxIterator> indexIterators;

		internal readonly int[] packCountAgg;

		internal readonly IMultiPackIndex.MutableEntry local = new IMultiPackIndex.MutableEntry();

		public JoinMidxIterator(List<IMultiPackIndex.IMidxIterator> indexIterators) {
			this.indexIterators = indexIterators;
			packCountAgg = new int[indexIterators.Size()];
			for (int i = 1; i < indexIterators.Size(); i++) {
				packCountAgg[i] = indexIterators.Get(i - 1).PackNames.Size() + packCountAgg[i - 1];
			}
			packNames = indexIterators.Stream().Map<List<string>>(new FunctionLambda<IMultiPackIndex.IMidxIterator, List<string>>((a0_) => a0_.PackNames)).FlatMap<string>(new FunctionLambda<List<string>, Stream<string>>((a0_) => a0_.Stream())).ToList();
		}

		public virtual IMultiPackIndex.MutableEntry Peek() {
			int p = Best();
			IMultiPackIndex.IMidxIterator it = indexIterators.Get(p);
			return ShiftPackId(it.Peek(), packCountAgg[p]);
		}

		public virtual List<string> PackNames => packNames;

		public virtual bool HasNext() {
			return indexIterators.Stream().AnyMatch(new PredicateLambda<IMultiPackIndex.IMidxIterator>((a0_) => a0_.HasNext()));
		}

		public virtual IMultiPackIndex.MutableEntry Next() {
			int p = Best();
			IMultiPackIndex.IMidxIterator it = indexIterators.Get(p);
			return ShiftPackId(it.Next(), packCountAgg[p]);
		}

		internal IMultiPackIndex.MutableEntry ShiftPackId(IMultiPackIndex.MutableEntry entry, int shift) {
			local.Fill(entry, shift);
			return local;
		}

		internal int Best() {
			int winnerPos = -1;
			int winnerPackShift = 0;
			IMultiPackIndex.IMidxIterator winner = null;
			for (int index = 0; index < indexIterators.Size(); index++) {
				IMultiPackIndex.IMidxIterator current = indexIterators.Get(index);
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

		internal static int CompareEntries(IMultiPackIndex.MutableEntry a, int aPackShift, IMultiPackIndex.MutableEntry b, int bPackShift) {
			int cmp = a.oid.CompareTo(b.oid);
			if (cmp != 0) {
				return cmp;
			}
			return Integer.Compare(a.PackId + aPackShift, b.PackId + bPackShift);
		}

		public virtual void Reset() {
			indexIterators.Stream().ForEach(new ConsumerLambda<IMultiPackIndex.IMidxIterator>((a0_) => a0_.Reset()));
			local.Clear();
		}
	}

	internal class DedupMidxIterator : IMultiPackIndex.IMidxIterator {
		internal readonly IMultiPackIndex.IMidxIterator src;

		internal readonly MutableObjectId lastOid = new MutableObjectId();

		internal IMultiPackIndex.MutableEntry next;

		internal readonly IMultiPackIndex.MutableEntry copy = new IMultiPackIndex.MutableEntry();

		/// <summary>
		/// Iterator over sorted by sha1 entries that removes duplicates choosing
		/// the first one found.
		/// </summary>
		/// <param name="src">iterator in sha1 order</param>
		internal DedupMidxIterator(IMultiPackIndex.IMidxIterator src) {
			this.src = src;
			ReadNext();
		}

		public virtual IMultiPackIndex.MutableEntry Peek() {
			return next;
		}

		public virtual List<string> PackNames => src.PackNames;

		public virtual bool HasNext() {
			return next != null;
		}

		public virtual IMultiPackIndex.MutableEntry Next() {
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
