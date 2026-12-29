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
	internal static readonly byte[] FILE_HEADER_MAGIC = new byte[] { unchecked((byte)('R')), unchecked((byte)('E')), unchecked((byte)('F')), unchecked((byte)('T')) };

	internal const byte VERSION_1 = unchecked((byte)(1));

	internal const int FILE_HEADER_LEN = 24;

	internal const int FILE_FOOTER_LEN = 68;

	internal const byte FILE_BLOCK_TYPE = unchecked((byte)('R'));

	internal const byte REF_BLOCK_TYPE = unchecked((byte)('r'));

	internal const byte OBJ_BLOCK_TYPE = unchecked((byte)('o'));

	internal const byte LOG_BLOCK_TYPE = unchecked((byte)('g'));

	internal const byte INDEX_BLOCK_TYPE = unchecked((byte)('i'));

	internal const int VALUE_NONE = 0x0;

	internal const int VALUE_1ID = 0x1;

	internal const int VALUE_2ID = 0x2;

	internal const int VALUE_SYMREF = 0x3;

	internal const int VALUE_TYPE_MASK = 0x7;

	internal const int LOG_NONE = 0x0;

	internal const int LOG_DATA = 0x1;

	internal const int MAX_BLOCK_SIZE = (1 << 24) - 1;

	internal const int MAX_RESTARTS = 65535;

	internal static bool IsFileHeaderMagic(byte[] buf, int o, int n) {
		return (n - o) >= FILE_HEADER_MAGIC.Length && buf[o + 0] == FILE_HEADER_MAGIC[0] && buf[o + 1] == FILE_HEADER_MAGIC[1] && buf[o + 2] == FILE_HEADER_MAGIC[2] && buf[o + 3] == FILE_HEADER_MAGIC[3];
	}

	internal static long ReverseUpdateIndex(long time) {
		return unchecked((long)0xffffffffffffffffUL) - time;
	}

	private ReftableConstants() {
	}
}
