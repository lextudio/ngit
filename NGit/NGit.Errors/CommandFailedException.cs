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

/*
 * Thrown when an external command failed
 *
 * @since 4.5
 */
public class CommandFailedException : System.Exception {
	private int returnCode;

	/*
	 * Constructor for CommandFailedException
	 *
	 * @param returnCode
	 *            return code returned by the command
	 * @param message
	 *            error message
	 */
	public CommandFailedException(int returnCode, string message) : base(message) {
		this.returnCode = returnCode;
	}

	/*
	 * Constructor for CommandFailedException
	 *
	 * @param returnCode
	 *            return code returned by the command
	 * @param message
	 *            error message
	 * @param cause
	 *            exception causing this exception
	 */
	public CommandFailedException(int returnCode, string message, System.Exception cause) : base(message, cause) {
		this.returnCode = returnCode;
	}

	/*
	 * Get return code returned by the command
	 *
	 * @return return code returned by the command
	 */
	public virtual int GetReturnCode() {
		return returnCode;
	}
}
