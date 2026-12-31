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

internal class ReftableConstants {
	[Sharpen.JavaName("FILE_HEADER_MAGIC")] internal static readonly byte[] FileHeaderMagic = new byte[] { unchecked((byte)('R')), unchecked((byte)('E')), unchecked((byte)('F')), unchecked((byte)('T')) };

	[Sharpen.JavaName("VERSION_1")] internal const byte Version1 = unchecked((byte)(1));

	[Sharpen.JavaName("FILE_HEADER_LEN")] internal const int FileHeaderLen = 24;

	[Sharpen.JavaName("FILE_FOOTER_LEN")] internal const int FileFooterLen = 68;

	[Sharpen.JavaName("FILE_BLOCK_TYPE")] internal const byte FileBlockType = unchecked((byte)('R'));

	[Sharpen.JavaName("REF_BLOCK_TYPE")] internal const byte RefBlockType = unchecked((byte)('r'));

	[Sharpen.JavaName("OBJ_BLOCK_TYPE")] internal const byte ObjBlockType = unchecked((byte)('o'));

	[Sharpen.JavaName("LOG_BLOCK_TYPE")] internal const byte LogBlockType = unchecked((byte)('g'));

	[Sharpen.JavaName("INDEX_BLOCK_TYPE")] internal const byte IndexBlockType = unchecked((byte)('i'));

	[Sharpen.JavaName("VALUE_NONE")] internal const int ValueNone = 0x0;

	[Sharpen.JavaName("VALUE_1ID")] internal const int Value1id = 0x1;

	[Sharpen.JavaName("VALUE_2ID")] internal const int Value2id = 0x2;

	[Sharpen.JavaName("VALUE_SYMREF")] internal const int ValueSymref = 0x3;

	[Sharpen.JavaName("VALUE_TYPE_MASK")] internal const int ValueTypeMask = 0x7;

	[Sharpen.JavaName("LOG_NONE")] internal const int LogNone = 0x0;

	[Sharpen.JavaName("LOG_DATA")] internal const int LogData = 0x1;

	[Sharpen.JavaName("MAX_BLOCK_SIZE")] internal const int MaxBlockSize = (1 << 24) - 1;

	[Sharpen.JavaName("MAX_RESTARTS")] internal const int MaxRestarts = 65535;

	internal static bool IsFileHeaderMagic(byte[] buf, int o, int n) {
		return (n - o) >= FileHeaderMagic.Length && buf[o + 0] == FileHeaderMagic[0] && buf[o + 1] == FileHeaderMagic[1] && buf[o + 2] == FileHeaderMagic[2] && buf[o + 3] == FileHeaderMagic[3];
	}

	internal static long ReverseUpdateIndex(long time) {
		return unchecked((long)0xffffffffffffffffUL) - time;
	}

	private ReftableConstants() {
	}
}
