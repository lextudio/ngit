/*
 * Copyright (C) 2011, GitHub Inc. and others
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

/// <summary>An exception occurring when a file cannot be locked</summary>
public class LockFailedException : System.IO.IOException {
	private global::Sharpen.File file;

	/// <summary>Constructor for LockFailedException</summary>
	/// <param name="file">file that could not be locked</param>
	/// <param name="message">exception message</param>
	/// <param name="cause">
	/// cause, for later retrieval by
	///            <c>java.lang.Throwable.getCause()</c>
	/// </param>
	public LockFailedException(global::Sharpen.File file, string message, System.Exception cause) : base(message, cause) {
		this.file = file;
	}

	/// <summary>Construct a CannotLockException for the given file and message</summary>
	/// <param name="file">file that could not be locked</param>
	/// <param name="message">exception message</param>
	public LockFailedException(global::Sharpen.File file, string message) : base(message) {
		this.file = file;
	}

	/// <summary>Construct a CannotLockException for the given file</summary>
	/// <param name="file">file that could not be locked</param>
	public LockFailedException(global::Sharpen.File file) : this(file, MessageFormat.Format(JGitText.Get().cannotLock, file)) {
	}

	/// <summary>Get the file that could not be locked</summary>
	/// <value>file</value>
	public virtual global::Sharpen.File File => file;
}
