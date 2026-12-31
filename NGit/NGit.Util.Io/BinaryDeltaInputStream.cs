/*
 * Copyright (C) 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>An <c>InputStream</c> that applies a binary delta to a base on the fly.</summary>
/// <remarks>
/// <para>
/// Delta application to a base needs random access to the base data. The delta
/// is expressed as a sequence of copy and insert instructions. A copy
/// instruction has the form "COPY fromOffset length" and says "copy length bytes
/// from the base, starting at offset fromOffset, to the result". An insert
/// instruction has the form "INSERT length" followed by length bytes and says
/// "copy the next length bytes from the delta to the result".
/// </para>
/// <para>
/// These instructions are generated using a content-defined chunking algorithm
/// (currently C git uses the standard Rabin variant; but there are others that
/// could be used) that identifies equal chunks. It is entirely possible that a
/// later copy instruction has a fromOffset that is before the fromOffset of an
/// earlier copy instruction.
/// </para>
/// <para>
/// This makes it impossible to stream the base.
/// </para>
/// <para>
/// JGit is limited to 2GB maximum size for the base since array indices are
/// signed 32bit values.</para>
/// </remarks>
public class BinaryDeltaInputStream : InputStream {
	private readonly byte[] @base;

	private readonly InputStream delta;

	private long resultLength;

	private long toDeliver = -1;

	private int fromBase;

	private int fromDelta;

	private int baseOffset = -1;

	/// <summary>
	/// Creates a new <see cref="BinaryDeltaInputStream"/> that applies <c>delta</c>
	/// to <c>base</c>.
	/// </summary>
	/// <param name="base">data to apply the delta to</param>
	/// <param name="delta"><c>InputStream</c> delivering the delta to apply</param>
	public BinaryDeltaInputStream(byte[] @base, InputStream delta) {
		this.@base = @base;
		this.delta = delta;
	}

	public override int Read() {
		int b = ReadNext();
		if (b >= 0) {
			toDeliver--;
		}
		return b;
	}

	public override int Read(byte[] b, int off, int len) {
		return base.Read(b, off, len);
	}

	private void Initialize() {
		long baseSize = ReadVarInt(delta);
		if (baseSize > Integer.MAX_VALUE || baseSize < 0 || (int)baseSize != @base.Length) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().binaryDeltaBaseLengthMismatch, Integer.ValueOf(@base.Length), Long.ValueOf(baseSize)));
		}
		resultLength = ReadVarInt(delta);
		if (resultLength < 0) {
			throw new StreamCorruptedException(JGitText.Get().binaryDeltaInvalidResultLength);
		}
		toDeliver = resultLength;
		baseOffset = 0;
	}

	private int ReadNext() {
		if (baseOffset < 0) {
			Initialize();
		}
		if (fromBase > 0) {
			fromBase--;
			return @base[baseOffset++] & 0xFF;
		}
		else if (fromDelta > 0) {
			fromDelta--;
			return delta.Read();
		}
		int command = delta.Read();
		if (command < 0) {
			return -1;
		}
		if ((command & 0x80) != 0) {
			// Decode offset and length to read from base
			long copyOffset = 0;
			for (int i = 1, shift = 0; i < 0x10; i *= 2, shift += 8) {
				if ((command & i) != 0) {
					copyOffset |= ((long)Next(delta)) << shift;
				}
			}
			int copySize = 0;
			for (int i = 0x10, shift = 0; i < 0x80; i *= 2, shift += 8) {
				if ((command & i) != 0) {
					copySize |= Next(delta) << shift;
				}
			}
			if (copySize == 0) {
				copySize = 0x10000;
			}
			if (copyOffset > @base.Length - copySize) {
				throw new StreamCorruptedException(MessageFormat.Format(JGitText.Get().binaryDeltaInvalidOffset, Long.ValueOf(copyOffset), Integer.ValueOf(copySize)));
			}
			baseOffset = (int)copyOffset;
			fromBase = copySize;
			return ReadNext();
		}
		else if (command != 0) {
			// The next 'command' bytes come from the delta
			fromDelta = command - 1;
			return delta.Read();
		}
		else {
			// Zero is reserved
			throw new StreamCorruptedException(JGitText.Get().unsupportedCommand0);
		}
	}

	private int Next(InputStream @in) {
		int b = @in.Read();
		if (b < 0) {
			throw new System.IO.EndOfStreamException();
		}
		return b;
	}

	private long ReadVarInt(InputStream @in) {
		long val = 0;
		int shift = 0;
		int b;
		do {
			b = Next(@in);
			val |= ((long)(b & 0x7f)) << shift;
			shift += 7;
		} while ((b & 0x80) != 0);
		return val;
	}

	/// <summary>Tells the expected size of the final result.</summary>
	/// <value>the size</value>
	/// <exception cref="System.IO.IOException">if the size cannot be determined from <c>delta</c></exception>
	public virtual long ExpectedResultSize {
		get {
			if (baseOffset < 0) {
				Initialize();
			}
			return resultLength;
		}
	}

	/// <summary>
	/// Tells whether the delta has been fully consumed, and the expected number
	/// of bytes for the combined result have been read from this
	/// <see cref="BinaryDeltaInputStream"/>.
	/// </summary>
	/// <returns>whether delta application was successful</returns>
	public virtual bool IsFullyConsumed() {
		try {
			return toDeliver == 0 && delta.Read() < 0;
		}
		catch (System.IO.IOException e) {
			return toDeliver == 0;
		}
	}

	public override void Close() {
		delta.Close();
	}
}
