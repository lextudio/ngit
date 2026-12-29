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
using RawParseUtils = NGit.Util.RawParseUtils;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using Repository = NGit.Repository;

/*
 * Utility for reading reflog entries
 */
internal class ReflogReaderImpl : ReflogReader {
	private File logName;

	/*
	 * @param db
	 *            repository to read reflogs from
	 * @param refname
	 *            {@code Ref} name
	 */
	internal ReflogReaderImpl(Repository db, string refname) {
		File logBaseDir = refname.Equals(Constants.HEAD) ? db.GetDirectory() : db.GetCommonDirectory();
		logName = new File(logBaseDir, Constants.L_LOGS + refname);
	}

	public virtual ReflogEntry GetLastEntry() {
		return GetReverseEntry(0);
	}

	public virtual List<ReflogEntry> GetReverseEntries() {
		return GetReverseEntries(Integer.MAX_VALUE);
	}

	public virtual ReflogEntry GetReverseEntry(int number) {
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

	public virtual List<ReflogEntry> GetReverseEntries(int max) {
		byte[] log;
		try {
			log = IO.ReadFully(logName);
		}
		catch (System.IO.FileNotFoundException e) {
			if (logName.Exists()) {
				throw e;
			}
			return Collections.EmptyList<ReflogEntry>();
		}
		int rs = RawParseUtils.PrevLF(log, log.Length);
		List<ReflogEntry> ret = new ArrayList<ReflogEntry>();
		while (rs >= 0 && max-- > 0) {
			rs = RawParseUtils.PrevLF(log, rs);
			ReflogEntry entry = new ReflogEntryImpl(log, rs < 0 ? 0 : rs + 2);
			ret.Add(entry);
		}
		return ret;
	}
}
