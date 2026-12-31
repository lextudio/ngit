/*
 * Copyright (C) 2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using PackBitmapIndex = NGit.Internal.Storage.File.PackBitmapIndex;

/*
 * A compressed bitmap representation of the entire object graph.
 *
 * @since 3.0
 */
public interface BitmapIndex {
	/*
	 * Get the bitmap for the id. The returned bitmap is immutable and the
	 * bitwise operations return the result of the operation in a new Bitmap.
	 *
	 * @param objectId
	 *            the object ID
	 * @return the Bitmap for the objectId or null, if one does not exist.
	 */
	BitmapIndex.Bitmap GetBitmap(AnyObjectId objectId);

	/*
	 * Create a new {@code BitmapBuilder} based on the values in the index.
	 *
	 * @return a new {@code BitmapBuilder} based on the values in the index.
	 */
	BitmapIndex.BitmapBuilder NewBitmapBuilder();

	/*
	 * Report the results of {@link #getBitmap(AnyObjectId)}
	 *
	 * @since 6.8
	 */
	public interface BitmapLookupListener {
		/*
		 * This object has a bitmap in the index
		 *
		 * @param oid
		 *            object id
		 */
		void OnBitmapFound(AnyObjectId oid);

		/*
		 * This object does not have a bitmap in the index
		 *
		 * @param oid
		 *            object id
		 */
		void OnBitmapNotFound(AnyObjectId oid);

		internal sealed class BitmapLookupListener_1 : BitmapIndex.BitmapLookupListener {
			internal BitmapLookupListener_1() {
			}

			public void OnBitmapFound(AnyObjectId oid) {
				// Nothing to do
			}

			public void OnBitmapNotFound(AnyObjectId oid) {
				// Nothing to do
			}
		}

		/*
		 * No-op instance
		 */
		public static readonly BitmapIndex.BitmapLookupListener NOOP = new BitmapLookupListener_1();
	}

	/*
	 * Report to this listener whether {@link #getBitmap(AnyObjectId)} finds a
	 * commit.
	 *
	 * @param listener
	 *            instance listening to lookup events in the index. Never null.
	 *            Set to {@link BitmapLookupListener#NOOP} to disable.
	 * @since 6.8
	 */
	void AddBitmapLookupListener(BitmapIndex.BitmapLookupListener listener) {
		// Empty implementation for API compatibility
	}

	/*
	 * A bitmap representation of ObjectIds that can be iterated to return the
	 * underlying {@code ObjectId}s or operated on with other {@code Bitmap}s.
	 */
	public interface Bitmap : Iterable<BitmapObject> {
		/*
		 * Bitwise-OR the current bitmap with the value from the other
		 * bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return a bitmap that is the bitwise-OR.
		 */
		BitmapIndex.Bitmap Or(BitmapIndex.Bitmap other);

		/*
		 * Bitwise-AND-NOT the current bitmap with the value from the other
		 * bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return a bitmap that is the bitwise-AND-NOT.
		 */
		BitmapIndex.Bitmap AndNot(BitmapIndex.Bitmap other);

		/*
		 * Bitwise-XOR the current bitmap with the value from the other
		 * bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return a bitmap that is the bitwise-XOR.
		 */
		BitmapIndex.Bitmap Xor(BitmapIndex.Bitmap other);

		/*
		 * Returns the corresponding raw compressed EWAH bitmap of the bitmap.
		 *
		 * @return the corresponding {@code EWAHCompressedBitmap}
		 * @since 5.8
		 */
		EWAHCompressedBitmap RetrieveCompressed();
	}

	/*
	 * A builder for a bitmap. The bitwise operations update the builder and
	 * return a reference to the current builder.
	 */
	public interface BitmapBuilder : global::NGit.BitmapIndex.Bitmap {
		/*
		 * Whether the bitmap has the id set.
		 *
		 * @param objectId
		 *            the object ID
		 * @return whether the bitmap currently contains the object ID
		 */
		bool Contains(AnyObjectId objectId);

		/*
		 * Adds the id to the bitmap.
		 *
		 * @param objectId
		 *            the object ID
		 * @param type
		 *            the Git object type. See {@link Constants}.
		 * @return the current builder.
		 * @since 4.2
		 */
		global::NGit.BitmapIndex.BitmapBuilder AddObject(AnyObjectId objectId, int type);

		/*
		 * Remove the id from the bitmap.
		 *
		 * @param objectId
		 *            the object ID
		 */
		void Remove(AnyObjectId objectId);

		/*
		 * Bitwise-OR the current bitmap with the value from the other bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return the current builder.
		 */
		global::NGit.BitmapIndex.BitmapBuilder Or(global::NGit.BitmapIndex.Bitmap other);

		/*
		 * Bitwise-AND-NOT the current bitmap with the value from the other
		 * bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return the current builder.
		 */
		global::NGit.BitmapIndex.BitmapBuilder AndNot(global::NGit.BitmapIndex.Bitmap other);

		/*
		 * Bitwise-XOR the current bitmap with the value from the other bitmap.
		 *
		 * @param other
		 *            the other bitmap
		 * @return the current builder.
		 */
		global::NGit.BitmapIndex.BitmapBuilder Xor(global::NGit.BitmapIndex.Bitmap other);

		/*
		 * Build the bitmap
		 *
		 * @return the fully built immutable bitmap
		 */
		global::NGit.BitmapIndex.Bitmap Build();

		/*
		 * Determines if the entire bitmap index is contained in the bitmap. If
		 * it is, the matching bits are removed from the bitmap and true is
		 * returned. If the bitmap index is null, false is returned.
		 *
		 * @param bitmapIndex
		 *            the bitmap index to check if it is completely contained
		 *            inside of the current bitmap.
		 * @return {@code true} if the bitmap index was a complete match.
		 */
		bool RemoveAllOrNone(PackBitmapIndex bitmapIndex);

		/*
		 * Get number of elements in the bitmap
		 *
		 * @return the number of elements in the bitmap.
		 */
		int Cardinality();

		/*
		 * Get the BitmapIndex for this BitmapBuilder.
		 *
		 * @return the BitmapIndex for this BitmapBuilder
		 *
		 * @since 4.2
		 */
		global::NGit.BitmapIndex BitmapIndex { get; }

		global::NGit.BitmapIndex.Bitmap global::NGit.BitmapIndex.Bitmap.AndNot(global::NGit.BitmapIndex.Bitmap a0) {
			return AndNot(a0);
		}

		global::NGit.BitmapIndex.Bitmap global::NGit.BitmapIndex.Bitmap.Or(global::NGit.BitmapIndex.Bitmap a0) {
			return Or(a0);
		}

		global::NGit.BitmapIndex.Bitmap global::NGit.BitmapIndex.Bitmap.Xor(global::NGit.BitmapIndex.Bitmap a0) {
			return Xor(a0);
		}
	}
}
