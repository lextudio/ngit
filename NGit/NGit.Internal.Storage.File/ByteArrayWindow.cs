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

/// <summary>A <see cref="ByteWindow"/> with an underlying byte array for storage.</summary>
internal sealed class ByteArrayWindow : ByteWindow {
	private readonly byte[] array;

	internal ByteArrayWindow(Pack pack, long o, byte[] b) : base(pack, o, b.Length) {
		array = b;
	}

	protected internal override int Copy(int p, byte[] b, int o, int n) {
		n = JavaMath.Min(array.Length - p, n);
		JavaSystem.Arraycopy(array, p, b, o, n);
		return n;
	}

	protected internal override int SetInput(int pos, Inflater inf) {
		int n = array.Length - pos;
		inf.SetInput(array, pos, n);
		return n;
	}

	internal void Crc32(CRC32 @out, long pos, int cnt) {
		@out.Update(array, (int)(pos - start), cnt);
	}

	internal override void Write(PackOutputStream @out, long pos, int cnt) {
		int ptr = (int)(pos - start);
		@out.Write(array, ptr, cnt);
	}

	internal void Check(Inflater inf, byte[] tmp, long pos, int cnt) {
		inf.SetInput(array, (int)(pos - start), cnt);
		while (inf.Inflate(tmp, 0, tmp.Length) > 0) {
			continue;
		}
	}
}
