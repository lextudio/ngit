/*
 * Copyright (C) 2010, Google Inc. and others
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
 * Indicates a {@link org.eclipse.jgit.lib.Repository} has no working directory,
 * and is thus bare.
 */
public class NoWorkTreeException : System.InvalidOperationException {
	/*
	 * Creates an exception indicating there is no work tree for a repository.
	 */
	public NoWorkTreeException() : base(JGitText.Get().bareRepositoryNoWorkdirAndIndex) {
	}
}
