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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;

/// <summary>Writes <see cref="DfsRepository"/> to a Git bundle.</summary>
public class DfsBundleWriter {
	/// <summary>Writes the entire <see cref="DfsRepository"/> to a Git bundle.</summary>
	/// <param name="pm">progress monitor</param>
	/// <param name="os">Git bundle output</param>
	/// <param name="db">repository</param>
	/// <exception cref="System.IO.IOException">thrown if the output stream throws one.</exception>
	/// <remarks>
	/// This method try to avoid traversing the pack files as much as possible
	/// and dumps all objects as-is to a Git bundle.
	/// </remarks>
	public static void WriteEntireRepositoryAsBundle(IProgressMonitor pm, OutputStream os, DfsRepository db) {
		BundleWriter bw = new BundleWriter(db);
		db.RefDatabase.GetRefs().ForEach(new ConsumerLambda<IRef>((arg0) => bw.Include(arg0)));
		List<CachedPack> packs = new ArrayList<CachedPack>();
		foreach (DfsPackFile p in db.ObjectDatabase.Packs) {
			packs.Add(new DfsCachedPack(p));
		}
		bw.AddObjectsAsIs(packs);
		bw.WriteBundle(pm, os);
	}

	private DfsBundleWriter() {
	}
}
