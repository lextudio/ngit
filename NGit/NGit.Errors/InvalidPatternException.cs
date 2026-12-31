/*
 * Copyright (C) 2008, Florian Köberle <florianskarten@web.de>
 * Copyright (C) 2009, Vasyl' Vavrychuk <vvavrychuk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Thrown when a pattern passed in an argument was wrong.</summary>
public class InvalidPatternException : System.Exception {
	private readonly string pattern;

	/// <summary>Constructor for InvalidPatternException</summary>
	/// <param name="message">explains what was wrong with the pattern.</param>
	/// <param name="pattern">the invalid pattern.</param>
	public InvalidPatternException(string message, string pattern) : base(message) {
		this.pattern = pattern;
	}

	/// <summary>Constructor for InvalidPatternException</summary>
	/// <param name="message">explains what was wrong with the pattern.</param>
	/// <param name="pattern">the invalid pattern.</param>
	/// <param name="cause">the cause.</param>
	public InvalidPatternException(string message, string pattern, System.Exception cause) : this(message, pattern) {
		this.InitCause(cause);
	}

	/// <summary>Get the invalid pattern</summary>
	/// <value>the invalid pattern.</value>
	public virtual string Pattern => pattern;
}
