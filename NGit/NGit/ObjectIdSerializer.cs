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

/*
 * Helper to serialize {@link ObjectId} instances. {@link ObjectId} is already
 * serializable, but this class provides methods to handle null and non-null
 * instances.
 *
 * @since 4.11
 */
public class ObjectIdSerializer {
	/*
	 * Marker to indicate a null ObjectId instance.
	 */
	private const byte NULL_MARKER = 0;

	/*
	 * Marker to indicate a non-null ObjectId instance.
	 */
	private const byte NON_NULL_MARKER = 1;

	/*
	 * Write a possibly null {@link ObjectId} to the stream, using markers to
	 * differentiate null and non-null instances.
	 *
	 * <p>
	 * If the id is non-null, writes a {@link #NON_NULL_MARKER} followed by the
	 * id's words. If it is null, writes a {@link #NULL_MARKER} and nothing
	 * else.
	 *
	 * @param out
	 *            the output stream
	 * @param id
	 *            the object id to serialize; may be null
	 * @throws IOException
	 *             the stream writing failed
	 */
	public static void Write(OutputStream @out, AnyObjectId id) {
		if (id != null) {
			@out.Write((sbyte)NON_NULL_MARKER);
			WriteWithoutMarker(@out, id);
		}
		else {
			@out.Write((sbyte)NULL_MARKER);
		}
	}

	/*
	 * Write a non-null {@link ObjectId} to the stream.
	 *
	 * @param out
	 *            the output stream
	 * @param id
	 *            the object id to serialize; never null
	 * @throws IOException
	 *             the stream writing failed
	 * @since 4.11
	 */
	public static void WriteWithoutMarker(OutputStream @out, AnyObjectId id) {
		id.CopyRawTo(@out);
	}

	/*
	 * Read a possibly null {@link ObjectId} from the stream.
	 *
	 * Reads the first byte of the stream, which is expected to be either
	 * {@link #NON_NULL_MARKER} or {@link #NULL_MARKER}.
	 *
	 * @param in
	 *            the input stream
	 * @return the object id, or null
	 * @throws IOException
	 *             there was an error reading the stream
	 */
	public static ObjectId Read(InputStream @in) {
		byte marker = (byte)@in.Read();
		switch (marker) {
		case NULL_MARKER:
			return null;
		case NON_NULL_MARKER:
			return ReadWithoutMarker(@in);
		default:
			throw new System.IO.IOException("Invalid flag before ObjectId: " + (sbyte)marker);
			//$NON-NLS-1$
		}
	}

	/*
	 * Read a non-null {@link ObjectId} from the stream.
	 *
	 * @param in
	 *            the input stream
	 * @return the object id; never null
	 * @throws IOException
	 *             there was an error reading the stream
	 * @since 4.11
	 */
	public static ObjectId ReadWithoutMarker(InputStream @in) {
		byte[] b = new byte[Constants.OBJECT_ID_LENGTH];
		IO.ReadFully(@in, b, 0, Constants.OBJECT_ID_LENGTH);
		return ObjectId.FromRaw(b);
	}

	private ObjectIdSerializer() {
	}
}
