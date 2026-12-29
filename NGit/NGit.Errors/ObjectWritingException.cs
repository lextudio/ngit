/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2007, Shawn O. Pearce <spearce@spearce.org> and others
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
 * Cannot store an object in the object database. This is a serious
 * error that users need to be made aware of.
 */
public class ObjectWritingException : System.IO.IOException {
	/*
	 * Constructs an ObjectWritingException with the specified detail message.
	 *
	 * @param s message
	 */
	public ObjectWritingException(string s) : base(s) {
	}

	/*
	 * Constructs an ObjectWritingException with the specified detail message.
	 *
	 * @param s message
	 * @param cause root cause exception
	 */
	public ObjectWritingException(string s, System.Exception cause) : base(s) {
		this.InitCause(cause);
	}
}
