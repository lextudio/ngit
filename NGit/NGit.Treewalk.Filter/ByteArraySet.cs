/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2013, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>
/// Specialized set for byte arrays, interpreted as strings for use in
/// <see cref="PathFilterGroup.Group"/>. Most methods assume the hash is already know
/// and therefore requires the caller to supply it beforehand. The implementation
/// is a loose derivative of ObjectIdSubclassMap.
/// </summary>
/// <remarks>
/// <para>
/// The class is only intended for use by PathFilterGroup.
/// </para><para>
/// The arrays stored may not be changed after adding.</para>
/// </remarks>
internal class ByteArraySet {
	private int size;

	private int grow;

	private int mask;

	private byte[][] table;

	/// <summary>Create an empty set.</summary>
	/// <param name="capacity">initial capacity of the set</param>
	internal ByteArraySet(int capacity) {
		InitTable(1 << Integer.HighestOneBit((capacity * 2) - 1));
	}

	private byte[] Get(byte[] toFind, int length, int hash) {
		int msk = mask;
		int i = hash & msk;
		byte[][] tbl = table;
		byte[] obj;
		while ((obj = tbl[i]) != null) {
			if (Equals(obj, toFind, length)) {
				return obj;
			}
			i = (i + 1) & msk;
		}
		return null;
	}

	private static bool Equals(byte[] storedObj, byte[] toFind, int length) {
		if (storedObj.Length != length || toFind.Length < length) {
			return false;
		}
		for (int i = 0; i < length; ++i) {
			if (storedObj[i] != toFind[i]) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Returns true if this set contains the specified array.</summary>
	/// <param name="toFind">array to find.</param>
	/// <param name="length">The number of bytes in toFind that are used</param>
	/// <param name="hash">pre-computed hash of toFind</param>
	/// <returns>true if the mapping exists for this byte array; false otherwise.</returns>
	internal virtual bool Contains(byte[] toFind, int length, int hash) {
		return Get(toFind, length, hash) != null;
	}

	/// <summary>Store a byte array for future lookup.</summary>
	/// <param name="newValue">
	/// the array to store by reference if the length is the same as
	///            the length parameter
	/// </param>
	/// <param name="length">The number of bytes in newValue that are used</param>
	/// <param name="hash">pre-computed hash of toFind</param>
	/// <returns>
	/// <c>newValue</c> if stored, or the prior value already stored and
	///         that would have been returned had the caller used
	///         <c>get(newValue)</c> first.
	/// </returns>
	/// <remarks>
	/// Stores <c>newValue</c>, but only if it does not already exist in the
	/// set. Callers can tell if the value is new by checking the return value
	/// with reference equality:
	///
	/// <code>
	/// byte[] obj = ...;
	/// boolean wasNew = map.addIfAbsent(array, length, hash) == array;
	/// </code>
	/// </remarks>
	internal virtual byte[] AddIfAbsent(byte[] newValue, int length, int hash) {
		int msk = mask;
		int i = hash & msk;
		byte[][] tbl = table;
		byte[] obj;
		while ((obj = tbl[i]) != null) {
			if (Equals(obj, newValue, length)) {
				return obj;
			}
			i = (i + 1) & msk;
		}
		byte[] valueToInsert = CopyIfNotSameSize(newValue, length);
		if (++size == grow) {
			Grow();
			Insert(valueToInsert, hash);
		}
		else {
			tbl[i] = valueToInsert;
		}
		return valueToInsert;
	}

	private static byte[] CopyIfNotSameSize(byte[] newValue, int length) {
		if (newValue.Length == length) {
			return newValue;
		}
		byte[] ret = new byte[length];
		JavaSystem.Arraycopy(newValue, 0, ret, 0, length);
		return ret;
	}

	/// <summary>Returns number of arrays in the set</summary>
	/// <returns>number of arrays in the set</returns>
	internal virtual int Size() {
		return size;
	}

	/// <summary>Returns true if <c>size()</c> is 0</summary>
	/// <value>true if <c>size()</c> is 0</value>
	internal virtual bool IsEmpty => size == 0;

	private void Insert(byte[] newValue, int hash) {
		int msk = mask;
		int j = hash & msk;
		byte[][] tbl = table;
		while (tbl[j] != null) {
			j = (j + 1) & msk;
		}
		tbl[j] = newValue;
	}

	private ByteArraySet.Hasher hasher = new ByteArraySet.Hasher(null, 0);

	private void Grow() {
		byte[][] oldTable = table;
		int oldSize = table.Length;
		InitTable(oldSize << 1);
		for (int i = 0; i < oldSize; i++) {
			byte[] obj = oldTable[i];
			if (obj != null) {
				hasher.Init(obj, obj.Length);
				Insert(obj, hasher.Hash());
			}
		}
	}

	private void InitTable(int sz) {
		if (sz < 2) {
			sz = 2;
		}
		grow = sz >> 1;
		mask = sz - 1;
		table = new byte[sz][];
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		sb.Append('[');
		foreach (byte[] b in table) {
			if (b == null) {
				continue;
			}
			if (sb.Length() > 1) {
				sb.Append(" , ");
			}
			//$NON-NLS-1$
			sb.Append('"');
			sb.Append(RawParseUtils.Decode(b));
			sb.Append('"');
			sb.Append('(');
			sb.Append(Chainlength(b));
			sb.Append(')');
		}
		sb.Append(']');
		return sb.ToString();
	}

	private int Chainlength(byte[] b) {
		ByteArraySet.Hasher h = new ByteArraySet.Hasher(b, b.Length);
		int hash = h.Hash();
		int msk = mask;
		int i = hash & msk;
		byte[][] tbl = table;
		byte[] obj;
		int n = 0;
		while ((obj = tbl[i]) != null) {
			if (Equals(obj, b, b.Length)) {
				return n;
			}
			i = (i + 1) & msk;
			++n;
		}
		return -1;
	}

	/// <summary>An incremental hash function.</summary>
	internal class Hasher {
		internal int hash;

		internal int pos;

		internal byte[] data;

		internal int length;

		internal Hasher(byte[] data, int length) {
			Init(data, length);
		}

		internal virtual void Init(byte[] d, int l) {
			this.data = d;
			this.length = l;
			pos = 0;
			hash = 0;
		}

		internal virtual int Hash() {
			while (pos < length) {
				hash = hash * 31 + (sbyte)data[pos++];
			}
			return hash;
		}

		internal virtual int NextHash() {
			for (; ; ) {
				hash = hash * 31 + (sbyte)data[pos];
				++pos;
				if (pos == length || data[pos] == '/') {
					return hash;
				}
			}
		}

		internal virtual int GetHash() {
			return hash;
		}

		internal virtual bool HasNext() {
			return pos < length;
		}

		public virtual int Length() {
			return pos;
		}

		public override string ToString() {
			StringBuilder sb = new StringBuilder();
			for (int i = 0; i < pos; ++i) {
				sb.Append(unchecked((char)(sbyte)data[i]));
			}
			sb.Append(" | ");
			//$NON-NLS-1$
			for (int i = pos; i < length; ++i) {
				sb.Append(unchecked((char)(sbyte)data[i]));
			}
			return sb.ToString();
		}
	}

	internal virtual byte[][] ToArray() {
		byte[][] ret = new byte[size][];
		int i = 0;
		foreach (byte[] entry in table) {
			if (entry != null) {
				ret[i++] = entry;
			}
		}
		return ret;
	}

	internal virtual Set<byte[]> ToSet() {
		return Arrays.Stream<byte[]>(ToArray()).Collect<Set<byte[]>, object>(Collectors.ToSet<byte[]>());
	}
}
