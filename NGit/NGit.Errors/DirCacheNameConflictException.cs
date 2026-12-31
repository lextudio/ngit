/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown by DirCache code when entries overlap in impossible way.</summary>
public class DirCacheNameConflictException : System.InvalidOperationException {
	private readonly string path1;

	private readonly string path2;

	/// <summary>Construct an exception for a specific path.</summary>
	/// <param name="path1">one path that conflicts.</param>
	/// <param name="path2">another path that conflicts.</param>
	public DirCacheNameConflictException(string path1, string path2) : base(path1 + ' ' + path2) {
		this.path1 = path1;
		this.path2 = path2;
	}

	/// <summary>Get one of the paths that has a conflict</summary>
	/// <value>one of the paths that has a conflict</value>
	public virtual string Path1 => path1;

	/// <summary>Get another path that has a conflict</summary>
	/// <value>another path that has a conflict</value>
	public virtual string Path2 => path2;
}
