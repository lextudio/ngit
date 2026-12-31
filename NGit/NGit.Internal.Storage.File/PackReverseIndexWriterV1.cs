/*
 * Copyright (C) 2023, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using IntList = NGit.Util.IntList;
using PackedObjectInfo = NGit.Transport.PackedObjectInfo;

/// <summary>Writes reverse index files following the version 1 format.</summary>
/// <remarks>
/// The file format is specified at
/// https://git-scm.com/docs/pack-format#_pack_rev_files_have_the_format.
/// </remarks>
internal sealed class PackReverseIndexWriterV1 : PackReverseIndexWriter {
	[Sharpen.JavaName("DEFAULT_OID_VERSION")] private const int DefaultOidVersion = PackReverseIndexV1.OidVersionSha1;

	internal PackReverseIndexWriterV1(OutputStream dst) : base(dst) {
	}

	protected internal override void WriteHeader() {
		@out.Write(IPackReverseIndex.Magic);
		dataOutput.WriteInt(IPackReverseIndex.Version1);
		dataOutput.WriteInt(DefaultOidVersion);
	}

	protected internal override void WriteBody<T0_>(List<T0_> objectsByIndexPos) {
		IntList positionsByOffset = IntList.FilledWithRange(0, objectsByIndexPos.Size());
		positionsByOffset.Sort(new PackReverseIndexWriterV1.IndexPositionsByOffsetComparator(Collections.ListOf<PackedObjectInfo>(objectsByIndexPos)));
		for (int i = 0; i < positionsByOffset.Size(); i++) {
			int indexPosition = positionsByOffset.Get(i);
			dataOutput.WriteInt(indexPosition);
		}
	}

	internal class IndexPositionsByOffsetComparator : IntList.IIntComparator {
		internal List<PackedObjectInfo> objectsByIndexPos;

		internal IndexPositionsByOffsetComparator(List<PackedObjectInfo> objectsByIndexPos) {
			this.objectsByIndexPos = objectsByIndexPos;
		}

		public virtual int Compare(int firstIndexPosition, int secondIndexPosition) {
			return Long.Compare(GetOffset(firstIndexPosition), GetOffset(secondIndexPosition));
		}

		internal long GetOffset(int indexPosition) {
			return objectsByIndexPos.Get(indexPosition).Offset;
		}
	}
}
