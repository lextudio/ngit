/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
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
using JGitText = NGit.Internal.JGitText;
using NB = NGit.Util.NB;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Creates the version 1 (old style) pack table of contents files.</summary>
/// <seealso cref="BasePackIndexWriter"/>
/// <seealso cref="PackIndexV1"/>
internal class PackIndexWriterV1 : BasePackIndexWriter {
	internal static bool CanStore(PackedObjectInfo oe) {
		// We are limited to 4 GB per pack as offset is 32 bit unsigned int.
		//
		return oe.Offset >>> 1 < Integer.MAX_VALUE;
	}

	internal PackIndexWriterV1(OutputStream dst) : base(dst) {
	}

	protected internal override void WriteImpl() {
		WriteFanOutTable();
		foreach (PackedObjectInfo oe in entries) {
			if (!CanStore(oe)) {
				throw new System.IO.IOException(JGitText.Get().packTooLargeForIndexVersion1);
			}
			NB.EncodeInt32(tmp, 0, (int)oe.Offset);
			oe.CopyRawTo(tmp, 4);
			@out.Write(tmp);
		}
		WriteChecksumFooter();
	}
}
