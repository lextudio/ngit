/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Marek Zawirski <marek.zawirski@gmail.com>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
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

/*
 * Final status after a successful fetch from a remote repository.
 *
 * @see Transport#fetch(org.eclipse.jgit.lib.ProgressMonitor, Collection)
 */
public class FetchResult : OperationResult {
	private readonly List<FetchHeadRecord> forMerge;

	private readonly Map<string, FetchResult> submodules;

	internal FetchResult() {
		forMerge = new ArrayList<FetchHeadRecord>();
		submodules = new HashMap<string, FetchResult>();
	}

	internal virtual void Add(FetchHeadRecord r) {
		if (!r.notForMerge) {
			forMerge.Add(r);
		}
	}

	/*
	 * Add fetch results for a submodule.
	 *
	 * @param path
	 *            the submodule path
	 * @param result
	 *            the fetch result
	 * @since 4.7
	 */
	public virtual void AddSubmodule(string path, FetchResult result) {
		submodules.Put(path, result);
	}

	/*
	 * Get fetch results for submodules.
	 *
	 * @return Fetch results for submodules as a map of submodule paths to fetch
	 *         results.
	 * @since 4.7
	 */
	public virtual Map<string, FetchResult> SubmoduleResults() {
		return Collections.UnmodifiableMap<string, FetchResult>(submodules);
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder("FetchResult[");
		sb.Append("ref updates: ");
		sb.Append(forMerge.Size());
		if (!submodules.IsEmpty()) {
			sb.Append(",");
			sb.Append("submodules: ");
			sb.Append(submodules.Size());
		}
		string messages = GetMessages();
		if (!messages.IsEmpty()) {
			sb.Append(",");
			sb.Append("messages: ");
			sb.Append(messages.SubstringTo(0, JavaMath.Min(100, messages.Length) - 1));
		}
		sb.Append("]");
		return sb.ToString();
	}
}
