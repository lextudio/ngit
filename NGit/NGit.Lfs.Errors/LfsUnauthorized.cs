/*
 * Copyright (C) 2017, David Pursehouse <david.pursehouse@gmail.com> and others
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

/// <summary>Thrown when authorization was refused for an LFS operation.</summary>
public class LfsUnauthorized : LfsException {
	/// <summary>Constructor for LfsUnauthorized.</summary>
	/// <param name="operation">the operation that was attempted.</param>
	/// <param name="name">the repository name.</param>
	public LfsUnauthorized(string operation, string name) : base(MessageFormat.Format(LfsText.Get().lfsUnauthorized, operation, name)) {
	}
}
