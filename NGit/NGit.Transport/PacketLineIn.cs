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
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RawParseUtils = NGit.Util.RawParseUtils;

/// <summary>Read Git style pkt-line formatting from an input stream.</summary>
/// <remarks>
/// <para>
/// This class is not thread safe and may issue multiple reads to the underlying
/// stream for each method call made.
/// </para><para>
/// This class performs no buffering on its own. This makes it suitable to
/// interleave reads performed by this class with reads performed directly
/// against the underlying InputStream.</para>
/// </remarks>
public class PacketLineIn {
	private static readonly Logger log = LoggerFactory.GetLogger(typeof(PacketLineIn));

	/// <summary>Magic return from <see cref="PacketLineIn.ReadString"/> when a flush packet is found.</summary>
	private static readonly string END = Strings.New();

	/* must not string pool */
	/// <summary>Magic return from <see cref="PacketLineIn.ReadString"/> when a delim packet is found.</summary>
	[Sharpen.JavaName("DELIM")] private static readonly string Delim = Strings.New();

	/* must not string pool */
	internal class AckNackResult : Sharpen.Enum {
		/// <summary>NAK</summary>
		[Sharpen.JavaName("NAK")] public static readonly AckNackResult Nak = (AckNackResult)new AckNackResult().Init("NAK", 0);

		/// <summary>ACK</summary>
		[Sharpen.JavaName("ACK")] public static readonly AckNackResult Ack = (AckNackResult)new AckNackResult().Init("ACK", 1);

		/// <summary>ACK + continue</summary>
		[Sharpen.JavaName("ACK_CONTINUE")] public static readonly AckNackResult AckContinue = (AckNackResult)new AckNackResult().Init("ACK_CONTINUE", 2);

		/// <summary>ACK + common</summary>
		[Sharpen.JavaName("ACK_COMMON")] public static readonly AckNackResult AckCommon = (AckNackResult)new AckNackResult().Init("ACK_COMMON", 3);

		/// <summary>ACK + ready</summary>
		[Sharpen.JavaName("ACK_READY")] public static readonly AckNackResult AckReady = (AckNackResult)new AckNackResult().Init("ACK_READY", 4);

		private static readonly AckNackResult[] values_ = { Nak, Ack, AckContinue, AckCommon, AckReady };

		public static AckNackResult[] Values() {
			return (AckNackResult[])values_.Clone();
		}

		public static AckNackResult ValueOf(string name) {
			return (AckNackResult)Sharpen.Enum.ValueOf(typeof(AckNackResult), name);
		}
	}

	private readonly byte[] lineBuffer = new byte[SideBandOutputStream.SmallBuf];

	private readonly InputStream @in;

	private long limit;

	/// <summary>Create a new packet line reader.</summary>
	/// <param name="in">the input stream to consume.</param>
	public PacketLineIn(InputStream @in) : this(@in, 0) {
	}

	/// <summary>Create a new packet line reader.</summary>
	/// <param name="in">the input stream to consume.</param>
	/// <param name="limit">bytes to read from the input; unlimited if set to 0.</param>
	public PacketLineIn(InputStream @in, long limit) {
		this.@in = @in;
		this.limit = limit;
	}

