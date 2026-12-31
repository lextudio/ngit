/*
 * Copyright (C) 2016, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Errors;

using Sharpen;
using LfsText = NGit.Lfs.Internal.LfsText;

/// <summary>
/// Thrown when the user has read, but not write access. Only applicable when the
/// operation in the request is "upload".
/// </summary>
public class LfsRepositoryReadOnly : LfsException {
	/// <summary>Constructor for LfsRepositoryReadOnly.</summary>
	/// <param name="name">the repository name.</param>
	public LfsRepositoryReadOnly(string name) : base(MessageFormat.Format(LfsText.Get().repositoryReadOnly, name)) {
	}
}
