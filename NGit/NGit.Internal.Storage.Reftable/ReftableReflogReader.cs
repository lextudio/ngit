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
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;

/*
 * Implement the ReflogReader interface for a reflog stored in reftable.
 */
public class ReftableReflogReader : ReflogReader {
	private readonly Lock @lock;

	private readonly Reftable reftable;

	private readonly string refname;

	internal ReftableReflogReader(Lock @lock, Reftable merged, string refname) {
		this.@lock = @lock;
		this.reftable = merged;
		this.refname = refname;
	}

	public virtual ReflogEntry GetLastEntry() {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			return cursor.Next() ? cursor.GetReflogEntry() : null;
		}
		finally {
			@lock.Unlock();
		}
	}

	public virtual List<ReflogEntry> GetReverseEntries() {
		return GetReverseEntries(Integer.MAX_VALUE);
	}

	public virtual ReflogEntry GetReverseEntry(int number) {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			while (true) {
				if (!cursor.Next() || number < 0) {
					return null;
				}
				if (number == 0) {
					return cursor.GetReflogEntry();
				}
				number--;
			}
		}
		finally {
			@lock.Unlock();
		}
	}

	public virtual List<ReflogEntry> GetReverseEntries(int max) {
		@lock.Lock();
		try {
			LogCursor cursor = reftable.SeekLog(refname);
			List<ReflogEntry> result = new ArrayList<ReflogEntry>();
			while (cursor.Next() && result.Size() < max) {
				result.Add(cursor.GetReflogEntry());
			}
			return result;
		}
		finally {
			@lock.Unlock();
		}
	}
}
