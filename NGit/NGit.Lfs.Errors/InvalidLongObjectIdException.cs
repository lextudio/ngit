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

/*
 * Thrown when an invalid long object id is passed in as an argument.
 *
 * @since 4.3
 */
public class InvalidLongObjectIdException : System.ArgumentException {
	/*
	 * Create exception with bytes of the invalid object id.
	 *
	 * @param bytes containing the invalid id.
	 * @param offset in the byte array where the error occurred.
	 * @param length of the sequence of invalid bytes.
	 */
	public InvalidLongObjectIdException(byte[] bytes, int offset, int length) : base(MessageFormat.Format(LfsText.Get().invalidLongId, AsAscii(bytes, offset, length))) {
	}

	/*
	 * <p>Constructor for InvalidLongObjectIdException.</p>
	 *
	 * @param idString
	 *            String containing the invalid id
	 */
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
