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

/// <summary>Thrown when LFS is not available.</summary>
public class LfsUnavailable : LfsException {
	/// <summary>Constructor for LfsUnavailable.</summary>
	/// <param name="name">the repository name.</param>
	public LfsUnavailable(string name) : base(MessageFormat.Format(LfsText.Get().lfsUnavailable, name)) {
	}
}
