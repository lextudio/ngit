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

/*
 * Thrown when authorization was refused for an LFS operation.
 *
 * @since 4.7
 */
public class LfsUnauthorized : LfsException {
	/*
	 * <p>Constructor for LfsUnauthorized.</p>
	 *
	 * @param operation
	 *            the operation that was attempted.
	 * @param name
	 *            the repository name.
	 */
	public LfsUnauthorized(string operation, string name) : base(MessageFormat.Format(LfsText.Get().lfsUnauthorized, operation, name)) {
	}
}
