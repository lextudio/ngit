/*
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using IO = NGit.Util.IO;
using IReflogEntry = NGit.IReflogEntry;
using IReflogReader = NGit.IReflogReader;
using RawParseUtils = NGit.Util.RawParseUtils;
using Repository = NGit.Repository;

/// <summary>Utility for reading reflog entries</summary>
internal class ReflogReaderImpl : IReflogReader {
	private File logName;

	/// <param name="db">repository to read reflogs from</param>
	/// <param name="refname"><c>Ref</c> name</param>
	internal ReflogReaderImpl(Repository db, string refname) {
		File logBaseDir = refname.Equals(Constants.Head) ? db.Directory : db.CommonDirectory;
		logName = new File(logBaseDir, Constants.LLogs + refname);
	}

	public virtual IReflogEntry GetLastEntry() {
		return GetReverseEntry(0);
	}

	public virtual List<IReflogEntry> GetReverseEntries() {
		return GetReverseEntries(Integer.MAX_VALUE);
	}

	public virtual IReflogEntry GetReverseEntry(int number) {
		if (number < 0) {
			throw new System.ArgumentException();
		}
		byte[] log;
		try {
			log = IO.ReadFully(logName);
		}
		catch (System.IO.FileNotFoundException e) {
			if (logName.Exists()) {
				throw e;
			}
			return null;
		}
		int rs = RawParseUtils.PrevLF(log, log.Length);
		int current = 0;
		while (rs >= 0) {
			rs = RawParseUtils.PrevLF(log, rs);
			if (number == current) {
				return new ReflogEntryImpl(log, rs < 0 ? 0 : rs + 2);
			}
			current++;
		}
		return null;
	}

	public virtual List<IReflogEntry> GetReverseEntries(int max) {
		byte[] log;
		try {
			log = IO.ReadFully(logName);
		}
		catch (System.IO.FileNotFoundException e) {
			if (logName.Exists()) {
				throw e;
			}
			return Collections.EmptyList<IReflogEntry>();
		}
		int rs = RawParseUtils.PrevLF(log, log.Length);
		List<IReflogEntry> ret = new ArrayList<IReflogEntry>();
		while (rs >= 0 && max-- > 0) {
			rs = RawParseUtils.PrevLF(log, rs);
			IReflogEntry entry = new ReflogEntryImpl(log, rs < 0 ? 0 : rs + 2);
			ret.Add(entry);
		}
		return ret;
	}
}
