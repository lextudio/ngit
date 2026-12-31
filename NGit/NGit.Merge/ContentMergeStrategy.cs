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

/// <summary>How to handle content conflicts.</summary>
public class ContentMergeStrategy : Sharpen.Enum {
	/// <summary>Produce a conflict.</summary>
	[Sharpen.JavaName("CONFLICT")] public static readonly ContentMergeStrategy Conflict = (ContentMergeStrategy)new ContentMergeStrategy().Init("CONFLICT", 0);

	/// <summary>Resolve the conflict hunk using the ours version.</summary>
	[Sharpen.JavaName("OURS")] public static readonly ContentMergeStrategy Ours = (ContentMergeStrategy)new ContentMergeStrategy().Init("OURS", 1);

	/// <summary>Resolve the conflict hunk using the theirs version.</summary>
	[Sharpen.JavaName("THEIRS")] public static readonly ContentMergeStrategy Theirs = (ContentMergeStrategy)new ContentMergeStrategy().Init("THEIRS", 2);

	/// <summary>Resolve the conflict hunk using a union of both ours and theirs versions.</summary>
	[Sharpen.JavaName("UNION")] public static readonly ContentMergeStrategy Union = (ContentMergeStrategy)new ContentMergeStrategy().Init("UNION", 3);

	private static readonly ContentMergeStrategy[] values_ = { Conflict, Ours, Theirs, Union };

	public static ContentMergeStrategy[] Values() {
		return (ContentMergeStrategy[])values_.Clone();
	}

	public static ContentMergeStrategy ValueOf(string name) {
		return (ContentMergeStrategy)Sharpen.Enum.ValueOf(typeof(ContentMergeStrategy), name);
	}
}
