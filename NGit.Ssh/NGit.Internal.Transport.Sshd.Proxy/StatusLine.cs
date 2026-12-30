/*
 * Copyright (C) 2018, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Proxy;

using Sharpen;

/*
 * A very simple representation of a HTTP status line.
 */
public class StatusLine {
	private readonly string version;

	private readonly int resultCode;

	private readonly string reason;

	/*
	 * Create a new {@link StatusLine} with the given response code and reason
	 * string.
	 *
	 * @param version
	 *            the version string (normally "HTTP/1.1" or "HTTP/1.0")
	 * @param resultCode
	 *            the HTTP response code (200, 401, etc.)
	 * @param reason
	 *            the reason phrase for the code
	 */
	public StatusLine(string version, int resultCode, string reason) {
		this.version = version;
		this.resultCode = resultCode;
		this.reason = reason;
	}

	/*
	 * Retrieves the version string.
	 *
	 * @return the version string
	 */
	public virtual string GetVersion() {
		return version;
	}

	/*
	 * Retrieves the HTTP response code.
	 *
	 * @return the code
	 */
	public virtual int GetResultCode() {
		return resultCode;
	}

	/*
	 * Retrieves the HTTP reason phrase.
	 *
	 * @return the reason
	 */
	public virtual string GetReason() {
		return reason;
	}
}
