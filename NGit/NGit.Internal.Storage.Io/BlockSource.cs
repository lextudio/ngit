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

/*
 * Provides content blocks of file.
 * <p>
 * {@code BlockSource} implementations must decide if they will be thread-safe,
 * or not.
 */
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

	/*
	 * Wrap a byte array as a {@code BlockSource}.
	 *
	 * @param content
	 *            input file.
	 * @return block source to read from {@code content}.
	 */
	public static BlockSource From(byte[] content) {
		return new BlockSource_1(content);
	}

	/*
	 * Read from a {@code FileInputStream}.
	 * <p>
	 * The returned {@code BlockSource} is not thread-safe, as it must seek the
	 * file channel to read a block.
	 *
	 * @param in
	 *            the file. The {@code BlockSource} will close {@code in}.
	 * @return wrapper for {@code in}.
	 */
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

	/*
	 * Read from a {@code FileChannel}.
	 * <p>
	 * The returned {@code BlockSource} is not thread-safe, as it must seek the
	 * file channel to read a block.
	 *
	 * @param ch
	 *            the file. The {@code BlockSource} will close {@code ch}.
	 * @return wrapper for {@code ch}.
	 */
	public static BlockSource From(FileChannel ch) {
		return new BlockSource_2(ch);
	}

	/*
	 * Read a block from the file.
	 * <p>
	 * To reduce copying, the returned ByteBuffer should have an accessible
	 * array and {@code arrayOffset() == 0}. The caller will discard the
	 * ByteBuffer and directly use the backing array.
	 *
	 * @param position
	 *            position of the block in the file, specified in bytes from the
	 *            beginning of the file.
	 * @param blockSize
	 *            size to read.
	 * @return buffer containing the block content.
	 * @throws java.io.IOException
	 *             if block cannot be read.
	 */
	public abstract ByteBuffer Read(long position, int blockSize);

	/*
	 * Determine the size of the file.
	 *
	 * @return total number of bytes in the file.
	 * @throws java.io.IOException
	 *             if size cannot be obtained.
	 */
	public abstract long Size();

	/*
	 * Advise the {@code BlockSource} a sequential scan is starting.
	 *
	 * @param startPos
	 *            starting position.
	 * @param endPos
	 *            ending position.
	 */
	public virtual void AdviseSequentialRead(long startPos, long endPos) {
		// Do nothing by default.
	}

	public abstract void Close();
}
