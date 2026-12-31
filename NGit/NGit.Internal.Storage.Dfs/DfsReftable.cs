/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using BlockSource = NGit.Internal.Storage.Io.BlockSource;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;

/// <summary>A reftable stored in <see cref="DfsBlockCache"/>.</summary>
public class DfsReftable : BlockBasedFile {
	/// <summary>Construct a reader for an existing reftable.</summary>
	/// <param name="desc">description of the reftable within the DFS.</param>
	public DfsReftable(DfsPackDescription desc) : this(DfsBlockCache.GetInstance(), desc) {
	}

	/// <summary>Construct a reader for an existing reftable.</summary>
	/// <param name="cache">cache that will store the reftable data.</param>
	/// <param name="desc">description of the reftable within the DFS.</param>
	public DfsReftable(DfsBlockCache cache, DfsPackDescription desc) : base(cache, desc, PackExt.Reftable) {
		int bs = desc.GetBlockSize(PackExt.Reftable);
		if (bs > 0) {
			SetBlockSize(bs);
		}
		long sz = desc.GetFileSize(PackExt.Reftable);
		length = sz > 0 ? sz : -1;
	}

	/// <summary>Get description that was originally used to configure this file.</summary>
	/// <value>description that was originally used to configure this file.</value>
	public virtual DfsPackDescription PackDescription => desc;

	/// <summary>Open reader on the reftable.</summary>
	/// <param name="ctx">reader to access the DFS storage.</param>
	/// <returns>cursor to read the table; caller must close.</returns>
	/// <exception cref="System.IO.IOException">table cannot be opened.</exception>
	/// <remarks>The returned reader is not thread safe.</remarks>
	public virtual ReftableReader Open(DfsReader ctx) {
		return new ReftableReader(new DfsReftable.CacheSource(this, cache, ctx));
	}

	internal sealed class CacheSource : BlockSource {
		internal readonly DfsReftable file;

		internal readonly DfsBlockCache cache;

		internal readonly DfsReader ctx;

		internal IReadableChannel ch;

		internal int readAhead;

		internal CacheSource(DfsReftable file, DfsBlockCache cache, DfsReader ctx) {
			this.file = file;
			this.cache = cache;
			this.ctx = ctx;
		}

		public override ByteBuffer Read(long pos, int cnt) {
			if (ch == null && readAhead > 0 && NotInCache(pos)) {
				Open().SetReadAheadBytes(readAhead);
			}
			DfsBlock block = cache.GetOrLoad(file, pos, ctx, new DfsBlockCache.ReadableChannelSupplierLambda(() => Open()));
			if (block.start == pos && block.Size() >= cnt) {
				return block.ZeroCopyByteBuffer(cnt);
			}
			byte[] dst = new byte[cnt];
			ByteBuffer buf = ByteBuffer.Wrap(dst);
			buf.Position(ctx.Copy(file, pos, dst, 0, cnt));
			return buf;
		}

		internal bool NotInCache(long pos) {
			return cache.Get<object>(file.key, file.AlignToBlock(pos)) == null;
		}

		public override long Size() {
			long n = file.length;
			if (n < 0) {
				n = Open().Size();
				file.length = n;
			}
			return n;
		}

		public override void AdviseSequentialRead(long start, long end) {
			int sz = ctx.Options.StreamPackBufferSize;
			if (sz > 0) {
				readAhead = (int)JavaMath.Min(sz, end - start);
			}
		}

		internal IReadableChannel Open() {
			if (ch == null) {
				ch = ctx.db.OpenFile(file.desc, file.ext);
			}
			return ch;
		}

		public override void Close() {
			if (ch != null) {
				try {
					ch.Close();
				}
				catch (System.IO.IOException e) {
					// Ignore read close failures.
				}
				finally {
					ch = null;
				}
			}
		}
	}
}
