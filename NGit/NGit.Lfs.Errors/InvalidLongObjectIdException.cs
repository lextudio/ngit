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
namespace NGit.Lfs.Errors;

using Sharpen;
using LfsText = NGit.Lfs.Internal.LfsText;

/// <summary>Thrown when an invalid long object id is passed in as an argument.</summary>
public class InvalidLongObjectIdException : System.ArgumentException {
	/// <summary>Create exception with bytes of the invalid object id.</summary>
	/// <param name="bytes">containing the invalid id.</param>
	/// <param name="offset">in the byte array where the error occurred.</param>
	/// <param name="length">of the sequence of invalid bytes.</param>
	public InvalidLongObjectIdException(byte[] bytes, int offset, int length) : base(MessageFormat.Format(LfsText.Get().invalidLongId, AsAscii(bytes, offset, length))) {
	}

	/// <summary>Constructor for InvalidLongObjectIdException.</summary>
	/// <param name="idString">String containing the invalid id</param>
	public InvalidLongObjectIdException(string idString) : base(MessageFormat.Format(LfsText.Get().invalidLongId, idString)) {
	}

	private static string AsAscii(byte[] bytes, int offset, int length) {
		try {
			return Strings.New(bytes, offset, length, StandardCharsets.US_ASCII);
		}
		catch (System.IndexOutOfRangeException e) {
			return "";
			//$NON-NLS-1$
		}
	}
}
