/*
 * Copyright (C) 2008, Charles O'Farrell <charleso@charleso.org>
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@gmail.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;

internal class FetchHeadRecord {
	internal ObjectId newValue;

	internal bool notForMerge;

	internal string sourceName;

	internal URIish sourceURI;

	internal virtual bool Write(Writer pw) {
		if (!IsSafeSourceName(sourceName)) {
			// A control character in the source name would forge a
			// FETCH_HEAD line, so refuse the record. The caller warns.
			return false;
		}
		string type;
		string name;
		if (sourceName.StartsWithOrdinal(Constants.R_HEADS)) {
			type = "branch";
			//$NON-NLS-1$
			name = sourceName.Substring(Constants.R_HEADS.Length);
		}
		else if (sourceName.StartsWithOrdinal(Constants.R_TAGS)) {
			type = "tag";
			//$NON-NLS-1$
			name = sourceName.Substring(Constants.R_TAGS.Length);
		}
		else if (sourceName.StartsWithOrdinal(Constants.R_REMOTES)) {
			type = "remote branch";
			//$NON-NLS-1$
			name = sourceName.Substring(Constants.R_REMOTES.Length);
		}
		else {
			type = "";
			//$NON-NLS-1$
			name = sourceName;
		}
		pw.Write(newValue.Name());
		pw.Write('\t');
		if (notForMerge) {
			pw.Write("not-for-merge");
		}
		//$NON-NLS-1$
		pw.Write('\t');
		pw.Write(type);
		pw.Write(" '");
		//$NON-NLS-1$
		pw.Write(name);
		pw.Write("' of ");
		//$NON-NLS-1$
		pw.Write(sourceURI.ToString());
		pw.Write("\n");
		//$NON-NLS-1$
		return true;
	}

	/// <summary>
	/// Whether a source name is safe for the line-based FETCH_HEAD file. A
	/// valid ref name has no control character or space (see
	/// <see cref="Repository.IsValidRefName"/>), which could
	/// otherwise forge a spurious entry.
	/// </summary>
	/// <param name="name">remote-advertised source ref name.</param>
	/// <returns><c>true</c> if it is safe to write into FETCH_HEAD.</returns>
	private static bool IsSafeSourceName(string name) {
		for (int i = 0; i < name.Length; i++) {
			char c = name[i];
			if (c <= ' ' || c == 0x7f) {
				return false;
			}
		}
		return true;
	}
}
