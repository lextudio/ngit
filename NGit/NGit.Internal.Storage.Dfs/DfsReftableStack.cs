/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using ReftableReader = NGit.Internal.Storage.Reftable.ReftableReader;

/*
 * Tracks multiple open
 * {@link org.eclipse.jgit.internal.storage.reftable.ReftableReader} instances.
 */
public class DfsReftableStack : AutoCloseable {
	/*
	 * Opens a stack of tables for reading.
	 *
	 * @param ctx
	 *            context to read the tables with. This {@code ctx} will be
	 *            retained by the stack and each of the table readers.
	 * @param files
	 *            the tables to open.
	 * @return stack reference to close the tables.
	 * @throws java.io.IOException
	 *             a table could not be opened
	 */
	public static DfsReftableStack Open(DfsReader ctx, List<DfsReftable> files) {
		DfsReftableStack stack = new DfsReftableStack(files.Size());
		bool close = true;
		try {
			foreach (DfsReftable t in files) {
				stack.files.Add(t);
				stack.tables.Add(t.Open(ctx));
			}
			close = false;
			return stack;
		}
		finally {
			if (close) {
				stack.Close();
			}
		}
	}

	private readonly List<DfsReftable> files;

	private readonly List<ReftableReader> tables;

	private DfsReftableStack(int tableCnt) {
		this.files = new ArrayList<DfsReftable>(tableCnt);
		this.tables = new ArrayList<ReftableReader>(tableCnt);
	}

	/*
	 * Get unmodifiable list of DfsRefatble files
	 *
	 * @return unmodifiable list of DfsRefatble files, in the same order the
	 *         files were passed to {@link #open(DfsReader, List)}.
	 */
	public virtual List<DfsReftable> Files() {
		return Collections.UnmodifiableList<DfsReftable>(files);
	}

	/*
	 * Get unmodifiable list of tables
	 *
	 * @return unmodifiable list of tables, in the same order the files were
	 *         passed to {@link #open(DfsReader, List)}.
	 */
	public virtual List<ReftableReader> Readers() {
		return Collections.UnmodifiableList<ReftableReader>(tables);
	}

	public virtual void Close() {
		foreach (ReftableReader t in tables) {
			try {
				t.Close();
			}
			catch (System.IO.IOException e) {
				// Ignore close failures.
			}
		}
	}
}
