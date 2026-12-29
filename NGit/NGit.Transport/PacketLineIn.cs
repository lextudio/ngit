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

/*
 * Read Git style pkt-line formatting from an input stream.
 * <p>
 * This class is not thread safe and may issue multiple reads to the underlying
 * stream for each method call made.
 * <p>
 * This class performs no buffering on its own. This makes it suitable to
 * interleave reads performed by this class with reads performed directly
 * against the underlying InputStream.
 */
public class PacketLineIn {
	private static readonly Logger log = LoggerFactory.GetLogger(typeof(PacketLineIn));

	/*
	 * Magic return from {@link #readString()} when a flush packet is found.
	 */
	private static readonly string END = Strings.New();

	/* must not string pool */
	/*
	 * Magic return from {@link #readString()} when a delim packet is found.
	 */
	private static readonly string DELIM = Strings.New();

	/* must not string pool */
	internal class AckNackResult : Sharpen.Enum {
		/* NAK */
		public static readonly AckNackResult NAK = (AckNackResult)new AckNackResult().Init("NAK", 0);

		/* ACK */
		public static readonly AckNackResult ACK = (AckNackResult)new AckNackResult().Init("ACK", 1);

		/* ACK + continue */
		public static readonly AckNackResult ACK_CONTINUE = (AckNackResult)new AckNackResult().Init("ACK_CONTINUE", 2);

		/* ACK + common */
		public static readonly AckNackResult ACK_COMMON = (AckNackResult)new AckNackResult().Init("ACK_COMMON", 3);

		/* ACK + ready */
		public static readonly AckNackResult ACK_READY = (AckNackResult)new AckNackResult().Init("ACK_READY", 4);

		private static readonly AckNackResult[] values_ = { NAK, ACK, ACK_CONTINUE, ACK_COMMON, ACK_READY };

		public static AckNackResult[] Values() {
			return (AckNackResult[])values_.Clone();
		}

		public static AckNackResult ValueOf(string name) {
			return (AckNackResult)Sharpen.Enum.ValueOf(typeof(AckNackResult), name);
		}
	}

	private readonly byte[] lineBuffer = new byte[SideBandOutputStream.SMALL_BUF];

	private readonly InputStream @in;

	private long limit;

	/*
	 * Create a new packet line reader.
	 *
	 * @param in
	 *            the input stream to consume.
	 */
	public PacketLineIn(InputStream @in) : this(@in, 0) {
	}

	/*
	 * Create a new packet line reader.
	 *
	 * @param in
	 *            the input stream to consume.
	 * @param limit
	 *            bytes to read from the input; unlimited if set to 0.
	 * @since 4.7
	 */
	public PacketLineIn(InputStream @in, long limit) {
		this.@in = @in;
		this.limit = limit;
	}

	/*
	 * Parses a ACK/NAK line in protocol V2.
	 *
	 * @param line
	 *            to parse
	 * @param returnedId
	 *            in case of {@link AckNackResult#ACK_COMMON ACK_COMMON}
	 * @return one of {@link AckNackResult#NAK NAK},
	 *         {@link AckNackResult#ACK_COMMON ACK_COMMON}, or
	 *         {@link AckNackResult#ACK_READY ACK_READY}
	 * @throws IOException
	 *             on protocol or transport errors
	 */
	internal static PacketLineIn.AckNackResult ParseACKv2(string line, MutableObjectId returnedId) {
		if ("NAK".Equals(line)) {
			//$NON-NLS-1$
			return PacketLineIn.AckNackResult.NAK;
		}
		if (line.StartsWithOrdinal("ACK ") && line.Length == 44) {
			//$NON-NLS-1$
			returnedId.FromString(line.SubstringTo(4, 44));
			return PacketLineIn.AckNackResult.ACK_COMMON;
		}
		if ("ready".Equals(line)) {
			//$NON-NLS-1$
			return PacketLineIn.AckNackResult.ACK_READY;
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
			return PacketLineIn.AckNackResult.NAK;
		}
		if (line.StartsWithOrdinal("ACK ")) {
			//$NON-NLS-1$
			returnedId.FromString(line.SubstringTo(4, 44));
			if (line.Length == 44) {
				return PacketLineIn.AckNackResult.ACK;
			}
			string arg = line.Substring(44);
			switch (arg) {
			case " continue":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.ACK_CONTINUE;
			case " common":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.ACK_COMMON;
			case " ready":
				//$NON-NLS-1$
				return PacketLineIn.AckNackResult.ACK_READY;
			default:
				break;
			}
		}
		if (line.StartsWithOrdinal("ERR ")) {
			throw new PackProtocolException(line.Substring(4));
		}
		throw new PackProtocolException(MessageFormat.Format(JGitText.Get().expectedACKNAKGot, line));
	}

	/*
	 * Read a single UTF-8 encoded string packet from the input stream.
	 * <p>
	 * If the string ends with an LF, it will be removed before returning the
	 * value to the caller. If this automatic trimming behavior is not desired,
	 * use {@link #readStringRaw()} instead.
	 *
	 * @return the string. {@link #END} if the string was the magic flush
	 *         packet, {@link #DELIM} if the string was the magic DELIM
	 *         packet.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 */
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
			return DELIM;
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

	/*
	 * Get an iterator to read strings from the input stream.
	 *
	 * @return an iterator that calls {@link #readString()} until {@link #END}
	 *         is encountered.
	 *
	 * @throws IOException
	 *             on failure to read the initial packet line.
	 * @since 5.4
	 */
	public virtual PacketLineIn.PacketLineInIterator ReadStrings() {
		return new PacketLineIn.PacketLineInIterator(this);
	}

	/*
	 * Read a single UTF-8 encoded string packet from the input stream.
	 * <p>
	 * Unlike {@link #readString()} a trailing LF will be retained.
	 *
	 * @return the string. {@link #END} if the string was the magic flush
	 *         packet.
	 * @throws java.io.IOException
	 *             the stream cannot be read.
	 */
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

	/*
	 * Check if a string is the delimiter marker.
	 *
	 * @param s
	 *            the string to check
	 * @return true if the given string is {@link #DELIM}, otherwise false.
	 * @since 5.4
	 */
	public static bool IsDelimiter(string s) {
		return ReferenceEquals(s, DELIM);
	}

	/*
	 * Get the delimiter marker.
	 * <p>
	 * Intended for use only in tests.
	 *
	 * @return The delimiter marker.
	 */
	internal static string Delimiter() {
		return DELIM;
	}

	/*
	 * Get the end marker.
	 * <p>
	 * Intended for use only in tests.
	 *
	 * @return The end marker.
	 */
	internal static string End() {
		return END;
	}

	/*
	 * Check if a string is the packet end marker.
	 *
	 * @param s
	 *            the string to check
	 * @return true if the given string is {@link #END}, otherwise false.
	 * @since 5.4
	 */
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

	/*
	 * IOException thrown by read when the configured input limit is exceeded.
	 *
	 * @since 4.7
	 */
	public class InputOverLimitIOException : System.IO.IOException {
	}

	/*
	 * Iterator over packet lines.
	 * <p>
	 * Calls {@link #readString()} on the {@link PacketLineIn} until
	 * {@link #END} is encountered.
	 *
	 * @since 5.4
	 *
	 */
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
