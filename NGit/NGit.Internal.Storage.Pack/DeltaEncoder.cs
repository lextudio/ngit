/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Pack;

using Sharpen;
using Constants = NGit.Constants;

/// <summary>
/// Encodes an instruction stream for
/// <see cref="BinaryDelta"/>.
/// </summary>
public class DeltaEncoder {
	/// <summary>Maximum number of bytes to be copied in pack v2 format.</summary>
	/// <remarks>
	/// Historical limitations have this at 64k, even though current delta
	/// decoders recognize larger copy instructions.
	/// </remarks>
	[Sharpen.JavaName("MAX_V2_COPY")] private const int MaxV2Copy = 0x10000;

	/*
	 * Maximum number of bytes to be copied in pack v3 format.
	 *
	 * Current delta decoders can recognize a copy instruction with a count that
	 * is this large, but the historical limitation of {@link MAX_V2_COPY} is
	 * still used.
	 */
	// private static final int MAX_V3_COPY = (0xff << 16) | (0xff << 8) | 0xff;
	/// <summary>Maximum number of bytes used by a copy instruction.</summary>
	[Sharpen.JavaName("MAX_COPY_CMD_SIZE")] private const int MaxCopyCmdSize = 8;

	/// <summary>Maximum length that an insert command can encode at once.</summary>
	[Sharpen.JavaName("MAX_INSERT_DATA_SIZE")] private const int MaxInsertDataSize = 127;

	private readonly OutputStream @out;

	private readonly byte[] buf = new byte[MaxCopyCmdSize * 4];

	private readonly int limit;

	private int size;

	/// <summary>Create an encoder with no upper bound on the instruction stream size.</summary>
	/// <param name="out">buffer to store the instructions written.</param>
	/// <param name="baseSize">size of the base object, in bytes.</param>
	/// <param name="resultSize">
	/// size of the resulting object, after applying this instruction
	///            stream to the base object, in bytes.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the output buffer cannot store the instruction stream's
	///             header with the size fields.
	/// </exception>
	public DeltaEncoder(OutputStream @out, long baseSize, long resultSize) : this(@out, baseSize, resultSize, 0) {
	}

	/// <summary>Create an encoder with an upper limit on the instruction size.</summary>
	/// <param name="out">buffer to store the instructions written.</param>
	/// <param name="baseSize">size of the base object, in bytes.</param>
	/// <param name="resultSize">
	/// size of the resulting object, after applying this instruction
	///            stream to the base object, in bytes.
	/// </param>
	/// <param name="limit">
	/// maximum number of bytes to write to the out buffer declaring
	///            the stream is over limit and should be discarded. May be 0 to
	///            specify an infinite limit.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the output buffer cannot store the instruction stream's
	///             header with the size fields.
	/// </exception>
	public DeltaEncoder(OutputStream @out, long baseSize, long resultSize, int limit) {
		this.@out = @out;
		this.limit = limit;
		WriteVarint(baseSize);
		WriteVarint(resultSize);
	}

	private void WriteVarint(long sz) {
		int p = 0;
		while (sz >= 0x80) {
			buf[p++] = (byte)(0x80 | (((int)sz) & 0x7f));
			sz >>>= 7;
		}
		buf[p++] = (byte)(((int)sz) & 0x7f);
		size += p;
		if (limit == 0 || size < limit) {
			@out.Write(buf, 0, p);
		}
	}

	/// <summary>Get current size of the delta stream, in bytes.</summary>
	/// <value>current size of the delta stream, in bytes.</value>
	public virtual int Size => size;

	/// <summary>Insert a literal string of text, in UTF-8 encoding.</summary>
	/// <param name="text">the string to insert.</param>
	/// <returns>
	/// true if the insert fits within the limit; false if the insert
	///         would cause the instruction stream to exceed the limit.
	/// </returns>
	/// <exception cref="System.IO.IOException">the instruction buffer can't store the instructions.</exception>
	public virtual bool Insert(string text) {
		return Insert(Constants.Encode(text));
	}

