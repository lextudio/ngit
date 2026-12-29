/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;

/*
 * How to handle content conflicts.
 *
 * @since 5.12
 */
public class ContentMergeStrategy : Sharpen.Enum {
	/* Produce a conflict. */
	public static readonly ContentMergeStrategy CONFLICT = (ContentMergeStrategy)new ContentMergeStrategy().Init("CONFLICT", 0);

	/* Resolve the conflict hunk using the ours version. */
	public static readonly ContentMergeStrategy OURS = (ContentMergeStrategy)new ContentMergeStrategy().Init("OURS", 1);

	/* Resolve the conflict hunk using the theirs version. */
	public static readonly ContentMergeStrategy THEIRS = (ContentMergeStrategy)new ContentMergeStrategy().Init("THEIRS", 2);

	/*
	 * Resolve the conflict hunk using a union of both ours and theirs versions.
	 *
	 * @since 6.10.1
	 */
	public static readonly ContentMergeStrategy UNION = (ContentMergeStrategy)new ContentMergeStrategy().Init("UNION", 3);

	private static readonly ContentMergeStrategy[] values_ = { CONFLICT, OURS, THEIRS, UNION };

	public static ContentMergeStrategy[] Values() {
		return (ContentMergeStrategy[])values_.Clone();
	}

	public static ContentMergeStrategy ValueOf(string name) {
		return (ContentMergeStrategy)Sharpen.Enum.ValueOf(typeof(ContentMergeStrategy), name);
	}
}
