/*
 * Copyright (C) 2017, Matthias Sohn <matthias.sohn@sap.com> and others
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

/*
 * Thrown when a Pack uses a pack version not supported by JGit.
 *
 * @since 4.5
 */
public class UnsupportedPackVersionException : System.IO.IOException {
	/*
	 * Construct an exception.
	 *
	 * @param version
	 *            pack version
	 */
	public UnsupportedPackVersionException(long version) : base(MessageFormat.Format(JGitText.Get().unsupportedPackVersion, Long.ValueOf(version))) {
	}
}