	/// <summary>Insert a literal binary sequence.</summary>
	/// <param name="text">the binary to insert.</param>
	/// <returns>
	/// true if the insert fits within the limit; false if the insert
	///         would cause the instruction stream to exceed the limit.
	/// </returns>
	/// <exception cref="System.IO.IOException">the instruction buffer can't store the instructions.</exception>
	public virtual bool Insert(byte[] text) {
		return Insert(text, 0, text.Length);
	}

	/// <summary>Insert a literal binary sequence.</summary>
	/// <param name="text">the binary to insert.</param>
	/// <param name="off">offset within <c>text</c> to start copying from.</param>
	/// <param name="cnt">number of bytes to insert.</param>
	/// <returns>
	/// true if the insert fits within the limit; false if the insert
	///         would cause the instruction stream to exceed the limit.
	/// </returns>
	/// <exception cref="System.IO.IOException">the instruction buffer can't store the instructions.</exception>
	public virtual bool Insert(byte[] text, int off, int cnt) {
		if (cnt <= 0) {
			return true;
		}
		if (limit != 0) {
			int hdrs = cnt / MaxInsertDataSize;
			if (cnt % MaxInsertDataSize != 0) {
				hdrs++;
			}
			if (limit < size + hdrs + cnt) {
				return false;
			}
		}
		do {
			int n = JavaMath.Min(MaxInsertDataSize, cnt);
			@out.Write((sbyte)((byte)n));
			@out.Write(text, off, n);
			off += n;
			cnt -= n;
			size += 1 + n;
		} while (0 < cnt);
		return true;
	}

	/// <summary>Create a copy instruction to copy from the base object.</summary>
	/// <param name="offset">
	/// position in the base object to copy from. This is absolute,
	///            from the beginning of the base.
	/// </param>
	/// <param name="cnt">number of bytes to copy.</param>
	/// <returns>
	/// true if the copy fits within the limit; false if the copy
	///         would cause the instruction stream to exceed the limit.
	/// </returns>
	/// <exception cref="System.IO.IOException">the instruction buffer cannot store the instructions.</exception>
	public virtual bool Copy(long offset, int cnt) {
		if (cnt == 0) {
			return true;
		}
		int p = 0;
		// We cannot encode more than MAX_V2_COPY bytes in a single
		// command, so encode that much and start a new command.
		// This limit is imposed by the pack file format rules.
		//
		while (MaxV2Copy < cnt) {
			p = EncodeCopy(p, offset, MaxV2Copy);
			offset += MaxV2Copy;
			cnt -= MaxV2Copy;
			if (buf.Length < p + MaxCopyCmdSize) {
				if (limit != 0 && limit < size + p) {
					return false;
				}
				@out.Write(buf, 0, p);
				size += p;
				p = 0;
			}
		}
		p = EncodeCopy(p, offset, cnt);
		if (limit != 0 && limit < size + p) {
			return false;
		}
		@out.Write(buf, 0, p);
		size += p;
		return true;
	}

	private int EncodeCopy(int p, long offset, int cnt) {
		int cmd = 0x80;
		int cmdPtr = p++;
		// save room for the command
		byte b;
		if ((b = (byte)(offset & 0xff)) != 0) {
			cmd |= 0x01;
			buf[p++] = b;
		}
		if ((b = (byte)((offset >>> 8) & 0xff)) != 0) {
			cmd |= 0x02;
			buf[p++] = b;
		}
		if ((b = (byte)((offset >>> 16) & 0xff)) != 0) {
			cmd |= 0x04;
			buf[p++] = b;
		}
		if ((b = (byte)((offset >>> 24) & 0xff)) != 0) {
			cmd |= 0x08;
			buf[p++] = b;
		}
		if (cnt != MaxV2Copy) {
			if ((b = (byte)(cnt & 0xff)) != 0) {
				cmd |= 0x10;
				buf[p++] = b;
			}
			if ((b = (byte)((cnt >>> 8) & 0xff)) != 0) {
				cmd |= 0x20;
				buf[p++] = b;
			}
			if ((b = (byte)((cnt >>> 16) & 0xff)) != 0) {
				cmd |= 0x40;
				buf[p++] = b;
			}
		}
		buf[cmdPtr] = (byte)cmd;
		return p;
	}
}
