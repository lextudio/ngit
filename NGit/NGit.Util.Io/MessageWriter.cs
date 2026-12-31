/*
 * Copyright (C) 2009-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Io;

using Sharpen;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Combines messages from an OutputStream (hopefully in UTF-8) and a Writer.</summary>
/// <remarks>
/// <para>
/// This class is primarily meant for <c>BaseConnection</c> in contexts where a
/// standard error stream from a command execution, as well as messages from a
/// side-band channel, need to be combined together into a buffer to represent
/// the complete set of messages from a remote repository.
/// </para><para>
/// Writes made to the writer are re-encoded as UTF-8 and interleaved into the
/// buffer that <see cref="MessageWriter.RawStream"/> also writes to.
/// </para><para>
/// <c>toString()</c> returns all written data, after converting it to a String
/// under the assumption of UTF-8 encoding.
/// </para><para>
/// Internally <see cref="RawParseUtils.Decode"/> is used
/// by <c>toString()</c> tries to work out a reasonably correct character set
/// for the raw data.</para>
/// </remarks>
public class MessageWriter : Writer {
	private readonly ByteArrayOutputStream buf;

	private readonly OutputStreamWriter enc;

	/// <summary>Create an empty writer.</summary>
	public MessageWriter() {
		buf = new ByteArrayOutputStream();
		enc = new OutputStreamWriter(RawStream, StandardCharsets.UTF_8);
	}

	public override void Write(char[] cbuf, int off, int len) {
		lock (buf) {
			enc.Write(cbuf, off, len);
			enc.Flush();
		}
	}

	/// <summary>
	/// Get the underlying byte stream that character writes to this writer drop
	/// into.
	/// </summary>
	/// <value>
	/// the underlying byte stream that character writes to this writer
	///         drop into. Writes to this stream should should be in UTF-8.
	/// </value>
	public virtual OutputStream RawStream => buf;

	public override void Close() {
		// Do nothing, we are buffered with no resources.
	}

	public override void Flush() {
		// Do nothing, we are buffered with no resources.
	}

	/// <returns>string version of all buffered data.</returns>
	public override string ToString() {
		return RawParseUtils.Decode(buf.ToByteArray());
	}
}
