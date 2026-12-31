/*
 * Copyright (C) 2019, Google LLC and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using IReflogEntry = NGit.IReflogEntry;
using IReflogReader = NGit.IReflogReader;

/// <summary>Implement the ReflogReader interface for a reflog stored in reftable.</summary>
public class ReftableReflogReader : IReflogReader {
	private readonly Lock @lock;

	private readonly Reftable reftable;

	private readonly string refname;

	internal ReftableReflogReader(Lock @lock, Reftable merged, string refname) {
		this.@lock = @lock;
		this.reftable = merged;
		this.refname = refname;
	}

	public virtual IReflogEntry GetLastEntry() {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			return cursor.Next() ? cursor.ReflogEntry : null;
		}
		finally {
			@lock.Unlock();
		}
	}

	public virtual List<IReflogEntry> GetReverseEntries() {
		return GetReverseEntries(Integer.MAX_VALUE);
	}

	public virtual IReflogEntry GetReverseEntry(int number) {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			while (true) {
				if (!cursor.Next() || number < 0) {
					return null;
				}
				if (number == 0) {
					return cursor.ReflogEntry;
				}
				number--;
			}
		}
		finally {
			@lock.Unlock();
		}
	}

	public virtual List<IReflogEntry> GetReverseEntries(int max) {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			List<IReflogEntry> result = new ArrayList<IReflogEntry>();
			while (cursor.Next() && result.Size() < max) {
				result.Add(cursor.ReflogEntry);
			}
			return result;
		}
		finally {
			@lock.Unlock();
		}
	}
}
