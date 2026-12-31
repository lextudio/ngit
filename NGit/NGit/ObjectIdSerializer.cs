/*
 * Copyright (C) 2009, The Android Open Source Project
 * Copyright (C) 2009, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2018, David Pursehouse <david.pursehouse@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IO = NGit.Util.IO;

/// <summary>
/// Helper to serialize <see cref="ObjectId"/> instances. <see cref="ObjectId"/> is already
/// serializable, but this class provides methods to handle null and non-null
/// instances.
/// </summary>
public class ObjectIdSerializer {
	/*
	 * Marker to indicate a null ObjectId instance.
	 */
	[Sharpen.JavaName("NULL_MARKER")] private const byte NullMarker = 0;

	/*
	 * Marker to indicate a non-null ObjectId instance.
	 */
	[Sharpen.JavaName("NON_NULL_MARKER")] private const byte NonNullMarker = 1;

	/// <summary>
	/// Write a possibly null <see cref="ObjectId"/> to the stream, using markers to
	/// differentiate null and non-null instances.
	/// </summary>
	/// <param name="out">the output stream</param>
	/// <param name="id">the object id to serialize; may be null</param>
	/// <exception cref="System.IO.IOException">the stream writing failed</exception>
	/// <remarks>
	/// If the id is non-null, writes a <c>NON_NULL_MARKER</c> followed by the
	/// id's words. If it is null, writes a <c>NULL_MARKER</c> and nothing
	/// else.
	/// </remarks>
	public static void Write(OutputStream @out, AnyObjectId id) {
		if (id != null) {
			@out.Write((sbyte)NonNullMarker);
			WriteWithoutMarker(@out, id);
		}
		else {
			@out.Write((sbyte)NullMarker);
		}
	}

	/// <summary>Write a non-null <see cref="ObjectId"/> to the stream.</summary>
	/// <param name="out">the output stream</param>
	/// <param name="id">the object id to serialize; never null</param>
	/// <exception cref="System.IO.IOException">the stream writing failed</exception>
	public static void WriteWithoutMarker(OutputStream @out, AnyObjectId id) {
		id.CopyRawTo(@out);
	}

	/// <summary>
	/// Read a possibly null <see cref="ObjectId"/> from the stream.
	///
	/// Reads the first byte of the stream, which is expected to be either
	/// <c>NON_NULL_MARKER</c> or <c>NULL_MARKER</c>.
	/// </summary>
	/// <param name="in">the input stream</param>
	/// <returns>the object id, or null</returns>
	/// <exception cref="System.IO.IOException">there was an error reading the stream</exception>
	public static ObjectId Read(InputStream @in) {
		byte marker = (byte)@in.Read();
		switch (marker) {
		case NullMarker:
			return null;
		case NonNullMarker:
			return ReadWithoutMarker(@in);
		default:
			throw new System.IO.IOException("Invalid flag before ObjectId: " + (sbyte)marker);
			//$NON-NLS-1$
		}
	}

	/// <summary>Read a non-null <see cref="ObjectId"/> from the stream.</summary>
	/// <param name="in">the input stream</param>
	/// <returns>the object id; never null</returns>
	/// <exception cref="System.IO.IOException">there was an error reading the stream</exception>
	public static ObjectId ReadWithoutMarker(InputStream @in) {
		byte[] b = new byte[Constants.ObjectIdLength];
		IO.ReadFully(@in, b, 0, Constants.ObjectIdLength);
		return ObjectId.FromRaw(b);
	}

	private ObjectIdSerializer() {
	}
}
