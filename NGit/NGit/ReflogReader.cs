/*
 * Copyright (C) 2013, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Utility for reading reflog entries</summary>
[Sharpen.JavaName("ReflogReader")]
public interface IReflogReader {
	/// <summary>Get the last entry in the reflog</summary>
	/// <returns>the latest reflog entry, or null if no log</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	IReflogEntry GetLastEntry();

	/// <summary>Get all reflog entries in reverse order</summary>
	/// <returns>all reflog entries in reverse order</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	List<IReflogEntry> GetReverseEntries();

	/// <summary>
	/// Get specific entry in the reflog relative to the last entry which is
	/// considered entry zero.
	/// </summary>
	/// <param name="number">a int.</param>
	/// <returns>reflog entry or null if not found</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	IReflogEntry GetReverseEntry(int number);

	/// <summary>Get all reflog entries in reverse order</summary>
	/// <param name="max">max number of entries to read</param>
	/// <returns>all reflog entries in reverse order</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	List<IReflogEntry> GetReverseEntries(int max);
}
