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

/// <summary>Region of the blame of a file.</summary>
/// <remarks>
/// Usually all parameters are non-null, except when the Region was created
/// to fill an unblamed gap (to cover for bugs in the calculation). In that
/// case, path, commit and author will be null.
/// </remarks>
public class CacheRegion : Comparable<CacheRegion> {
	private readonly string sourcePath;

	private readonly ObjectId sourceCommit;

	private readonly int end;

	private readonly int start;

	/// <summary>A blamed portion of a file</summary>
	/// <param name="path">location of the file</param>
	/// <param name="commit">commit that is modifying this region</param>
	/// <param name="start">first line of this region (inclusive)</param>
	/// <param name="end">last line of this region (non-inclusive!)</param>
	public CacheRegion(string path, ObjectId commit, int start, int end) {
		AllOrNoneNull(path, commit);
		this.sourcePath = path;
		this.sourceCommit = commit;
		this.start = start;
		this.end = end;
	}

	/// <summary>First line of this region. Starting by 0, inclusive</summary>
	/// <value>first line of this region.</value>
	public virtual int Start => start;

	/// <summary>One after last line in this region (or: last line non-inclusive)</summary>
	/// <value>one after last line in this region.</value>
	public virtual int End => end;

	/// <summary>Path of the file this region belongs to</summary>
	/// <value>path in the repo/commit</value>
	public virtual string SourcePath => sourcePath;

	/// <summary>Commit this region belongs to</summary>
	/// <value>commit for this region</value>
	public virtual ObjectId SourceCommit => sourceCommit;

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
