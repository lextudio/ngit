/*
 * Copyright (C) 2015, Google Inc. and others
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
using PackProtocolException = NGit.Errors.PackProtocolException;
using Repository = NGit.Repository;

/*
 * Parser for signed push certificates.
 *
 * @since 4.0
 */
public class PushCertificateParser {
	internal const string BEGIN_SIGNATURE = "-----BEGIN PGP SIGNATURE-----";

	//$NON-NLS-1$
	internal const string END_SIGNATURE = "-----END PGP SIGNATURE-----";

	//$NON-NLS-1$
	internal const string VERSION = "certificate version";

	//$NON-NLS-1$
	internal const string PUSHER = "pusher";

	//$NON-NLS-1$
	internal const string PUSHEE = "pushee";

	//$NON-NLS-1$
	internal const string NONCE = "nonce";

	//$NON-NLS-1$
	internal const string PUSH_OPTION = "push-option";

	//$NON-NLS-1$
	internal const string END_CERT = "push-cert-end";

	//$NON-NLS-1$
	private const string VERSION_0_1 = "0.1";

	//$NON-NLS-1$
	internal interface StringReader {
		/*
		 * @return the next string from the input, up to an optional newline, with
		 *         newline stripped if present
		 *
		 * @throws EOFException
		 *             if EOF was reached.
		 * @throws IOException
		 *             if an error occurred during reading.
		 */
		string Read();
	}

	internal sealed class StringReaderLambda(System.Func<string> body) : StringReader {
		public string Read() {
			return body();
		}
	}

	internal class PacketLineReader : PushCertificateParser.StringReader {
		internal readonly PacketLineIn pckIn;

		internal PacketLineReader(PacketLineIn pckIn) {
			this.pckIn = pckIn;
		}

		public virtual string Read() {
			return pckIn.ReadString();
		}
	}

	internal class StreamReader : PushCertificateParser.StringReader {
		internal readonly Reader reader;

		internal StreamReader(Reader reader) {
			this.reader = reader;
		}

		public virtual string Read() {
			// Presize for a command containing 2 SHA-1s and some refname.
			string line = IO.ReadLine(reader, 41 * 2 + 64);
			if (line.IsEmpty()) {
				throw new System.IO.EndOfStreamException();
			}
			else if (line[line.Length - 1] == '\n') {
				line = line.SubstringTo(0, line.Length - 1);
			}
			return line;
		}
	}

	/*
	 * Parse a push certificate from a reader.
	 * <p>
	 * Differences from the {@link org.eclipse.jgit.transport.PacketLineIn}
	 * receiver methods:
	 * <ul>
	 * <li>Does not use pkt-line framing.</li>
	 * <li>Reads an entire cert in one call rather than depending on a loop in
	 * the caller.</li>
	 * <li>Does not assume a {@code "push-cert-end"} line.</li>
	 * </ul>
	 *
	 * @param r
	 *            input reader; consumed only up until the end of the next
	 *            signature in the input.
	 * @return the parsed certificate, or null if the reader was at EOF.
	 * @throws org.eclipse.jgit.errors.PackProtocolException
	 *             if the certificate is malformed.
	 * @throws java.io.IOException
	 *             if there was an error reading from the input.
	 * @since 4.1
	 */
	public static PushCertificate FromReader(Reader r) {
		return (new PushCertificateParser()).Parse(r);
	}

	/*
	 * Parse a push certificate from a string.
	 *
	 * @see #fromReader(Reader)
	 * @param str
	 *            input string.
	 * @return the parsed certificate.
	 * @throws org.eclipse.jgit.errors.PackProtocolException
	 *             if the certificate is malformed.
	 * @throws java.io.IOException
	 *             if there was an error reading from the input.
	 * @since 4.1
	 */
	public static PushCertificate FromString(string str) {
		return FromReader(new global::Sharpen.StringReader(str));
	}

	private bool received;

	private string version;

	private PushCertificateIdent pusher;

	private string pushee;

	/* The nonce that was sent to the client. */
	private string sentNonce;

	/*
	 * The nonce the pusher signed.
	 * <p>
	 * This may vary from {@link #sentNonce}; see git-core documentation for
	 * reasons.
	 */
	private string receivedNonce;

	private PushCertificate.NonceStatus nonceStatus;

	private string signature;

	/* Database we write the push certificate into. */
	private readonly Repository db;

	/*
	 * The maximum time difference which is acceptable between advertised nonce
	 * and received signed nonce.
	 */
	private readonly int nonceSlopLimit;

	private readonly bool enabled;

