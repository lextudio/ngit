/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>Encapsulates the storage for revoked certificate serial numbers.</summary>
internal class SerialRangeSet {
	/// <summary>
	/// A range of certificate serial numbers [from..to], i.e., with both range
	/// limits included.
	/// </summary>
	[Sharpen.JavaName("SerialRange")]
	internal interface ISerialRange {
		long From();

		long To();
	}

	internal sealed class Singleton : SerialRangeSet.ISerialRange {
		internal readonly long from;

		internal Singleton(long from) {
			this.from = from;
		}

		public long To() {
			return from;
		}

		/// <returns>from</returns>
		public long From() {
			return from;
		}

		public override bool Equals(object o) {
			if (!(o is SerialRangeSet.Singleton)) {
				return false;
			}
			SerialRangeSet.Singleton other = (SerialRangeSet.Singleton)o;
			return true && Objects.Equals(from, other.from);
		}

		public override int GetHashCode() {
			return Objects.Hash(from);
		}

		public override string ToString() {
			return "Singleton[" + "from=" + from + "]";
		}
	}

	internal sealed class Range : SerialRangeSet.ISerialRange {
		internal readonly long from;

		internal readonly long to;

		public Range(long from, long to) {
			if (Long.CompareUnsigned(from, to) > 0) {
				throw new System.ArgumentException(SshdText.Get().signKrlEmptyRange);
			}
			this.from = from;
			this.to = to;
		}

		/// <returns>from</returns>
		public long From() {
			return from;
		}

		/// <returns>to</returns>
		public long To() {
			return to;
		}

		public override bool Equals(object o) {
			if (!(o is SerialRangeSet.Range)) {
				return false;
			}
			SerialRangeSet.Range other = (SerialRangeSet.Range)o;
			return true && Objects.Equals(from, other.from) && Objects.Equals(to, other.to);
		}

		public override int GetHashCode() {
			return Objects.Hash(from, to);
		}

		public override string ToString() {
			return "Range[" + "from=" + from + ", to=" + to + "]";
		}
	}

	// We use the same data structure as OpenSSH; basically a TreeSet of mutable
	// SerialRanges. To get "mutability", the set is implemented as a TreeMap
	// with the same elements as keys and values.
	//
	// get(x) will return null if none of the serial numbers in the range x is
	// in the set, and some range (partially) overlapping with x otherwise.
	//
	// containsKey(x) will return true if there is any (partially) overlapping
	// range in the TreeMap.
	private readonly TreeMap<SerialRangeSet.ISerialRange, SerialRangeSet.ISerialRange> ranges = new TreeMap<SerialRangeSet.ISerialRange, SerialRangeSet.ISerialRange>(new ComparatorLambda<SerialRangeSet.ISerialRange>((a0_, a1_) => Compare(a0_, a1_)));

	private static int Compare(SerialRangeSet.ISerialRange a, SerialRangeSet.ISerialRange b) {
		// Return == if they overlap
		if (Long.CompareUnsigned(a.To(), b.From()) >= 0 && Long.CompareUnsigned(a.From(), b.To()) <= 0) {
			return 0;
		}
		return Long.CompareUnsigned(a.From(), b.From());
	}

	internal virtual void Add(long serial) {
		Add(ranges, new SerialRangeSet.Singleton(serial));
	}

	internal virtual void Add(long from, long to) {
		Add(ranges, new SerialRangeSet.Range(from, to));
	}

	internal virtual bool Contains(long serial) {
		return ranges.ContainsKey(new SerialRangeSet.Singleton(serial));
	}

	internal virtual int Size() {
		return ranges.Size();
	}

	internal virtual bool IsEmpty() {
		return ranges.IsEmpty();
	}

	private static void Add(TreeMap<SerialRangeSet.ISerialRange, SerialRangeSet.ISerialRange> ranges, SerialRangeSet.ISerialRange newRange) {
		for (; ; ) {
			SerialRangeSet.ISerialRange existing = ranges.Get(newRange);
			if (existing == null) {
				break;
			}
			if (Long.CompareUnsigned(existing.From(), newRange.From()) <= 0 && Long.CompareUnsigned(existing.To(), newRange.To()) >= 0) {
				// newRange completely contained in existing
				return;
			}
			ranges.Remove(existing);
			long newFrom = newRange.From();
			if (Long.CompareUnsigned(existing.From(), newFrom) < 0) {
				newFrom = existing.From();
			}
			long newTo = newRange.To();
			if (Long.CompareUnsigned(existing.To(), newTo) > 0) {
				newTo = existing.To();
			}
			newRange = new SerialRangeSet.Range(newFrom, newTo);
		}
		// No overlapping range exists: check for coalescing with the
		// previous/next range
		SerialRangeSet.ISerialRange prev = ranges.FloorKey(newRange);
		if (prev != null && newRange.From() - prev.To() == 1) {
			ranges.Remove(prev);
			newRange = new SerialRangeSet.Range(prev.From(), newRange.To());
		}
		SerialRangeSet.ISerialRange next = ranges.CeilingKey(newRange);
		if (next != null && next.From() - newRange.To() == 1) {
			ranges.Remove(next);
			newRange = new SerialRangeSet.Range(newRange.From(), next.To());
		}
		ranges.Put(newRange, newRange);
	}
}
