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

/// <summary>A very simple representation of a HTTP status line.</summary>
public class StatusLine {
	private readonly string version;

	private readonly int resultCode;

	private readonly string reason;

	/// <summary>
	/// Create a new <see cref="StatusLine"/> with the given response code and reason
	/// string.
	/// </summary>
	/// <param name="version">the version string (normally "HTTP/1.1" or "HTTP/1.0")</param>
	/// <param name="resultCode">the HTTP response code (200, 401, etc.)</param>
	/// <param name="reason">the reason phrase for the code</param>
	public StatusLine(string version, int resultCode, string reason) {
		this.version = version;
		this.resultCode = resultCode;
		this.reason = reason;
	}

	/// <summary>Retrieves the version string.</summary>
	/// <value>the version string</value>
	public virtual string Version => version;

	/// <summary>Retrieves the HTTP response code.</summary>
	/// <value>the code</value>
	public virtual int ResultCode => resultCode;

	/// <summary>Retrieves the HTTP reason phrase.</summary>
	/// <value>the reason</value>
	public virtual string Reason => reason;
}
