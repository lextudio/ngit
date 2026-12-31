/*
 * Copyright (C) 2009, Jonas Fonseca <fonseca@diku.dk>
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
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

/// <summary>Thrown when an invalid object id is passed in as an argument.</summary>
public class InvalidObjectIdException : System.ArgumentException {
	/// <summary>Create exception with bytes of the invalid object id.</summary>
	/// <param name="bytes">containing the invalid id.</param>
	/// <param name="offset">in the byte array where the error occurred.</param>
	/// <param name="length">of the sequence of invalid bytes.</param>
	public InvalidObjectIdException(byte[] bytes, int offset, int length) : base(Msg(bytes, offset, length)) {
	}

	/// <summary>Constructor for InvalidObjectIdException</summary>
	/// <param name="id">the invalid id.</param>
	public InvalidObjectIdException(string id) : base(MessageFormat.Format(JGitText.Get().invalidId, id)) {
	}

	private static string Msg(byte[] bytes, int offset, int length) {
		try {
			return MessageFormat.Format(JGitText.Get().invalidId, Strings.New(bytes, offset, length, StandardCharsets.US_ASCII));
		}
		catch (System.IndexOutOfRangeException e) {
			return JGitText.Get().invalidId0;
		}
	}
}
