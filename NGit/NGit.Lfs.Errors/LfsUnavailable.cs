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

/*
 * Thrown when LFS is not available.
 *
 * @since 4.5
 */
public class LfsUnavailable : LfsException {
	/*
	 * Constructor for LfsUnavailable.
	 *
	 * @param name
	 *            the repository name.
	 */
	public LfsUnavailable(string name) : base(MessageFormat.Format(LfsText.Get().lfsUnavailable, name)) {
	}
}
