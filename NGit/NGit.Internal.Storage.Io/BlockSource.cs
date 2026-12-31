/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Io;

using Sharpen;

/// <summary>Provides content blocks of file.</summary>
/// <remarks>
/// <c>BlockSource</c> implementations must decide if they will be thread-safe,
/// or not.
/// </remarks>
public abstract class BlockSource : AutoCloseable {
	internal sealed class BlockSource_1 : BlockSource {
		internal BlockSource_1(byte[] val_content) {
			this.val_content = val_content;
		}

		public override ByteBuffer Read(long pos, int cnt) {
			ByteBuffer buf = ByteBuffer.Allocate(cnt);
			if (pos < val_content.Length) {
				int p = (int)pos;
				int n = JavaMath.Min(cnt, val_content.Length - p);
				buf.Put(val_content, p, n);
			}
			return buf;
		}

		public override long Size() {
			return val_content.Length;
		}

		public override void Close() {
			// Do nothing.
		}

		internal readonly byte[] val_content;
	}

	/// <summary>Wrap a byte array as a <c>BlockSource</c>.</summary>
	/// <param name="content">input file.</param>
	/// <returns>block source to read from <c>content</c>.</returns>
	public static BlockSource From(byte[] content) {
		return new BlockSource_1(content);
	}

	/// <summary>Read from a <c>FileInputStream</c>.</summary>
	/// <param name="in">the file. The <c>BlockSource</c> will close <c>in</c>.</param>
	/// <returns>wrapper for <c>in</c>.</returns>
	/// <remarks>
	/// The returned <c>BlockSource</c> is not thread-safe, as it must seek the
	/// file channel to read a block.
	/// </remarks>
	public static BlockSource From(FileInputStream @in) {
		return From(@in.GetChannel());
	}

	internal sealed class BlockSource_2 : BlockSource {
		internal BlockSource_2(FileChannel val_ch) {
			this.val_ch = val_ch;
		}

		public override ByteBuffer Read(long pos, int blockSize) {
			ByteBuffer b = ByteBuffer.Allocate(blockSize);
			val_ch.Position(pos);
			int n;
			do {
				n = val_ch.Read(b);
			} while (n > 0 && b.Position() < blockSize);
			return b;
		}

		public override long Size() {
			return val_ch.Size();
		}

		public override void Close() {
			try {
				val_ch.Close();
			}
			catch (System.IO.IOException e) {
				// Ignore close failures of read-only files.
			}
		}

		internal readonly FileChannel val_ch;
	}

	/// <summary>Read from a <c>FileChannel</c>.</summary>
	/// <param name="ch">the file. The <c>BlockSource</c> will close <c>ch</c>.</param>
	/// <returns>wrapper for <c>ch</c>.</returns>
	/// <remarks>
	/// The returned <c>BlockSource</c> is not thread-safe, as it must seek the
	/// file channel to read a block.
	/// </remarks>
	public static BlockSource From(FileChannel ch) {
		return new BlockSource_2(ch);
	}

	/// <summary>Read a block from the file.</summary>
	/// <param name="position">
	/// position of the block in the file, specified in bytes from the
	///            beginning of the file.
	/// </param>
	/// <param name="blockSize">size to read.</param>
	/// <returns>buffer containing the block content.</returns>
	/// <exception cref="System.IO.IOException">if block cannot be read.</exception>
	/// <remarks>
	/// To reduce copying, the returned ByteBuffer should have an accessible
	/// array and <c>arrayOffset() == 0</c>. The caller will discard the
	/// ByteBuffer and directly use the backing array.
	/// </remarks>
	public abstract ByteBuffer Read(long position, int blockSize);

	/// <summary>Determine the size of the file.</summary>
	/// <returns>total number of bytes in the file.</returns>
	/// <exception cref="System.IO.IOException">if size cannot be obtained.</exception>
	public abstract long Size();

	/// <summary>Advise the <c>BlockSource</c> a sequential scan is starting.</summary>
	/// <param name="startPos">starting position.</param>
	/// <param name="endPos">ending position.</param>
	public virtual void AdviseSequentialRead(long startPos, long endPos) {
		// Do nothing by default.
	}

	public abstract void Close();
}
