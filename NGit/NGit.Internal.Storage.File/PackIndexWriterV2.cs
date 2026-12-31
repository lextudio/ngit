/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using NB = NGit.Util.NB;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Creates the version 2 pack table of contents files.</summary>
/// <seealso cref="BasePackIndexWriter"/>
/// <seealso cref="PackIndexV2"/>
internal class PackIndexWriterV2 : BasePackIndexWriter {
	[Sharpen.JavaName("MAX_OFFSET_32")] private const int MaxOffset32 = 0x7fffffff;

	[Sharpen.JavaName("IS_OFFSET_64")] private const int IsOffset64 = unchecked((int)0x80000000);

	internal PackIndexWriterV2(OutputStream dst) : base(dst) {
	}

	protected internal override void WriteImpl() {
		WriteTOC(2);
		WriteFanOutTable();
		WriteObjectNames();
		WriteCRCs();
		WriteOffset32();
		WriteOffset64();
		WriteChecksumFooter();
	}

	private void WriteObjectNames() {
		foreach (PackedObjectInfo oe in entries) {
			oe.CopyRawTo(@out);
		}
	}

	private void WriteCRCs() {
		foreach (PackedObjectInfo oe in entries) {
			NB.EncodeInt32(tmp, 0, oe.CRC);
			@out.Write(tmp, 0, 4);
		}
	}

	private void WriteOffset32() {
		int o64 = 0;
		foreach (PackedObjectInfo oe in entries) {
			long o = oe.Offset;
			if (o <= MaxOffset32) {
				NB.EncodeInt32(tmp, 0, (int)o);
			}
			else {
				NB.EncodeInt32(tmp, 0, IsOffset64 | o64++);
			}
			@out.Write(tmp, 0, 4);
		}
	}

	private void WriteOffset64() {
		foreach (PackedObjectInfo oe in entries) {
			long o = oe.Offset;
			if (MaxOffset32 < o) {
				NB.EncodeInt64(tmp, 0, o);
				@out.Write(tmp, 0, 8);
			}
		}
	}
}
