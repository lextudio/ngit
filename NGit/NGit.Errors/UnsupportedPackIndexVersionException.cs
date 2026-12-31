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

/// <summary>Thrown when a PackIndex uses an index version not supported by JGit.</summary>
public class UnsupportedPackIndexVersionException : System.IO.IOException {
	/// <summary>Construct an exception.</summary>
	/// <param name="version">pack index version</param>
	public UnsupportedPackIndexVersionException(int version) : base(MessageFormat.Format(JGitText.Get().unsupportedPackIndexVersion, Integer.ValueOf(version))) {
	}
}
