/*
 * Copyright (C) 2012, Google Inc. and others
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

/// <summary>Base implementation of the PackBitmapIndex.</summary>
public abstract class BasePackBitmapIndex : IPackBitmapIndex {
	private readonly global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap> bitmaps;

	internal BasePackBitmapIndex(global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap> bitmaps) {
		this.bitmaps = bitmaps;
	}

	public virtual EWAHCompressedBitmap GetBitmap(AnyObjectId objectId) {
		BasePackBitmapIndex.StoredBitmap sb = bitmaps.Get(objectId);
		return sb != null ? sb.Bitmap : null;
	}

	internal virtual global::NGit.ObjectIdOwnerMap<BasePackBitmapIndex.StoredBitmap> Bitmaps => bitmaps;

	public virtual int BaseBitmapCount {
		get {
			int bases = 0;
			foreach (BasePackBitmapIndex.StoredBitmap sb in Bitmaps) {
				if (sb.IsBase) {
					bases += 1;
				}
			}
			return bases;
		}
	}

	public virtual long BaseBitmapSizeInBytes {
		get {
			long baseSize = 0;
			foreach (BasePackBitmapIndex.StoredBitmap sb in Bitmaps) {
				if (sb.IsBase) {
					baseSize += sb.CurrentSizeInBytes;
				}
			}
			return baseSize;
		}
	}

	public virtual int XorBitmapCount {
		get {
			int xored = 0;
			foreach (BasePackBitmapIndex.StoredBitmap sb in Bitmaps) {
				if (!sb.IsBase) {
					xored += 1;
				}
			}
			return xored;
		}
	}

	public virtual long XorBitmapSizeInBytes {
		get {
			long xorSize = 0;
			foreach (BasePackBitmapIndex.StoredBitmap sb in Bitmaps) {
				if (!sb.IsBase) {
					xorSize += sb.CurrentSizeInBytes;
				}
			}
			return xorSize;
		}
	}

	/// <summary>
	/// Data representation of the bitmap entry restored from a pack index. The
	/// commit of the bitmap is the map key.
	/// </summary>
	internal sealed class StoredBitmap : global::NGit.ObjectIdOwnerMap.Entry {
		internal volatile object bitmapContainer;

		internal readonly int flags;

		internal StoredBitmap(AnyObjectId objectId, EWAHCompressedBitmap bitmap, BasePackBitmapIndex.StoredBitmap xorBitmap, int flags) : base(objectId) {
			this.bitmapContainer = xorBitmap == null ? bitmap : new BasePackBitmapIndex.XorCompressedBitmap(bitmap, xorBitmap);
			this.flags = flags;
		}

		/// <summary>Computes and returns the full bitmap.</summary>
		/// <value>the full bitmap</value>
		internal EWAHCompressedBitmap Bitmap {
			get {
				EWAHCompressedBitmap bitmap = BitmapWithoutCaching;
				// Cache the result.
				bitmapContainer = bitmap;
				return bitmap;
			}
		}

		/// <summary>
		/// Compute and return the full bitmap, do NOT cache the expanded bitmap,
		/// which saves memory and should only be used during bitmap creation in
		/// garbage collection.
		/// </summary>
		/// <value>the full bitmap</value>
		internal EWAHCompressedBitmap BitmapWithoutCaching {
			get {
				// Fast path to immediately return the expanded result.
				object r = bitmapContainer;
				if (r is EWAHCompressedBitmap) {
					return (EWAHCompressedBitmap)r;
				}
				// Expand the bitmap but not cache the result.
				BasePackBitmapIndex.XorCompressedBitmap xb = (BasePackBitmapIndex.XorCompressedBitmap)r;
				EWAHCompressedBitmap @out = xb.bitmap;
				for (; ; ) {
					r = xb.xorBitmap.bitmapContainer;
					if (r is EWAHCompressedBitmap) {
						@out = @out.Xor((EWAHCompressedBitmap)r);
						@out.Trim();
						return @out;
					}
					xb = (BasePackBitmapIndex.XorCompressedBitmap)r;
					@out = @out.Xor(xb.bitmap);
				}
			}
		}

		/// <summary>Get flags</summary>
		/// <value>the flags associated with the bitmap</value>
		internal int Flags => flags;

		/// <summary>This bitmap is (currently) a base or a XOR mask</summary>
		/// <value>true if this bitmap is a base (a ready map).</value>
		internal bool IsBase => bitmapContainer is EWAHCompressedBitmap;

		/// <summary>
		/// Size in bytes of this bitmap in its current representation
		///
		/// If this is a XOR'ed bitmap, size is different before/after
		/// <c>getBitmap()</c>. Before is the byte size of the xor mask,
		/// afterwards is the size of the "ready" bitmap
		/// </summary>
		/// <value>size in bytes of the bitmap in its current representation</value>
		internal long CurrentSizeInBytes {
			get {
				object r = bitmapContainer;
				if (r is EWAHCompressedBitmap) {
					return ((EWAHCompressedBitmap)r).SizeInBytes();
				}
				BasePackBitmapIndex.XorCompressedBitmap xor = ((BasePackBitmapIndex.XorCompressedBitmap)r);
				return xor.bitmap.SizeInBytes();
			}
		}
	}

	internal sealed class XorCompressedBitmap {
		internal readonly EWAHCompressedBitmap bitmap;

		internal readonly BasePackBitmapIndex.StoredBitmap xorBitmap;

		internal XorCompressedBitmap(EWAHCompressedBitmap b, BasePackBitmapIndex.StoredBitmap xb) {
			bitmap = b;
			xorBitmap = xb;
		}
	}

	public abstract int FindPosition(AnyObjectId a0);

	public abstract int GetBitmapCount();

	public abstract ObjectId GetObject(int a0);

	public abstract int GetObjectCount();

	public abstract EWAHCompressedBitmap OfObjectType(EWAHCompressedBitmap a0, int a1);
}
