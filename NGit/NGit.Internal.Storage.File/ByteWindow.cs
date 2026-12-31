/*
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

/// <summary>A window of data currently stored within a cache.</summary>
/// <remarks>
/// All bytes in the window can be assumed to be "immediately available", that is
/// they are very likely already in memory, unless the operating system's memory
/// is very low and has paged part of this process out to disk. Therefore copying
/// bytes from a window is very inexpensive.
/// </remarks>
internal abstract class ByteWindow {
	protected internal readonly Pack pack;

	protected internal readonly long start;

	protected internal readonly long end;

	/// <summary>Constructor for ByteWindow.</summary>
	/// <param name="p">a <see cref="Pack"/>.</param>
	/// <param name="s">where the byte window starts in the pack file</param>
	/// <param name="n">size of the byte window</param>
	protected internal ByteWindow(Pack p, long s, int n) {
		pack = p;
		start = s;
		end = start + n;
	}

	internal int Size() {
		return (int)(end - start);
	}

	internal bool Contains(Pack neededPack, long neededPos) {
		return pack == neededPack && start <= neededPos && neededPos < end;
	}

	/// <summary>Copy bytes from the window to a caller supplied buffer.</summary>
	/// <param name="pos">offset within the file to start copying from.</param>
	/// <param name="dstbuf">destination buffer to copy into.</param>
	/// <param name="dstoff">offset within <c>dstbuf</c> to start copying into.</param>
	/// <param name="cnt">
	/// number of bytes to copy. This value may exceed the number of
	///            bytes remaining in the window starting at offset
	///            <c>pos</c>.
	/// </param>
	/// <returns>
	/// number of bytes actually copied; this may be less than
	///         <c>cnt</c> if <c>cnt</c> exceeded the number of
	///         bytes available.
	/// </returns>
	internal int Copy(long pos, byte[] dstbuf, int dstoff, int cnt) {
		return Copy((int)(pos - start), dstbuf, dstoff, cnt);
	}

	/// <summary>Copy bytes from the window to a caller supplied buffer.</summary>
	/// <param name="pos">offset within the window to start copying from.</param>
	/// <param name="dstbuf">destination buffer to copy into.</param>
	/// <param name="dstoff">offset within <c>dstbuf</c> to start copying into.</param>
	/// <param name="cnt">
	/// number of bytes to copy. This value may exceed the number of
	///            bytes remaining in the window starting at offset
	///            <c>pos</c>.
	/// </param>
	/// <returns>
	/// number of bytes actually copied; this may be less than
	///         <c>cnt</c> if <c>cnt</c> exceeded the number of
	///         bytes available.
	/// </returns>
	protected internal abstract int Copy(int pos, byte[] dstbuf, int dstoff, int cnt);

	internal abstract void Write(PackOutputStream @out, long pos, int cnt);

	internal int SetInput(long pos, Inflater inf) {
		return SetInput((int)(pos - start), inf);
	}

	/// <summary>Set the input</summary>
	/// <param name="pos">position</param>
	/// <param name="inf">an <c>java.util.zip.Inflater</c> object.</param>
	/// <returns>size of the byte window</returns>
	/// <remarks>Throws <c>java.util.zip.DataFormatException</c> if any.</remarks>
	protected internal abstract int SetInput(int pos, Inflater inf);
}
