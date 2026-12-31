/*
 * Copyright (C) 2016, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown when an external command failed</summary>
public class CommandFailedException : System.Exception {
	private int returnCode;

	/// <summary>Constructor for CommandFailedException</summary>
	/// <param name="returnCode">return code returned by the command</param>
	/// <param name="message">error message</param>
	public CommandFailedException(int returnCode, string message) : base(message) {
		this.returnCode = returnCode;
	}

	/// <summary>Constructor for CommandFailedException</summary>
	/// <param name="returnCode">return code returned by the command</param>
	/// <param name="message">error message</param>
	/// <param name="cause">exception causing this exception</param>
	public CommandFailedException(int returnCode, string message, System.Exception cause) : base(message, cause) {
		this.returnCode = returnCode;
	}

	/// <summary>Get return code returned by the command</summary>
	/// <value>return code returned by the command</value>
	public virtual int ReturnCode => returnCode;
}
