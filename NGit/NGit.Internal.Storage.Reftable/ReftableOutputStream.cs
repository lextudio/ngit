/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using Constants = NGit.Constants;
using CountingOutputStream = NGit.Util.Io.CountingOutputStream;
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using ObjectId = NGit.ObjectId;

/// <summary>Wrapper to assist formatting a reftable to an <c>OutputStream</c>.</summary>
/// <remarks>
/// Internally buffers at block size boundaries, flushing only complete blocks to
/// the <c>OutputStream</c>.
/// </remarks>
internal class ReftableOutputStream : OutputStream {
	private readonly byte[] tmp = new byte[10];

	private readonly CountingOutputStream @out;

	private readonly bool alignBlocks;

	private Deflater deflater;

	private DeflaterOutputStream compressor;

	private int blockType;

	private int blockSize;

	private int blockStart;

	private byte[] blockBuf;

	private int cur;

	private long paddingUsed;

	internal ReftableOutputStream(OutputStream os, int bs, bool align) {
		blockSize = bs;
		blockBuf = new byte[bs];
		alignBlocks = align;
		@out = new CountingOutputStream(os);
	}

	internal virtual void SetBlockSize(int bs) {
		blockSize = bs;
	}

	public override void Write(int b) {
		EnsureBytesAvailableInBlockBuf(1);
		blockBuf[cur++] = (byte)b;
	}

	public override void Write(byte[] b, int off, int cnt) {
		EnsureBytesAvailableInBlockBuf(cnt);
		JavaSystem.Arraycopy(b, off, blockBuf, cur, cnt);
		cur += cnt;
	}

	internal virtual int BytesWrittenInBlock() {
		return cur;
	}

	internal virtual int BytesAvailableInBlock() {
		return blockSize - cur;
	}

	internal virtual long PaddingUsed() {
		return paddingUsed;
	}

	/// <summary>Get size</summary>
	/// <returns>bytes flushed; excludes <c>bytesWrittenInBlock()</c>.</returns>
	internal virtual long Size() {
		return @out.Count;
	}

	internal static int ComputeVarintSize(long val) {
		int n = 1;
		for (; (val >>>= 7) != 0; n++) {
			val--;
		}
		return n;
	}

	internal virtual void WriteVarint(long val) {
		int n = tmp.Length;
		tmp[--n] = (byte)(val & 0x7f);
		while ((val >>>= 7) != 0) {
			tmp[--n] = (byte)(0x80 | (--val & 0x7F));
		}
		Write(tmp, n, tmp.Length - n);
	}

	internal virtual void WriteInt16(int val) {
		EnsureBytesAvailableInBlockBuf(2);
		NB.EncodeInt16(blockBuf, cur, val);
		cur += 2;
	}

	internal virtual void WriteInt24(int val) {
		EnsureBytesAvailableInBlockBuf(3);
		NB.EncodeInt24(blockBuf, cur, val);
		cur += 3;
	}

	internal virtual void WriteId(ObjectId id) {
		EnsureBytesAvailableInBlockBuf(Constants.OBJECT_ID_LENGTH);
		id.CopyRawTo(blockBuf, cur);
		cur += Constants.OBJECT_ID_LENGTH;
	}

	internal virtual void WriteVarintString(string s) {
		WriteVarintString(s.GetBytes(StandardCharsets.UTF_8));
	}

	internal virtual void WriteVarintString(byte[] msg) {
		WriteVarint(msg.Length);
		Write(msg, 0, msg.Length);
	}

	private void EnsureBytesAvailableInBlockBuf(int cnt) {
		if (cur + cnt > blockBuf.Length) {
			int n = JavaMath.Max(cur + cnt, blockBuf.Length * 2);
			blockBuf = Arrays.CopyOf(blockBuf, n);
		}
	}

	internal virtual void FlushFileHeader() {
		if (cur == ReftableConstants.FILE_HEADER_LEN && @out.Count == 0) {
			@out.Write(blockBuf, 0, cur);
			cur = 0;
		}
	}

	internal virtual void BeginBlock(byte type) {
		blockType = (sbyte)type;
		blockStart = cur;
		cur += 4;
		// reserve space for 4-byte block header.
	}

	internal virtual void FlushBlock() {
		if (cur > blockSize && blockType != (sbyte)ReftableConstants.INDEX_BLOCK_TYPE) {
			throw new System.IO.IOException(JGitText.Get().overflowedReftableBlock);
		}
		NB.EncodeInt32(blockBuf, blockStart, (blockType << 24) | cur);
		if (blockType == (sbyte)ReftableConstants.LOG_BLOCK_TYPE) {
			// Log blocks are deflated after the block header.
			@out.Write(blockBuf, 0, 4);
			if (deflater != null) {
				deflater.Reset();
			}
			else {
				deflater = new Deflater(Deflater.BEST_COMPRESSION);
				compressor = new DeflaterOutputStream(@out, deflater);
			}
			compressor.Write(blockBuf, 4, cur - 4);
			compressor.Finish();
		}
		else {
			// Other blocks are uncompressed.
			@out.Write(blockBuf, 0, cur);
		}
		cur = 0;
		blockType = 0;
		blockStart = 0;
	}

	internal virtual void PadBetweenBlocksToNextBlock() {
		if (alignBlocks) {
			long m = Size() % blockSize;
			if (m > 0) {
				int pad = blockSize - (int)m;
				EnsureBytesAvailableInBlockBuf(pad);
				Arrays.Fill(blockBuf, 0, pad, unchecked((byte)(0)));
				@out.Write(blockBuf, 0, pad);
				paddingUsed += pad;
			}
		}
	}

	internal virtual int EstimatePadBetweenBlocks(int currentBlockSize) {
		if (alignBlocks) {
			long m = (Size() + currentBlockSize) % blockSize;
			return m > 0 ? blockSize - (int)m : 0;
		}
		return 0;
	}

	internal virtual void FinishFile() {
		// File footer doesn't need patching for the block start.
		// Just flush what has been buffered.
		@out.Write(blockBuf, 0, cur);
		cur = 0;
		if (deflater != null) {
			deflater.End();
		}
	}
}
