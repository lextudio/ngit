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
using JGitText = NGit.Internal.JGitText;

/// <summary>Indicates one or more paths in a DirCache have non-zero stages present.</summary>
public class UnmergedPathException : System.IO.IOException {
	private readonly global::NGit.Dircache.DirCacheEntry entry;

	/// <summary>Create a new unmerged path exception.</summary>
	/// <param name="dce">the first non-zero stage of the unmerged path.</param>
	public UnmergedPathException(global::NGit.Dircache.DirCacheEntry dce) : base(MessageFormat.Format(JGitText.Get().unmergedPath, dce.PathString)) {
		entry = dce;
	}

	/// <summary>Get the first non-zero stage of the unmerged path</summary>
	/// <value>the first non-zero stage of the unmerged path</value>
	public virtual global::NGit.Dircache.DirCacheEntry DirCacheEntry => entry;
}
