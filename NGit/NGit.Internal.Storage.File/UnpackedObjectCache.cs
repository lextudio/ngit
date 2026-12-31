/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectId = NGit.ObjectId;

/// <summary>Remembers objects that are currently unpacked.</summary>
internal class UnpackedObjectCache {
	[Sharpen.JavaName("INITIAL_BITS")] private const int InitialBits = 5;

	// size = 32
	[Sharpen.JavaName("MAX_BITS")] private const int MaxBits = 11;

	// size = 2048
	private volatile UnpackedObjectCache.Table table;

	internal UnpackedObjectCache() {
		table = new UnpackedObjectCache.Table(InitialBits);
	}

	internal virtual bool IsUnpacked(AnyObjectId objectId) {
		return table.Contains(objectId);
	}

	internal virtual void Add(AnyObjectId objectId) {
		UnpackedObjectCache.Table t = table;
		if (t.Add(objectId)) {
			// The object either already exists in the table, or was
			// successfully added. Either way leave the table alone.
			//
		}
		else {
			// The object won't fit into the table. Implement a crude
			// cache removal by just dropping the table away, but double
			// it in size for the next incarnation.
			//
			UnpackedObjectCache.Table n = new UnpackedObjectCache.Table(JavaMath.Min(t.bits + 1, MaxBits));
			n.Add(objectId);
			table = n;
		}
	}

	internal virtual void Remove(AnyObjectId objectId) {
		if (IsUnpacked(objectId)) {
			Clear();
		}
	}

	internal virtual void Clear() {
		table = new UnpackedObjectCache.Table(InitialBits);
	}

	internal class Table {
		[Sharpen.JavaName("MAX_CHAIN")] internal const int MaxChain = 8;

		internal readonly AtomicReferenceArray<ObjectId> ids;

		internal readonly int shift;

		internal readonly int bits;

		internal Table(int bits) {
			this.ids = new AtomicReferenceArray<ObjectId>(1 << bits);
			this.shift = 32 - bits;
			this.bits = bits;
		}

		internal virtual bool Contains(AnyObjectId toFind) {
			int i = Index(toFind);
			for (int n = 0; n < MaxChain; n++) {
				ObjectId obj = ids.Get(i);
				if (obj == null) {
					break;
				}
				if (AnyObjectId.IsEqual(obj, toFind)) {
					return true;
				}
				if (++i == ids.Length()) {
					i = 0;
				}
			}
			return false;
		}

		internal virtual bool Add(AnyObjectId toAdd) {
			int i = Index(toAdd);
			for (int n = 0; n < MaxChain; ) {
				ObjectId obj = ids.Get(i);
				if (obj == null) {
					if (ids.CompareAndSet(i, null, toAdd.Copy())) {
						return true;
					}
					continue;
				}
				if (AnyObjectId.IsEqual(obj, toAdd)) {
					return true;
				}
				if (++i == ids.Length()) {
					i = 0;
				}
				n++;
			}
			return false;
		}

		internal int Index(AnyObjectId id) {
			return id.GetHashCode() >>> shift;
		}
	}
}
