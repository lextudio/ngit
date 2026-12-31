/*
 * Copyright (C) 2008, 2010 Google Inc.
 * Copyright (C) 2008, 2009 Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Constants = NGit.Constants;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Write Git style pkt-line formatting to an output stream.</summary>
/// <remarks>
/// <para>
/// This class is not thread safe and may issue multiple writes to the underlying
/// stream for each method call made.
/// </para><para>
/// This class performs no buffering on its own. This makes it suitable to
/// interleave writes performed by this class with writes performed directly
/// against the underlying OutputStream.</para>
/// </remarks>
public class PacketLineOut {
	private static readonly Logger log = LoggerFactory.GetLogger(typeof(PacketLineOut));

	private readonly OutputStream @out;

	private readonly byte[] lenbuffer;

	private readonly bool logEnabled;

	private bool flushOnEnd;

	private bool usingSideband;

	/// <summary>Create a new packet line writer.</summary>
	/// <param name="outputStream">stream.</param>
	public PacketLineOut(OutputStream outputStream) : this(outputStream, true) {
	}

	/// <summary>Create a new packet line writer that potentially doesn't log.</summary>
	/// <param name="outputStream">stream.</param>
	/// <param name="enableLogging">
	/// <c>false</c> to suppress all logging; <c>true</c> to log
	///            normally
	/// </param>
	public PacketLineOut(OutputStream outputStream, bool enableLogging) {
		@out = outputStream;
		lenbuffer = new byte[5];
		flushOnEnd = true;
		logEnabled = enableLogging;
	}

	/// <summary>Set the flush behavior during <see cref="PacketLineOut.End"/>.</summary>
	/// <param name="flushOnEnd">
	/// if true, a flush-pkt written during <see cref="PacketLineOut.End"/> also
	///            flushes the underlying stream.
	/// </param>
	public virtual void SetFlushOnEnd(bool flushOnEnd) {
		this.flushOnEnd = flushOnEnd;
	}

	/// <summary>Whether is using sideband</summary>
	/// <value>
	/// whether to add a sideband designator to each non-flush and
	///         non-delim packet
	/// </value>
	/// <seealso cref="PacketLineOut.IsUsingSideband"/>
	public virtual bool IsUsingSideband {
		get {
			return usingSideband;
		}
		set {
			this.usingSideband = value;
		}
	}

	/// <summary>Write a UTF-8 encoded string as a single length-delimited packet.</summary>
	/// <param name="s">string to write.</param>
	/// <exception cref="System.IO.IOException">
	/// the packet could not be written, the stream is corrupted as
	///             the packet may have been only partially written.
	/// </exception>
	public virtual void WriteString(string s) {
		WritePacket(Constants.Encode(s));
	}

	/// <summary>Write a binary packet to the stream.</summary>
	/// <param name="packet">
	/// the packet to write; the length of the packet is equal to the
	///            size of the byte array.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the packet could not be written, the stream is corrupted as
	///             the packet may have been only partially written.
	/// </exception>
	public virtual void WritePacket(byte[] packet) {
		WritePacket(packet, 0, packet.Length);
	}

	/// <summary>Write a binary packet to the stream.</summary>
	/// <param name="buf">the packet to write</param>
	/// <param name="pos">first index within <c>buf</c>.</param>
	/// <param name="len">number of bytes to write.</param>
	/// <exception cref="System.IO.IOException">
	/// the packet could not be written, the stream is corrupted as
	///             the packet may have been only partially written.
	/// </exception>
	public virtual void WritePacket(byte[] buf, int pos, int len) {
		if (usingSideband) {
			FormatLength(len + 5);
			@out.Write(lenbuffer, 0, 4);
			@out.Write(1);
		}
		else {
			FormatLength(len + 4);
			@out.Write(lenbuffer, 0, 4);
		}
		@out.Write(buf, pos, len);
		if (logEnabled && log.IsDebugEnabled()) {
			// Escape a trailing \n to avoid empty lines in the log.
			if (len > 0 && buf[pos + len - 1] == '\n') {
				log.Debug("git> " + RawParseUtils.Decode(StandardCharsets.UTF_8, buf, pos, len - 1) + "\\n");
				//$NON-NLS-1$
			}
			else {
				log.Debug("git> " + RawParseUtils.Decode(StandardCharsets.UTF_8, buf, pos, len));
				//$NON-NLS-1$
			}
		}
	}

	/// <summary>Write a packet delim marker (0001).</summary>
	/// <exception cref="System.IO.IOException">
	/// the marker could not be written, the stream is corrupted
	///             as the marker may have been only partially written.
	/// </exception>
	public virtual void WriteDelim() {
		FormatLength(1);
		@out.Write(lenbuffer, 0, 4);
		if (logEnabled && log.IsDebugEnabled()) {
			log.Debug("git> 0001");
			//$NON-NLS-1$
		}
	}

	/// <summary>Write a packet end marker, sometimes referred to as a flush command.</summary>
	/// <exception cref="System.IO.IOException">
	/// the end marker could not be written, the stream is corrupted
	///             as the end marker may have been only partially written.
	/// </exception>
	/// <remarks>
	/// <para>
	/// Technically this is a magical packet type which can be detected
	/// separately from an empty string or an empty packet.
	/// </para><para>
	/// Implicitly performs a flush on the underlying OutputStream to ensure the
	/// peer will receive all data written thus far.</para>
	/// </remarks>
	public virtual void End() {
		FormatLength(0);
		@out.Write(lenbuffer, 0, 4);
		if (logEnabled && log.IsDebugEnabled()) {
			log.Debug("git> 0000");
			//$NON-NLS-1$
		}
		if (flushOnEnd) {
			Flush();
		}
	}

	/// <summary>Flush the underlying OutputStream.</summary>
	/// <exception cref="System.IO.IOException">the underlying stream failed to flush.</exception>
	/// <remarks>
	/// Performs a flush on the underlying OutputStream to ensure the peer will
	/// receive all data written thus far.
	/// </remarks>
	public virtual void Flush() {
		@out.Flush();
	}

	private static readonly byte[] hexchar = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')), unchecked((byte)('a')), unchecked((byte)('b')), unchecked((byte)('c')), unchecked((byte)('d')), unchecked((byte)('e')), unchecked((byte)('f')) };

	private void FormatLength(int w) {
		FormatLength(lenbuffer, w);
	}

	internal static void FormatLength(byte[] lenbuffer, int w) {
		int o = 3;
		while (o >= 0 && w != 0) {
			lenbuffer[o--] = hexchar[w & 0xf];
			w >>>= 4;
		}
		while (o >= 0) {
			lenbuffer[o--] = unchecked((byte)('0'));
		}
	}
}
