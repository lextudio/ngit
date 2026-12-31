/*
 * Copyright (c) 2025, Google LLC
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>DfsBlock where offsets come from the multipack index</summary>
/// <remarks>
/// This is the DfsBlock returned by the multipack index. It wraps the block of
/// the real file translating offsets from midx to pack.
/// </remarks>
internal sealed class DfsBlockMidx : DfsBlock {
	private readonly DfsBlock src;

	private readonly long midxPackStart;

	/// <summary>Map midx offsets to a real pack block</summary>
	/// <param name="packBlock">the real pack block</param>
	/// <param name="midxPackStart">midx offset where the pack (of this block) starts</param>
	internal DfsBlockMidx(DfsBlock packBlock, long midxPackStart) : base(packBlock) {
		// Use start/end/key from the pack block
		this.src = packBlock;
		this.midxPackStart = midxPackStart;
	}

	internal override int Size() {
		return src.Size();
	}

	internal override ByteBuffer ZeroCopyByteBuffer(int n) {
		return src.ZeroCopyByteBuffer(n);
	}

	internal override bool Contains(DfsStreamKey want, long pos) {
		return src.Contains(want, pos - midxPackStart);
	}

	internal override int Copy(long pos, byte[] dstbuf, int dstoff, int cnt) {
		return src.Copy(pos - midxPackStart, dstbuf, dstoff, cnt);
	}

	internal override int SetInput(long pos, Inflater inf) {
		return src.SetInput(pos - midxPackStart, inf);
	}

	internal override void Crc32(CRC32 @out, long pos, int cnt) {
		src.Crc32(@out, pos - midxPackStart, cnt);
	}

	internal override void Write(PackOutputStream @out, long pos, int cnt) {
		src.Write(@out, pos - midxPackStart, cnt);
	}

	internal override void Check(Inflater inf, byte[] tmp, long pos, int cnt) {
		src.Check(inf, tmp, pos - midxPackStart, cnt);
	}
}
