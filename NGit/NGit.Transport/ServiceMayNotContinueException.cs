/*
 * Copyright (C) 2011-2012, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Indicates a transport service may not continue execution.</summary>
public class ServiceMayNotContinueException : System.IO.IOException {
	[Sharpen.JavaName("FORBIDDEN")] private const int Forbidden = 403;

	private readonly int statusCode;

	private bool output;

	/// <summary>Initialize with no message.</summary>
	public ServiceMayNotContinueException() {
		// Do not set a message.
		statusCode = Forbidden;
	}

	/// <summary>Constructor for ServiceMayNotContinueException.</summary>
	/// <param name="msg">
	/// a message explaining why it cannot continue. This message may
	///            be shown to an end-user.
	/// </param>
	public ServiceMayNotContinueException(string msg) : base(msg) {
		statusCode = Forbidden;
	}

	/// <summary>Constructor for ServiceMayNotContinueException.</summary>
	/// <param name="msg">
	/// a message explaining why it cannot continue. This message may
	///            be shown to an end-user.
	/// </param>
	/// <param name="statusCode">the HTTP status code.</param>
	public ServiceMayNotContinueException(string msg, int statusCode) : base(msg) {
		this.statusCode = statusCode;
	}

	/// <summary>Constructor for ServiceMayNotContinueException.</summary>
	/// <param name="msg">
	/// a message explaining why it cannot continue. This message may
	///            be shown to an end-user.
	/// </param>
	/// <param name="cause">the cause of the exception.</param>
	public ServiceMayNotContinueException(string msg, System.Exception cause) : base(msg, cause) {
		statusCode = Forbidden;
	}

	/// <summary>Constructor for ServiceMayNotContinueException.</summary>
	/// <param name="msg">
	/// a message explaining why it cannot continue. This message may
	///            be shown to an end-user.
	/// </param>
	/// <param name="cause">the cause of the exception.</param>
	/// <param name="statusCode">the HTTP status code.</param>
	public ServiceMayNotContinueException(string msg, System.Exception cause, int statusCode) : base(msg, cause) {
		this.statusCode = statusCode;
	}

	/// <summary>Initialize with an "internal server error" message and a cause.</summary>
	/// <param name="cause">the cause of the exception.</param>
	public ServiceMayNotContinueException(System.Exception cause) : this(JGitText.Get().internalServerError, cause) {
	}

	/// <summary>Whether the message was already output to the client.</summary>
	/// <value><c>true</c> if the message was already output to the client.</value>
	public virtual bool IsOutput => output;

	/// <summary>Mark this message has being sent to the client.</summary>
	public virtual void SetOutput() {
		output = true;
	}

	/// <summary>Get status code</summary>
	/// <value>true if the message was already output to the client.</value>
	public virtual int StatusCode => statusCode;
}