	private readonly NonceGenerator nonceGenerator;

	private readonly List<ReceiveCommand> commands = new ArrayList<ReceiveCommand>();

	private readonly List<string> pushOptions = new ArrayList<string>();

	/*
	 * <p>Constructor for PushCertificateParser.</p>
	 *
	 * @param into
	 *            destination repository for the push.
	 * @param cfg
	 *            configuration for signed push.
	 * @since 4.1
	 */
	public PushCertificateParser(Repository into, SignedPushConfig cfg) {
		if (cfg != null) {
			nonceSlopLimit = cfg.CertNonceSlopLimit;
			nonceGenerator = cfg.NonceGenerator;
		}
		else {
			nonceSlopLimit = 0;
			nonceGenerator = null;
		}
		db = into;
		enabled = nonceGenerator != null;
	}

	private PushCertificateParser() {
		db = null;
		nonceSlopLimit = 0;
		nonceGenerator = null;
		enabled = true;
	}

	/*
	 * Parse a push certificate from a reader.
	 *
	 * @see #fromReader(Reader)
	 * @param r
	 *            input reader; consumed only up until the end of the next
	 *            signature in the input.
	 * @return the parsed certificate, or null if the reader was at EOF.
	 * @throws org.eclipse.jgit.errors.PackProtocolException
	 *             if the certificate is malformed.
	 * @throws java.io.IOException
	 *             if there was an error reading from the input.
	 * @since 4.1
	 */
	public virtual PushCertificate Parse(Reader r) {
		PushCertificateParser.StreamReader reader = new PushCertificateParser.StreamReader(r);
		ReceiveHeader(reader, true);
		string line;
		try {
			while (!(line = reader.Read()).IsEmpty()) {
				if (line.Equals(BEGIN_SIGNATURE)) {
					ReceiveSignature(reader);
					break;
				}
				AddCommand(line);
			}
		}
		catch (System.IO.EndOfStreamException e) {
			// EOF reached, but might have been at a valid state. Let build call below
			// sort it out.
		}
		return Build();
	}

	/*
	 * Build the parsed certificate
	 *
	 * @return the parsed certificate, or null if push certificates are
	 *         disabled.
	 * @throws java.io.IOException
	 *             if the push certificate has missing or invalid fields.
	 * @since 4.1
	 */
	public virtual PushCertificate Build() {
		if (!received || !enabled) {
			return null;
		}
		try {
			return new PushCertificate(version, pusher, pushee, receivedNonce, nonceStatus, Collections.UnmodifiableList<ReceiveCommand>(commands), Collections.UnmodifiableList<string>(pushOptions), signature);
		}
		catch (System.ArgumentException e) {
			throw new System.IO.IOException(e.Message, e);
		}
	}

	/*
	 * Whether the repository is configured to use signed pushes in this
	 * context.
	 *
	 * @return if the repository is configured to use signed pushes in this
	 *         context.
	 * @since 4.0
	 */
	public virtual bool Enabled() {
		return enabled;
	}

	/*
	 * Get the whole string for the nonce to be included into the capability
	 * advertisement
	 *
	 * @return the whole string for the nonce to be included into the capability
	 *         advertisement, or null if push certificates are disabled.
	 * @since 4.0
	 */
	public virtual string AdvertiseNonce {
		get {
			string nonce = SentNonce();
			if (nonce == null) {
				return null;
			}
			return GitProtocolConstants.CAPABILITY_PUSH_CERT + '=' + nonce;
		}
	}

	private string SentNonce() {
		if (sentNonce == null && nonceGenerator != null) {
			sentNonce = nonceGenerator.CreateNonce(db, TimeUnit.MILLISECONDS.ToSeconds(JavaSystem.CurrentTimeMillis()));
		}
		return sentNonce;
	}

	private static string ParseHeader(PushCertificateParser.StringReader reader, string header) {
		return ParseHeader(reader.Read(), header);
	}

