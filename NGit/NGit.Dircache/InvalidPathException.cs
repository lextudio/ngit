/*
 * Copyright (C) 2011, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Thrown when JGit detects and refuses to use an invalid path</summary>
public class InvalidPathException : System.ArgumentException {
	/// <summary>Constructor for InvalidPathException</summary>
	/// <param name="path">the invalid path</param>
	public InvalidPathException(string path) : this(JGitText.Get().invalidPath, path) {
	}

	internal InvalidPathException(string messagePattern, params object[] arguments) : base(MessageFormat.Format(messagePattern, arguments)) {
	}
}
