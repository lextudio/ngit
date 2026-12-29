/*
 * Copyright (C) 2008-2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using JGitText = NGit.Internal.JGitText;

/*
 * Indicates one or more paths in a DirCache have non-zero stages present.
 */
public class UnmergedPathException : System.IO.IOException {
	private readonly DirCacheEntry entry;

	/*
	 * Create a new unmerged path exception.
	 *
	 * @param dce
	 *            the first non-zero stage of the unmerged path.
	 */
	public UnmergedPathException(DirCacheEntry dce) : base(MessageFormat.Format(JGitText.Get().unmergedPath, dce.GetPathString())) {
		entry = dce;
	}

	/*
	 * Get the first non-zero stage of the unmerged path
	 *
	 * @return the first non-zero stage of the unmerged path
	 */
	public virtual DirCacheEntry GetDirCacheEntry() {
		return entry;
	}
}