	private static string ParseHeader(string s, string header) {
		if (s.IsEmpty()) {
			throw new System.IO.EndOfStreamException();
		}
		if (s.Length <= header.Length || !s.StartsWithOrdinal(header) || s[header.Length] != ' ') {
			throw new PackProtocolException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidField, header));
		}
		return s.Substring(header.Length + 1);
	}

	/*
	 * Receive a list of commands from the input encapsulated in a push
	 * certificate.
	 * <p>
	 * This method doesn't parse the first line {@code "push-cert \NUL
	 * <capabilities>"}, but assumes the first line including the
	 * capabilities has already been handled by the caller.
	 *
	 * @param pckIn
	 *            where we take the push certificate header from.
	 * @param stateless
	 *            affects nonce verification. When {@code stateless = true} the
	 *            {@code NonceGenerator} will allow for some time skew caused by
	 *            clients disconnected and reconnecting in the stateless smart
	 *            HTTP protocol.
	 * @throws java.io.IOException
	 *             if the certificate from the client is badly malformed or the
	 *             client disconnects before sending the entire certificate.
	 * @since 4.0
	 */
	public virtual void ReceiveHeader(PacketLineIn pckIn, bool stateless) {
		ReceiveHeader(new PushCertificateParser.PacketLineReader(pckIn), stateless);
	}

	private void ReceiveHeader(PushCertificateParser.StringReader reader, bool stateless) {
		try {
			try {
				version = ParseHeader(reader, VERSION);
			}
			catch (System.IO.EndOfStreamException e) {
				return;
			}
			received = true;
			if (!version.Equals(VERSION_0_1)) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidFieldValue, VERSION, version));
			}
			string rawPusher = ParseHeader(reader, PUSHER);
			pusher = PushCertificateIdent.Parse(rawPusher);
			if (pusher == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidFieldValue, PUSHER, rawPusher));
			}
			string next = reader.Read();
			if (next.StartsWithOrdinal(PUSHEE)) {
				pushee = ParseHeader(next, PUSHEE);
				receivedNonce = ParseHeader(reader, NONCE);
			}
			else {
				receivedNonce = ParseHeader(next, NONCE);
			}
			nonceStatus = nonceGenerator != null ? nonceGenerator.Verify(receivedNonce, SentNonce(), db, stateless, nonceSlopLimit) : PushCertificate.NonceStatus.UNSOLICITED;
			// Read push-option lines (if any) before the empty line separator
			string line;
			while (!(line = reader.Read()).IsEmpty()) {
				if (line.StartsWithOrdinal(PUSH_OPTION + " ")) {
					//$NON-NLS-1$
					pushOptions.Add(ParseHeader(line, PUSH_OPTION));
				}
				else {
					// Not a push-option, should be empty line
					throw new PackProtocolException(JGitText.Get().pushCertificateInvalidHeader);
				}
			}
		}
		catch (System.IO.EndOfStreamException eof) {
			throw new PackProtocolException(JGitText.Get().pushCertificateInvalidHeader, eof);
		}
	}

	/*
	 * Read the PGP signature.
	 * <p>
	 * This method assumes the line
	 * {@code "-----BEGIN PGP SIGNATURE-----"} has already been parsed,
	 * and continues parsing until an {@code "-----END PGP SIGNATURE-----"} is
	 * found, followed by {@code "push-cert-end"}.
	 *
	 * @param pckIn
	 *            where we read the signature from.
	 * @throws java.io.IOException
	 *             if the signature is invalid.
	 * @since 4.0
	 */
	public virtual void ReceiveSignature(PacketLineIn pckIn) {
		PushCertificateParser.StringReader reader = new PushCertificateParser.PacketLineReader(pckIn);
		ReceiveSignature(reader);
		if (!reader.Read().Equals(END_CERT)) {
			throw new PackProtocolException(JGitText.Get().pushCertificateInvalidSignature);
		}
	}

	private void ReceiveSignature(PushCertificateParser.StringReader reader) {
		received = true;
		try {
			StringBuilder sig = (new StringBuilder(BEGIN_SIGNATURE)).Append('\n');
			string line;
			while (!(line = reader.Read()).Equals(END_SIGNATURE)) {
				sig.Append(line).Append('\n');
			}
			signature = sig.Append(END_SIGNATURE).Append('\n').ToString();
		}
		catch (System.IO.EndOfStreamException eof) {
			throw new PackProtocolException(JGitText.Get().pushCertificateInvalidSignature, eof);
		}
	}

	/*
	 * Add a command to the signature.
	 *
	 * @param cmd
	 *            the command.
	 * @since 4.1
	 */
	public virtual void AddCommand(ReceiveCommand cmd) {
		commands.Add(cmd);
	}

	/*
	 * Add a command to the signature.
	 *
	 * @param line
	 *            the line read from the wire that produced this
	 *            command, with optional trailing newline already trimmed.
	 * @throws org.eclipse.jgit.errors.PackProtocolException
	 *             if the raw line cannot be parsed to a command.
	 * @since 4.0
	 */
	public virtual void AddCommand(string line) {
		commands.Add(ReceivePack.ParseCommand(line));
	}
}
