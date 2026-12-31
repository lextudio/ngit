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

/// <summary>Indicates a local repository does not exist.</summary>
public class RepositoryNotFoundException : TransportException {
	/// <summary>Constructs an exception indicating a local repository does not exist.</summary>
	/// <param name="location">description of the repository not found, usually file path.</param>
	public RepositoryNotFoundException(File location) : this(location.GetPath()) {
	}

	/// <summary>Constructs an exception indicating a local repository does not exist.</summary>
	/// <param name="location">description of the repository not found, usually file path.</param>
	/// <param name="why">why the repository does not exist.</param>
	public RepositoryNotFoundException(File location, System.Exception why) : this(location.GetPath(), why) {
	}

	/// <summary>Constructs an exception indicating a local repository does not exist.</summary>
	/// <param name="location">description of the repository not found, usually file path.</param>
	public RepositoryNotFoundException(string location) : base(Message(location)) {
	}

	/// <summary>Constructs an exception indicating a local repository does not exist.</summary>
	/// <param name="location">description of the repository not found, usually file path.</param>
	/// <param name="why">why the repository does not exist.</param>
	public RepositoryNotFoundException(string location, System.Exception why) : base(Message(location), why) {
	}

	private static string Message(string location) {
		return MessageFormat.Format(JGitText.Get().repositoryNotFound, location);
	}
}
