/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;

/// <summary>A window for accessing git packs using a <c>ByteBuffer</c> for storage.</summary>
/// <seealso cref="ByteWindow"/>
internal sealed class ByteBufferWindow : ByteWindow {
	private readonly ByteBuffer buffer;

	internal ByteBufferWindow(Pack pack, long o, ByteBuffer b) : base(pack, o, b.Capacity()) {
		buffer = b;
	}

	protected internal override int Copy(int p, byte[] b, int o, int n) {
		ByteBuffer s = buffer.Slice();
		s.Position(p);
		n = JavaMath.Min(s.Remaining(), n);
		s.Get(b, o, n);
		return n;
	}

	internal override void Write(PackOutputStream @out, long pos, int cnt) {
		ByteBuffer s = buffer.Slice();
		s.Position((int)(pos - start));
		while (0 < cnt) {
			byte[] buf = @out.CopyBuffer;
			int n = JavaMath.Min(cnt, buf.Length);
			s.Get(buf, 0, n);
			@out.Write(buf, 0, n);
			cnt -= n;
		}
	}

	protected internal override int SetInput(int pos, Inflater inf) {
		ByteBuffer s = buffer.Slice();
		s.Position(pos);
		byte[] tmp = new byte[JavaMath.Min(s.Remaining(), 512)];
		s.Get(tmp, 0, tmp.Length);
		inf.SetInput(tmp, 0, tmp.Length);
		return tmp.Length;
	}
}
