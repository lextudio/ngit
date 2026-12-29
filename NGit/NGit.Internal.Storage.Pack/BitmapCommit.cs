/*
 * Copyright (c) 2020, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectId = NGit.ObjectId;

/*
 * A commit object for which a bitmap index should be built.
 */
public sealed class BitmapCommit : ObjectId {
	private readonly bool reuseWalker;

	private readonly int flags;

	private readonly bool addToIndex;

	internal BitmapCommit(AnyObjectId objectId, bool reuseWalker, int flags) : base(objectId) {
		this.reuseWalker = reuseWalker;
		this.flags = flags;
		this.addToIndex = false;
	}

	// Visible for testing
	/*
	 * Commit that should get a bitmap
	 *
	 * @param objectId
	 *            objectId of the commit
	 * @param reuseWalker
	 *            if the bitmap walker can be reused
	 * @param flags
	 *            flags
	 * @param addToIndex
	 *            if the bitmap should be added to the index
	 */
	public BitmapCommit(AnyObjectId objectId, bool reuseWalker, int flags, bool addToIndex) : base(objectId) {
		this.reuseWalker = reuseWalker;
		this.flags = flags;
		this.addToIndex = addToIndex;
	}

	internal bool IsReuseWalker() {
		return reuseWalker;
	}

	internal int GetFlags() {
		return flags;
	}

	/*
	 * Whether corresponding bitmap should be added to PackBitmapIndexBuilder.
	 *
	 * @return true if the corresponding bitmap should be added to
	 *         PackBitmapIndexBuilder.
	 */
	public bool IsAddToIndex() {
		return addToIndex;
	}

	/*
	 * Get a builder of BitmapCommit whose object id is {@code objId}.
	 *
	 * @param objId
	 *            the object id of the BitmapCommit
	 * @return a BitmapCommit builder with object id set.
	 */
	public static BitmapCommit.Builder NewBuilder(AnyObjectId objId) {
		return (new BitmapCommit.Builder()).SetId(objId);
	}

	/*
	 * Get a builder of BitmapCommit whose fields are copied from
	 * {@code commit}.
	 *
	 * @param commit
	 *            the bitmap commit the builder is copying from
	 * @return a BitmapCommit build with fields copied from an existing bitmap
	 *         commit.
	 */
	public static BitmapCommit.Builder CopyFrom(BitmapCommit commit) {
		return (new BitmapCommit.Builder()).SetId(commit).SetReuseWalker(commit.IsReuseWalker()).SetFlags(commit.GetFlags()).SetAddToIndex(commit.IsAddToIndex());
	}

	/*
	 * Builder of BitmapCommit.
	 */
	public class Builder {
		internal AnyObjectId objectId;

		internal bool reuseWalker;

		internal int flags;

		internal bool addToIndex;

		// Prevent default constructor.
		internal Builder() {
		}

		/*
		 * Set objectId of the builder.
		 *
		 * @param objectId
		 *            the object id of the BitmapCommit
		 * @return the builder itself
		 */
		public virtual BitmapCommit.Builder SetId(AnyObjectId objectId) {
			this.objectId = objectId;
			return this;
		}

		/*
		 * Set reuseWalker of the builder.
		 *
		 * @param reuseWalker
		 *            whether the BitmapCommit should reuse bitmap walker when
		 *            walking objects
		 * @return the builder itself
		 */
		public virtual BitmapCommit.Builder SetReuseWalker(bool reuseWalker) {
			this.reuseWalker = reuseWalker;
			return this;
		}

		/*
		 * Set flags of the builder.
		 *
		 * @param flags
		 *            the flags of the BitmapCommit
		 * @return the builder itself
		 */
		public virtual BitmapCommit.Builder SetFlags(int flags) {
			this.flags = flags;
			return this;
		}

		/*
		 * Set whether whether the bitmap of the BitmapCommit should be added to
		 * PackBitmapIndexBuilder when building bitmap index file.
		 *
		 * @param addToIndex
		 *            whether the bitmap of the BitmapCommit should be added to
		 *            PackBitmapIndexBuilder when building bitmap index file
		 * @return the builder itself
		 */
		public virtual BitmapCommit.Builder SetAddToIndex(bool addToIndex) {
			this.addToIndex = addToIndex;
			return this;
		}

		/*
		 * Builds BitmapCommit from the builder.
		 *
		 * @return the new BitmapCommit.
		 */
		public virtual BitmapCommit Build() {
			return new BitmapCommit(objectId, reuseWalker, flags, addToIndex);
		}
	}
}
