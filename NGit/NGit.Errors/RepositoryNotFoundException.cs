/*
 * Copyright (C) 2009-2010, Google Inc. and others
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
 * Indicates a local repository does not exist.
 */
public class RepositoryNotFoundException : TransportException {
	/*
	 * Constructs an exception indicating a local repository does not exist.
	 *
	 * @param location
	 *            description of the repository not found, usually file path.
	 */
	public RepositoryNotFoundException(File location) : this(location.GetPath()) {
	}

	/*
	 * Constructs an exception indicating a local repository does not exist.
	 *
	 * @param location
	 *            description of the repository not found, usually file path.
	 * @param why
	 *            why the repository does not exist.
	 */
	public RepositoryNotFoundException(File location, System.Exception why) : this(location.GetPath(), why) {
	}

	/*
	 * Constructs an exception indicating a local repository does not exist.
	 *
	 * @param location
	 *            description of the repository not found, usually file path.
	 */
	public RepositoryNotFoundException(string location) : base(Message(location)) {
	}

	/*
	 * Constructs an exception indicating a local repository does not exist.
	 *
	 * @param location
	 *            description of the repository not found, usually file path.
	 * @param why
	 *            why the repository does not exist.
	 */
	public RepositoryNotFoundException(string location, System.Exception why) : base(Message(location), why) {
	}

	private static string Message(string location) {
		return MessageFormat.Format(JGitText.Get().repositoryNotFound, location);
	}
}
