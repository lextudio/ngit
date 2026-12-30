/*
 * Copyright (c) 2020, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using BundleWriter = NGit.Transport.BundleWriter;
using CachedPack = NGit.Internal.Storage.Pack.CachedPack;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;

/* Writes {@link DfsRepository} to a Git bundle. */
public class DfsBundleWriter {
	/*
	 * Writes the entire {@link DfsRepository} to a Git bundle.
	 * <p>
	 * This method try to avoid traversing the pack files as much as possible
	 * and dumps all objects as-is to a Git bundle.
	 *
	 * @param pm
	 *            progress monitor
	 * @param os
	 *            Git bundle output
	 * @param db
	 *            repository
	 * @throws IOException
	 *             thrown if the output stream throws one.
	 */
	public static void WriteEntireRepositoryAsBundle(ProgressMonitor pm, OutputStream os, DfsRepository db) {
		BundleWriter bw = new BundleWriter(db);
		db.GetRefDatabase().GetRefs().ForEach(new ConsumerLambda<Ref>((arg0) => bw.Include(arg0)));
		List<CachedPack> packs = new ArrayList<CachedPack>();
		foreach (DfsPackFile p in db.GetObjectDatabase().GetPacks()) {
			packs.Add(new DfsCachedPack(p));
		}
		bw.AddObjectsAsIs(packs);
		bw.WriteBundle(pm, os);
	}

	private DfsBundleWriter() {
	}
}
