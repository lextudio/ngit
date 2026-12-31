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

/// <summary>A commit object for which a bitmap index should be built.</summary>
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
	/// <summary>Commit that should get a bitmap</summary>
	/// <param name="objectId">objectId of the commit</param>
	/// <param name="reuseWalker">if the bitmap walker can be reused</param>
	/// <param name="flags">flags</param>
	/// <param name="addToIndex">if the bitmap should be added to the index</param>
	public BitmapCommit(AnyObjectId objectId, bool reuseWalker, int flags, bool addToIndex) : base(objectId) {
		this.reuseWalker = reuseWalker;
		this.flags = flags;
		this.addToIndex = addToIndex;
	}

	internal bool IsReuseWalker => reuseWalker;

	internal int Flags => flags;

	/// <summary>Whether corresponding bitmap should be added to PackBitmapIndexBuilder.</summary>
	/// <value>
	/// true if the corresponding bitmap should be added to
	///         PackBitmapIndexBuilder.
	/// </value>
	public bool IsAddToIndex => addToIndex;

	/// <summary>Get a builder of BitmapCommit whose object id is <c>objId</c>.</summary>
	/// <param name="objId">the object id of the BitmapCommit</param>
	/// <returns>a BitmapCommit builder with object id set.</returns>
	public static BitmapCommit.Builder NewBuilder(AnyObjectId objId) {
		return (new BitmapCommit.Builder()).SetId(objId);
	}

	/// <summary>
	/// Get a builder of BitmapCommit whose fields are copied from
	/// <c>commit</c>.
	/// </summary>
	/// <param name="commit">the bitmap commit the builder is copying from</param>
	/// <returns>
	/// a BitmapCommit build with fields copied from an existing bitmap
	///         commit.
	/// </returns>
	public static BitmapCommit.Builder CopyFrom(BitmapCommit commit) {
		return (new BitmapCommit.Builder()).SetId(commit).SetReuseWalker(commit.IsReuseWalker).SetFlags(commit.Flags).SetAddToIndex(commit.IsAddToIndex);
	}

	/// <summary>Builder of BitmapCommit.</summary>
	public class Builder {
		internal AnyObjectId objectId;

		internal bool reuseWalker;

		internal int flags;

		internal bool addToIndex;

		// Prevent default constructor.
		internal Builder() {
		}

		/// <summary>Set objectId of the builder.</summary>
		/// <param name="objectId">the object id of the BitmapCommit</param>
		/// <returns>the builder itself</returns>
		public virtual BitmapCommit.Builder SetId(AnyObjectId objectId) {
			this.objectId = objectId;
			return this;
		}

		/// <summary>Set reuseWalker of the builder.</summary>
		/// <param name="reuseWalker">
		/// whether the BitmapCommit should reuse bitmap walker when
		///            walking objects
		/// </param>
		/// <returns>the builder itself</returns>
		public virtual BitmapCommit.Builder SetReuseWalker(bool reuseWalker) {
			this.reuseWalker = reuseWalker;
			return this;
		}

		/// <summary>Set flags of the builder.</summary>
		/// <param name="flags">the flags of the BitmapCommit</param>
		/// <returns>the builder itself</returns>
		public virtual BitmapCommit.Builder SetFlags(int flags) {
			this.flags = flags;
			return this;
		}

		/// <summary>
		/// Set whether whether the bitmap of the BitmapCommit should be added to
		/// PackBitmapIndexBuilder when building bitmap index file.
		/// </summary>
		/// <param name="addToIndex">
		/// whether the bitmap of the BitmapCommit should be added to
		///            PackBitmapIndexBuilder when building bitmap index file
		/// </param>
		/// <returns>the builder itself</returns>
		public virtual BitmapCommit.Builder SetAddToIndex(bool addToIndex) {
			this.addToIndex = addToIndex;
			return this;
		}

		/// <summary>Builds BitmapCommit from the builder.</summary>
		/// <returns>the new BitmapCommit.</returns>
		public virtual BitmapCommit Build() {
			return new BitmapCommit(objectId, reuseWalker, flags, addToIndex);
		}
	}
}
