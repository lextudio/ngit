/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using ObjectId = NGit.ObjectId;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

internal class LocalObjectRepresentation : StoredObjectRepresentation {
	internal sealed class LocalObjectRepresentation_1 : LocalObjectRepresentation {
		internal LocalObjectRepresentation_1() {
		}

		public override int GetFormat() {
			return StoredObjectRepresentation.PACK_WHOLE;
		}

		public override bool WasDeltaAttempted() {
			return true;
		}
	}

	internal static LocalObjectRepresentation NewWhole(Pack pack, long offset, long length) {
		LocalObjectRepresentation r = new LocalObjectRepresentation_1();
		r.pack = pack;
		r.offset = offset;
		r.length = length;
		return r;
	}

	internal static LocalObjectRepresentation NewDelta(Pack pack, long offset, long length, ObjectId @base) {
		LocalObjectRepresentation r = new LocalObjectRepresentation.Delta();
		r.pack = pack;
		r.offset = offset;
		r.length = length;
		r.baseId = @base;
		return r;
	}

	internal static LocalObjectRepresentation NewDelta(Pack pack, long offset, long length, long @base) {
		LocalObjectRepresentation r = new LocalObjectRepresentation.Delta();
		r.pack = pack;
		r.offset = offset;
		r.length = length;
		r.baseOffset = @base;
		return r;
	}

	internal Pack pack;

	internal long offset;

	internal long length;

	private long baseOffset;

	private ObjectId baseId;

	public override int GetWeight() {
		return (int)JavaMath.Min(length, Integer.MAX_VALUE);
	}

	public override ObjectId GetDeltaBase() {
		if (baseId == null && GetFormat() == StoredObjectRepresentation.PACK_DELTA) {
			try {
				baseId = pack.FindObjectForOffset(baseOffset);
			}
			catch (System.IO.IOException error) {
				return null;
			}
		}
		return baseId;
	}

	internal sealed class Delta : LocalObjectRepresentation {
		public override int GetFormat() {
			return StoredObjectRepresentation.PACK_DELTA;
		}

		public override bool WasDeltaAttempted() {
			return true;
		}
	}
}
