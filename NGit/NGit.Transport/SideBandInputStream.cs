/*
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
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
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using PackProtocolException = NGit.Errors.PackProtocolException;
using RawParseUtils = NGit.Util.RawParseUtils;
using TransportException = NGit.Errors.TransportException;

/// <summary>Unmultiplexes the data portion of a side-band channel.</summary>
/// <seealso cref="SideBandOutputStream"/>
/// <remarks>
/// <para>
/// Reading from this input stream obtains data from channel 1, which is
/// typically the bulk data stream.
/// </para><para>
/// Channel 2 is transparently unpacked and "scraped" to update a progress
/// monitor. The scraping is performed behind the scenes as part of any of the
/// read methods offered by this stream.
/// </para><para>
/// Channel 3 results in an exception being thrown, as the remote side has issued
/// an unrecoverable error.</para>
/// </remarks>
public class SideBandInputStream : InputStream {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SideBandInputStream));

	[Sharpen.JavaName("CH_DATA")] internal const int ChData = 1;

	[Sharpen.JavaName("CH_PROGRESS")] internal const int ChProgress = 2;

	[Sharpen.JavaName("CH_ERROR")] internal const int ChError = 3;

	private static Pattern P_UNBOUNDED = Pattern.Compile("^([\\w ]+): +(\\d+)(?:, done\\.)? *[\r\n]$");

	//$NON-NLS-1$
	private static Pattern P_BOUNDED = Pattern.Compile("^([\\w ]+): +\\d+% +\\( *(\\d+)/ *(\\d+)\\)(?:, done\\.)? *[\r\n]$");

	//$NON-NLS-1$
	private readonly InputStream rawIn;

	private readonly PacketLineIn pckIn;

	private readonly IProgressMonitor monitor;

	private readonly Writer messages;

	private readonly OutputStream @out;

	private string progressBuffer = "";

	//$NON-NLS-1$
	private string currentTask;

	private int lastCnt;

	private bool eof;

	private int channel;

	private int available;

	internal SideBandInputStream(InputStream @in, IProgressMonitor progress, Writer messageStream, OutputStream outputStream) {
		rawIn = @in;
		pckIn = new PacketLineIn(rawIn);
		monitor = progress;
		messages = messageStream;
		currentTask = "";
		//$NON-NLS-1$
		@out = outputStream;
	}

	public override int Read() {
		NeedDataPacket();
		if (eof) {
			return -1;
		}
		available--;
		return rawIn.Read();
	}

	public override int Read(byte[] b, int off, int len) {
		int r = 0;
		while (len > 0) {
			NeedDataPacket();
			if (eof) {
				break;
			}
			int n = rawIn.Read(b, off, JavaMath.Min(len, available));
			if (n < 0) {
				break;
			}
			r += n;
			off += n;
			len -= n;
			available -= n;
		}
		return eof && r == 0 ? -1 : r;
	}

	private void NeedDataPacket() {
		if (eof || (channel == ChData && available > 0)) {
			return;
		}
		for (; ; ) {
			available = pckIn.ReadLength();
			if (available == 0) {
				eof = true;
				return;
			}
			channel = rawIn.Read() & 0xff;
			available -= SideBandOutputStream.HdrSize;
			// length header plus channel indicator
			if (available == 0) {
				continue;
			}
			switch (channel) {
			case ChData:
				return;
			case ChProgress:
				Progress(ReadString(available));
				continue;
			case ChError:
				eof = true;
				throw new TransportException(Remote(ReadString(available)));
			default:
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().invalidChannel, Integer.ValueOf(channel)));
			}
		}
	}

	private void Progress(string pkt) {
		pkt = progressBuffer + pkt;
		for (; ; ) {
			int lf = pkt.IndexOfOrdinal('\n');
			int cr = pkt.IndexOfOrdinal('\r');
			int s;
			if (0 <= lf && 0 <= cr) {
				s = JavaMath.Min(lf, cr);
			}
			else if (0 <= lf) {
				s = lf;
			}
			else if (0 <= cr) {
				s = cr;
			}
			else {
				break;
			}
			DoProgressLine(pkt.SubstringTo(0, s + 1));
			pkt = pkt.Substring(s + 1);
		}
		progressBuffer = pkt;
	}

	private void DoProgressLine(string msg) {
		Matcher matcher;
		matcher = P_BOUNDED.Matcher(Strings.Chars(msg));
		if (matcher.Matches()) {
			string taskname = matcher.Group(1);
			if (!currentTask.Equals(taskname)) {
				currentTask = taskname;
				lastCnt = 0;
				BeginTask(Integer.ParseInt(matcher.Group(3)));
			}
			int cnt = Integer.ParseInt(matcher.Group(2));
			monitor.Update(cnt - lastCnt);
			lastCnt = cnt;
			return;
		}
		matcher = P_UNBOUNDED.Matcher(Strings.Chars(msg));
		if (matcher.Matches()) {
			string taskname = matcher.Group(1);
			if (!currentTask.Equals(taskname)) {
				currentTask = taskname;
				lastCnt = 0;
				BeginTask(IProgressMonitor.Unknown);
			}
			int cnt = Integer.ParseInt(matcher.Group(2));
			monitor.Update(cnt - lastCnt);
			lastCnt = cnt;
			return;
		}
		messages.Write(msg);
		if (@out != null) {
			@out.Write(msg.GetBytes(StandardCharsets.UTF_8));
		}
	}

	private void BeginTask(int totalWorkUnits) {
		monitor.BeginTask(Remote(currentTask), totalWorkUnits);
	}

	/// <summary>Forces any buffered progress messages to be written.</summary>
	internal virtual void DrainMessages() {
		if (!progressBuffer.IsEmpty()) {
			try {
				Progress("\n");
				//$NON-NLS-1$
			}
			catch (System.IO.IOException e) {
				// Just log; otherwise this IOException might hide a real
				// TransportException
				Log.Error(e.Message, e);
			}
		}
	}

	private static string Remote(string msg) {
		string prefix = JGitText.Get().prefixRemote;
		StringBuilder r = new StringBuilder(prefix.Length + msg.Length + 1);
		r.Append(prefix);
		if (prefix.Length > 0 && prefix[prefix.Length - 1] != ' ') {
			r.Append(' ');
		}
		r.Append(msg);
		return r.ToString();
	}

	private string ReadString(int len) {
		byte[] raw = new byte[len];
		IO.ReadFully(rawIn, raw, 0, len);
		return RawParseUtils.Decode(StandardCharsets.UTF_8, raw, 0, len);
	}
}