	/// <summary>Parses a ACK/NAK line in protocol V2.</summary>
	/// <param name="line">to parse</param>
	/// <param name="returnedId">in case of <see cref="PacketLineIn.AckNackResult.AckCommon">ACK_COMMON</see></param>
	/// <returns>
	/// one of <see cref="PacketLineIn.AckNackResult.Nak">NAK</see>,
	///         <see cref="PacketLineIn.AckNackResult.AckCommon">ACK_COMMON</see>, or
	///         <see cref="PacketLineIn.AckNackResult.AckReady">ACK_READY</see>
	/// </returns>
	/// <exception cref="System.IO.IOException">on protocol or transport errors</exception>
	internal static PacketLineIn.AckNackResult ParseACKv2(string line, MutableObjectId returnedId) {
		if ("NAK".Equals(line)) {
			//$NON-NLS-1$
			return PacketLineIn.AckNackResult.Nak;
		}
		if (line.StartsWithOrdinal("ACK ") && line.Length == 44) {
			//$NON-NLS-1$
			returnedId.FromString(line.SubstringTo(4, 44));
			return PacketLineIn.AckNackResult.AckCommon;
		}
		if ("ready".Equals(line)) {
			//$NON-NLS-1$
			return PacketLineIn.AckNackResult.AckReady;
		}
		if (line.StartsWithOrdinal("ERR ")) {
			//$NON-NLS-1$
			throw new PackProtocolException(line.Substring(4));
		}
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedACKNAKGot, line));
	}

	internal virtual PacketLineIn.AckNackResult ReadACK(MutableObjectId returnedId) {
		string line = ReadString();
		if (line.Length == 0) {
			throw new PackProtocolException(JGitText.Get().expectedACKNAKFoundEOF);
		}
		if ("NAK".Equals(line)) {
			return PacketLineIn.AckNackResult.Nak;
		}
		if (line.StartsWithOrdinal("ACK ")) {
			//$NON-NLS-1$
			returnedId.FromString(line.SubstringTo(4, 44));
			if (line.Length == 44) {
				return PacketLineIn.AckNackResult.Ack;
			}
			string arg = line.Substring(44);
			switch (arg) {
			case " continue":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.AckContinue;
			case " common":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.AckCommon;
			case " ready":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.AckReady;
			default:
				break;
			}
		}
		if (line.StartsWithOrdinal("ERR ")) {
			throw new PackProtocolException(line.Substring(4));
		}
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedACKNAKGot, line));
	}

	/// <summary>Read a single UTF-8 encoded string packet from the input stream.</summary>
	/// <returns>
	/// the string. <c>END</c> if the string was the magic flush
	///         packet, <c>DELIM</c> if the string was the magic DELIM
	///         packet.
	/// </returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <remarks>
	/// If the string ends with an LF, it will be removed before returning the
	/// value to the caller. If this automatic trimming behavior is not desired,
	/// use <see cref="PacketLineIn.ReadStringRaw"/> instead.
	/// </remarks>
	public virtual string ReadString() {
		int len = ReadLength();
		if (len == 0) {
			log.Debug("git< 0000");
			//$NON-NLS-1$
			return END;
		}
		if (len == 1) {
			log.Debug("git< 0001");
			//$NON-NLS-1$
			return Delim;
		}
		len -= 4;
		// length header (4 bytes)
		if (len == 0) {
			log.Debug("git< ");
			//$NON-NLS-1$
			return "";
			//$NON-NLS-1$
		}
		byte[] raw;
		if (len <= lineBuffer.Length) {
			raw = lineBuffer;
		}
		else {
			raw = new byte[len];
		}
		IO.ReadFully(@in, raw, 0, len);
		if (raw[len - 1] == '\n') {
			len--;
		}
		string s = RawParseUtils.Decode(StandardCharsets.UTF_8, raw, 0, len);
		log.Debug("git< " + s);
		//$NON-NLS-1$
		return s;
	}

	/// <summary>Get an iterator to read strings from the input stream.</summary>
	/// <returns>
	/// an iterator that calls <see cref="PacketLineIn.ReadString"/> until <c>END</c>
	///         is encountered.
	/// </returns>
	/// <exception cref="System.IO.IOException">on failure to read the initial packet line.</exception>
	public virtual PacketLineIn.PacketLineInIterator ReadStrings() {
		return new PacketLineIn.PacketLineInIterator(this);
	}

	/// <summary>Read a single UTF-8 encoded string packet from the input stream.</summary>
	/// <returns>
	/// the string. <c>END</c> if the string was the magic flush
	///         packet.
	/// </returns>
	/// <exception cref="System.IO.IOException">the stream cannot be read.</exception>
	/// <remarks>Unlike <see cref="PacketLineIn.ReadString"/> a trailing LF will be retained.</remarks>
	public virtual string ReadStringRaw() {
		int len = ReadLength();
		if (len == 0) {
			log.Debug("git< 0000");
			//$NON-NLS-1$
			return END;
		}
		len -= 4;
		// length header (4 bytes)
		byte[] raw;
		if (len <= lineBuffer.Length) {
			raw = lineBuffer;
		}
		else {
			raw = new byte[len];
		}
		IO.ReadFully(@in, raw, 0, len);
		string s = RawParseUtils.Decode(StandardCharsets.UTF_8, raw, 0, len);
		log.Debug("git< " + s);
		//$NON-NLS-1$
		return s;
	}

	/// <summary>Check if a string is the delimiter marker.</summary>
	/// <param name="s">the string to check</param>
	/// <returns>true if the given string is <c>DELIM</c>, otherwise false.</returns>
	public static bool IsDelimiter(string s) {
		return ReferenceEquals(s, Delim);
	}

	/// <summary>Get the delimiter marker.</summary>
	/// <returns>The delimiter marker.</returns>
	/// <remarks>Intended for use only in tests.</remarks>
	internal static string Delimiter() {
		return Delim;
	}

	/// <summary>Get the end marker.</summary>
	/// <returns>The end marker.</returns>
	/// <remarks>Intended for use only in tests.</remarks>
	internal static string End() {
		return END;
	}

	/// <summary>Check if a string is the packet end marker.</summary>
	/// <param name="s">the string to check</param>
	/// <returns>true if the given string is <c>END</c>, otherwise false.</returns>
	public static bool IsEnd(string s) {
		return ReferenceEquals(s, END);
	}

	internal virtual void DiscardUntilEnd() {
		for (; ; ) {
			int n = ReadLength();
			if (n == 0) {
				break;
			}
			IO.SkipFully(@in, n - 4);
		}
	}

	internal virtual int ReadLength() {
		IO.ReadFully(@in, lineBuffer, 0, 4);
		int len;
		try {
			len = RawParseUtils.ParseHexInt16(lineBuffer, 0);
		}
		catch (System.IndexOutOfRangeException err) {
			throw InvalidHeader(err);
		}
		if (len == 0) {
			return 0;
		}
		else if (len == 1) {
			return 1;
		}
		else if (len < 4) {
			throw InvalidHeader();
		}
		if (limit != 0) {
			int n = len - 4;
			if (limit < n) {
				limit = -1;
				try {
					IO.SkipFully(@in, n);
				}
				catch (System.IO.IOException e) {
					// Ignore failure discarding packet over limit.
				}
				throw new PacketLineIn.InputOverLimitIOException();
			}
			// if set limit must not be 0 (means unlimited).
			limit = n < limit ? limit - n : -1;
		}
		return len;
	}

	private System.IO.IOException InvalidHeader() {
		return new System.IO.IOException(MessageFormat.Format(JGitText.Get().invalidPacketLineHeader, "" + (unchecked((char)(sbyte)lineBuffer[0])) + (unchecked((char)(sbyte)lineBuffer[1])) + (unchecked((char)(sbyte)lineBuffer[2])) + (unchecked((char)(sbyte)lineBuffer[3]))));
	}

	private System.IO.IOException InvalidHeader(System.Exception cause) {
		System.IO.IOException ioe = InvalidHeader();
		ioe.InitCause(cause);
		return ioe;
	}

	/// <summary>IOException thrown by read when the configured input limit is exceeded.</summary>
	public class InputOverLimitIOException : System.IO.IOException {
	}

	/// <summary>Iterator over packet lines.</summary>
	/// <remarks>
	/// Calls <see cref="PacketLineIn.ReadString"/> on the <see cref="PacketLineIn"/> until
	/// <c>END</c> is encountered.
	/// </remarks>
	public class PacketLineInIterator : Iterable<string> {
		internal PacketLineIn @in;

		internal string current;

		internal PacketLineInIterator(PacketLineIn @in) {
			this.@in = @in;
			current = @in.ReadString();
		}

		internal sealed class Iterator_1 : global::Sharpen.Iterator<string> {
			internal Iterator_1(PacketLineIn.PacketLineInIterator outer_) {
				this.outer_ = outer_;
			}

			public bool HasNext() {
				return !PacketLineIn.IsEnd(outer_.current);
			}

			public string Next() {
				string next = outer_.current;
				try {
					outer_.current = outer_.@in.ReadString();
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return next;
			}

			internal readonly PacketLineIn.PacketLineInIterator outer_;
		}

		public virtual global::Sharpen.Iterator<string> Iterator() {
			return new Iterator_1(this);
		}
	}
}
