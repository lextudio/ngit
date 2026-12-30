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

/*
 * Key used by {@link org.eclipse.jgit.internal.storage.dfs.DfsBlockCache} to disambiguate streams.
 */
public abstract class DfsStreamKey {
	/*
	 * Create a {@code DfsStreamKey}
	 *
	 * @param repo
	 *            description of the containing repository.
	 * @param name
	 *            compute the key from a string name.
	 * @param ext
	 *            pack file extension, or {@code null}.
	 * @return key for {@code name}
	 */
	public static DfsStreamKey Of(DfsRepositoryDescription repo, string name, PackExt ext) {
		return new DfsStreamKey.ByteArrayDfsStreamKey(repo, name.GetBytes(StandardCharsets.UTF_8), ext);
	}

	internal readonly int hash;

	internal readonly int packExtPos;

	/*
	 * Constructor for DfsStreamKey.
	 *
	 * @param hash
	 *            hash of the other identifying components of the key.
	 * @param ext
	 *            pack file extension, or {@code null}.
	 */
	protected internal DfsStreamKey(int hash, PackExt ext) {
		// Multiply by 31 here so we can more directly combine with another
		// value without doing the multiply there.
		this.hash = hash * 31;
		this.packExtPos = ext == null ? 0 : ext.GetPosition();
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
