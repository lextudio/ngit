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

/// <summary>
/// Tracks multiple open
/// <see cref="ReftableReader"/> instances.
/// </summary>
public class DfsReftableStack : AutoCloseable {
	/// <summary>Opens a stack of tables for reading.</summary>
	/// <param name="ctx">
	/// context to read the tables with. This <c>ctx</c> will be
	///            retained by the stack and each of the table readers.
	/// </param>
	/// <param name="files">the tables to open.</param>
	/// <returns>stack reference to close the tables.</returns>
	/// <exception cref="System.IO.IOException">a table could not be opened</exception>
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

	/// <summary>Get unmodifiable list of DfsRefatble files</summary>
	/// <returns>
	/// unmodifiable list of DfsRefatble files, in the same order the
	///         files were passed to <see cref="DfsReftableStack.Open"/>.
	/// </returns>
	public virtual List<DfsReftable> Files() {
		return Collections.UnmodifiableList<DfsReftable>(files);
	}

	/// <summary>Get unmodifiable list of tables</summary>
	/// <returns>
	/// unmodifiable list of tables, in the same order the files were
	///         passed to <see cref="DfsReftableStack.Open"/>.
	/// </returns>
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
