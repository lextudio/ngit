/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackOutputStream = NGit.Internal.Storage.Pack.PackOutputStream;
using StoredObjectRepresentation = NGit.Internal.Storage.Pack.StoredObjectRepresentation;

internal class LocalCachedPack : CachedPack {
	private readonly ObjectDirectory odb;

	private readonly string[] packNames;

	private Pack[] packs;

	internal LocalCachedPack(ObjectDirectory odb, List<string> packNames) {
		this.odb = odb;
		this.packNames = packNames.ToArray<string>(new string[0]);
	}

	internal LocalCachedPack(List<Pack> packs) {
		odb = null;
		packNames = null;
		this.packs = packs.ToArray<Pack>(new Pack[0]);
	}

	public override long GetObjectCount() {
		long cnt = 0;
		foreach (Pack pack in GetPacks()) {
			cnt += pack.GetObjectCount();
		}
		return cnt;
	}

	internal virtual void CopyAsIs(PackOutputStream @out, WindowCursor wc) {
		foreach (Pack pack in GetPacks()) {
			pack.CopyPackAsIs(@out, wc);
		}
	}

	public override bool HasObject(ObjectToPack obj, StoredObjectRepresentation rep) {
		try {
			LocalObjectRepresentation local = (LocalObjectRepresentation)rep;
			foreach (Pack pack in GetPacks()) {
				if (local.pack == pack) {
					return true;
				}
			}
			return false;
		}
		catch (System.IO.FileNotFoundException packGone) {
			return false;
		}
	}

	private Pack[] GetPacks() {
		if (packs == null) {
			Pack[] p = new Pack[packNames.Length];
			for (int i = 0; i < packNames.Length; i++) {
				p[i] = GetPackFile(packNames[i]);
			}
			packs = p;
		}
		return packs;
	}

	private Pack GetPackFile(string packName) {
		foreach (Pack pack in odb.GetPacks()) {
			if (packName.Equals(pack.GetPackName())) {
				return pack;
			}
		}
		throw new System.IO.FileNotFoundException(GetPackFilePath(packName));
	}

	private string GetPackFilePath(string packName) {
		File packDir = odb.GetPackDirectory();
		return (new PackFile(packDir, packName, PackExt.PACK)).GetPath();
	}
}
