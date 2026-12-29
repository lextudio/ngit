/*
 * Copyright (C) 2025, Google LLC.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame.Cache;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/*
 * Region of the blame of a file.
 * <p>
 * Usually all parameters are non-null, except when the Region was created
 * to fill an unblamed gap (to cover for bugs in the calculation). In that
 * case, path, commit and author will be null.
 *
 * @since 7.2
 **/
public class CacheRegion : Comparable<CacheRegion> {
	private readonly string sourcePath;

	private readonly ObjectId sourceCommit;

	private readonly int end;

	private readonly int start;

	/*
	 * A blamed portion of a file
	 *
	 * @param path
	 *            location of the file
	 * @param commit
	 *            commit that is modifying this region
	 * @param start
	 *            first line of this region (inclusive)
	 * @param end
	 *            last line of this region (non-inclusive!)
	 */
	public CacheRegion(string path, ObjectId commit, int start, int end) {
		AllOrNoneNull(path, commit);
		this.sourcePath = path;
		this.sourceCommit = commit;
		this.start = start;
		this.end = end;
	}

	/*
	 * First line of this region. Starting by 0, inclusive
	 *
	 * @return first line of this region.
	 */
	public virtual int GetStart() {
		return start;
	}

	/*
	 * One after last line in this region (or: last line non-inclusive)
	 *
	 * @return one after last line in this region.
	 */
	public virtual int GetEnd() {
		return end;
	}

	/*
	 * Path of the file this region belongs to
	 *
	 * @return path in the repo/commit
	 */
	public virtual string GetSourcePath() {
		return sourcePath;
	}

	/*
	 * Commit this region belongs to
	 *
	 * @return commit for this region
	 */
	public virtual ObjectId GetSourceCommit() {
		return sourceCommit;
	}

	public virtual int CompareTo(CacheRegion o) {
		return start - o.start;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		if (sourceCommit != null) {
			sb.Append(Strings.Chars(sourceCommit.Name()), 0, 7).Append(' ').Append(" (").Append(sourcePath).Append(')');
		}
		else {
			sb.Append("<unblamed region>");
		}
		sb.Append(' ').Append("start=").Append(start).Append(", count=").Append(end - start);
		return sb.ToString();
	}

	private static void AllOrNoneNull(string path, ObjectId commit) {
		if (path != null && commit != null) {
			return;
		}
		if (path == null && commit == null) {
			return;
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().cacheRegionAllOrNoneNull, path, commit));
	}
}
