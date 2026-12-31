/*
 * Copyright (C) 2008-2011, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>A cached slice of a <see cref="BlockBasedFile"/>.</summary>
public class DfsBlock {
	internal readonly DfsStreamKey stream;

	internal readonly long start;

	internal readonly long end;

	private readonly byte[] block;

	internal DfsBlock(DfsStreamKey p, long pos, byte[] buf) {
		stream = p;
		start = pos;
		end = pos + buf.Length;
		block = buf;
	}

	protected internal DfsBlock(DfsBlock other) {
		stream = other.stream;
		start = other.start;
		end = other.end;
		// Subclass overrides methods using block
		block = null;
	}

	internal virtual int Size() {
		return block.Length;
	}

	internal virtual ByteBuffer ZeroCopyByteBuffer(int n) {
		ByteBuffer b = ByteBuffer.Wrap(block);
		b.Position(n);
		return b;
	}

	internal virtual bool Contains(DfsStreamKey want, long pos) {
		return stream.Equals(want) && start <= pos && pos < end;
	}

	internal virtual int Copy(long pos, byte[] dstbuf, int dstoff, int cnt) {
		int ptr = (int)(pos - start);
		return Copy(ptr, dstbuf, dstoff, cnt);
	}

	private int Copy(int p, byte[] b, int o, int n) {
		n = JavaMath.Min(block.Length - p, n);
		JavaSystem.Arraycopy(block, p, b, o, n);
		return n;
	}

	internal virtual int SetInput(long pos, Inflater inf) {
		int ptr = (int)(pos - start);
		int cnt = block.Length - ptr;
		if (cnt <= 0) {
			throw new DataFormatException(cnt + " bytes to inflate:" + " at pos=" + pos + "; block.start=" + start + "; ptr=" + ptr + "; block.length=" + block.Length);
			//$NON-NLS-1$
		}
		inf.SetInput(block, ptr, cnt);
		return cnt;
	}

	internal virtual void Crc32(CRC32 @out, long pos, int cnt) {
		int ptr = (int)(pos - start);
		@out.Update(block, ptr, cnt);
	}

	internal virtual void Write(PackOutputStream @out, long pos, int cnt) {
		@out.Write(block, (int)(pos - start), cnt);
	}

	internal virtual void Check(Inflater inf, byte[] tmp, long pos, int cnt) {
		// Unlike inflate() above the exact byte count is known by the caller.
		// Push all of it in a single invocation to avoid unnecessary loops.
		//
		inf.SetInput(block, (int)(pos - start), cnt);
		while (inf.Inflate(tmp, 0, tmp.Length) > 0) {
			continue;
		}
	}
}
