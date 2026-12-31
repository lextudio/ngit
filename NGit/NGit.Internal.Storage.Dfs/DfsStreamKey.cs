/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackExt = NGit.Internal.Storage.Pack.PackExt;

/// <summary>Key used by <see cref="DfsBlockCache"/> to disambiguate streams.</summary>
public abstract class DfsStreamKey {
	/// <summary>Create a <c>DfsStreamKey</c></summary>
	/// <param name="repo">description of the containing repository.</param>
	/// <param name="name">compute the key from a string name.</param>
	/// <param name="ext">pack file extension, or <c>null</c>.</param>
	/// <returns>key for <c>name</c></returns>
	public static DfsStreamKey Of(DfsRepositoryDescription repo, string name, PackExt ext) {
		return new DfsStreamKey.ByteArrayDfsStreamKey(repo, name.GetBytes(StandardCharsets.UTF_8), ext);
	}

	internal readonly int hash;

	internal readonly int packExtPos;

	/// <summary>Constructor for DfsStreamKey.</summary>
	/// <param name="hash">hash of the other identifying components of the key.</param>
	/// <param name="ext">pack file extension, or <c>null</c>.</param>
	protected internal DfsStreamKey(int hash, PackExt ext) {
		// Multiply by 31 here so we can more directly combine with another
		// value without doing the multiply there.
		this.hash = hash * 31;
		this.packExtPos = ext == null ? 0 : ext.Position;
	}

	public override int GetHashCode() {
		return hash;
	}

	public abstract override bool Equals(object o);

	public override string ToString() {
		return Strings.Format("DfsStreamKey[hash=%08x]", hash);
		//$NON-NLS-1$
	}

	internal sealed class ByteArrayDfsStreamKey : DfsStreamKey {
		internal readonly DfsRepositoryDescription repo;

		internal readonly byte[] name;

		internal ByteArrayDfsStreamKey(DfsRepositoryDescription repo, byte[] name, PackExt ext) : base(repo.GetHashCode() * 31 + Arrays.HashCode(name), ext) {
			this.repo = repo;
			this.name = name;
		}

		public override bool Equals(object o) {
			if (o is DfsStreamKey.ByteArrayDfsStreamKey) {
				DfsStreamKey.ByteArrayDfsStreamKey k = (DfsStreamKey.ByteArrayDfsStreamKey)o;
				return hash == k.hash && repo.Equals(k.repo) && Arrays.Equals(name, k.name);
			}
			return false;
		}
	}
}
