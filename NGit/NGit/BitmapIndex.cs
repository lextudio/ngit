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

/// <summary>A compressed bitmap representation of the entire object graph.</summary>
public interface BitmapIndex {
	/// <summary>
	/// Get the bitmap for the id. The returned bitmap is immutable and the
	/// bitwise operations return the result of the operation in a new Bitmap.
	/// </summary>
	/// <param name="objectId">the object ID</param>
	/// <returns>the Bitmap for the objectId or null, if one does not exist.</returns>
	BitmapIndex.Bitmap GetBitmap(AnyObjectId objectId);

	/// <summary>Create a new <c>BitmapBuilder</c> based on the values in the index.</summary>
	/// <returns>a new <c>BitmapBuilder</c> based on the values in the index.</returns>
	BitmapIndex.BitmapBuilder NewBitmapBuilder();

	/// <summary>Report the results of <see cref="BitmapIndex.GetBitmap"/></summary>
	public interface BitmapLookupListener {
		/// <summary>This object has a bitmap in the index</summary>
		/// <param name="oid">object id</param>
		void OnBitmapFound(AnyObjectId oid);

		/// <summary>This object does not have a bitmap in the index</summary>
		/// <param name="oid">object id</param>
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

		/// <summary>No-op instance</summary>
		[Sharpen.JavaName("NOOP")] public static readonly BitmapIndex.BitmapLookupListener Noop = new BitmapLookupListener_1();
	}

	/// <summary>
	/// Report to this listener whether <see cref="BitmapIndex.GetBitmap"/> finds a
	/// commit.
	/// </summary>
	/// <param name="listener">
	/// instance listening to lookup events in the index. Never null.
	///            Set to <see cref="BitmapIndex.BitmapLookupListener.Noop"/> to disable.
	/// </param>
	void AddBitmapLookupListener(BitmapIndex.BitmapLookupListener listener) {
		// Empty implementation for API compatibility
	}

	/// <summary>
	/// A bitmap representation of ObjectIds that can be iterated to return the
	/// underlying <c>ObjectId</c>s or operated on with other <c>Bitmap</c>s.
	/// </summary>
	public interface Bitmap : Iterable<BitmapObject> {
		/// <summary>
		/// Bitwise-OR the current bitmap with the value from the other
		/// bitmap.
		/// </summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>a bitmap that is the bitwise-OR.</returns>
		BitmapIndex.Bitmap Or(BitmapIndex.Bitmap other);

		/// <summary>
		/// Bitwise-AND-NOT the current bitmap with the value from the other
		/// bitmap.
		/// </summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>a bitmap that is the bitwise-AND-NOT.</returns>
		BitmapIndex.Bitmap AndNot(BitmapIndex.Bitmap other);

		/// <summary>
		/// Bitwise-XOR the current bitmap with the value from the other
		/// bitmap.
		/// </summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>a bitmap that is the bitwise-XOR.</returns>
		BitmapIndex.Bitmap Xor(BitmapIndex.Bitmap other);

		/// <summary>Returns the corresponding raw compressed EWAH bitmap of the bitmap.</summary>
		/// <returns>the corresponding <c>EWAHCompressedBitmap</c></returns>
		EWAHCompressedBitmap RetrieveCompressed();
	}

	/// <summary>
	/// A builder for a bitmap. The bitwise operations update the builder and
	/// return a reference to the current builder.
	/// </summary>
	public interface BitmapBuilder : global::NGit.BitmapIndex.Bitmap {
		/// <summary>Whether the bitmap has the id set.</summary>
		/// <param name="objectId">the object ID</param>
		/// <returns>whether the bitmap currently contains the object ID</returns>
		bool Contains(AnyObjectId objectId);

		/// <summary>Adds the id to the bitmap.</summary>
		/// <param name="objectId">the object ID</param>
		/// <param name="type">the Git object type. See <see cref="Constants"/>.</param>
		/// <returns>the current builder.</returns>
		global::NGit.BitmapIndex.BitmapBuilder AddObject(AnyObjectId objectId, int type);

		/// <summary>Remove the id from the bitmap.</summary>
		/// <param name="objectId">the object ID</param>
		void Remove(AnyObjectId objectId);

		/// <summary>Bitwise-OR the current bitmap with the value from the other bitmap.</summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>the current builder.</returns>
		global::NGit.BitmapIndex.BitmapBuilder Or(global::NGit.BitmapIndex.Bitmap other);

		/// <summary>
		/// Bitwise-AND-NOT the current bitmap with the value from the other
		/// bitmap.
		/// </summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>the current builder.</returns>
		global::NGit.BitmapIndex.BitmapBuilder AndNot(global::NGit.BitmapIndex.Bitmap other);

		/// <summary>Bitwise-XOR the current bitmap with the value from the other bitmap.</summary>
		/// <param name="other">the other bitmap</param>
		/// <returns>the current builder.</returns>
		global::NGit.BitmapIndex.BitmapBuilder Xor(global::NGit.BitmapIndex.Bitmap other);

		/// <summary>Build the bitmap</summary>
		/// <returns>the fully built immutable bitmap</returns>
		global::NGit.BitmapIndex.Bitmap Build();

		/// <summary>
		/// Determines if the entire bitmap index is contained in the bitmap. If
		/// it is, the matching bits are removed from the bitmap and true is
		/// returned. If the bitmap index is null, false is returned.
		/// </summary>
		/// <param name="bitmapIndex">
		/// the bitmap index to check if it is completely contained
		///            inside of the current bitmap.
		/// </param>
		/// <returns><c>true</c> if the bitmap index was a complete match.</returns>
		bool RemoveAllOrNone(PackBitmapIndex bitmapIndex);

		/// <summary>Get number of elements in the bitmap</summary>
		/// <returns>the number of elements in the bitmap.</returns>
		int Cardinality();

		/// <summary>Get the BitmapIndex for this BitmapBuilder.</summary>
		/// <value>the BitmapIndex for this BitmapBuilder</value>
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
