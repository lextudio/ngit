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

/// <summary>Parser for signed push certificates.</summary>
public class PushCertificateParser {
	[Sharpen.JavaName("BEGIN_SIGNATURE")] internal const string BeginSignature = "-----BEGIN PGP SIGNATURE-----";

	//$NON-NLS-1$
	[Sharpen.JavaName("END_SIGNATURE")] internal const string EndSignature = "-----END PGP SIGNATURE-----";

	//$NON-NLS-1$
	[Sharpen.JavaName("VERSION")] internal const string Version = "certificate version";

	//$NON-NLS-1$
	[Sharpen.JavaName("PUSHER")] internal const string Pusher = "pusher";

	//$NON-NLS-1$
	[Sharpen.JavaName("PUSHEE")] internal const string Pushee = "pushee";

	//$NON-NLS-1$
	[Sharpen.JavaName("NONCE")] internal const string Nonce = "nonce";

	//$NON-NLS-1$
	[Sharpen.JavaName("PUSH_OPTION")] internal const string PushOption = "push-option";

	//$NON-NLS-1$
	[Sharpen.JavaName("END_CERT")] internal const string EndCert = "push-cert-end";

	//$NON-NLS-1$
	[Sharpen.JavaName("VERSION_0_1")] private const string Version0_1 = "0.1";

	//$NON-NLS-1$
	[Sharpen.JavaName("StringReader")]
	internal interface IStringReader {
		/// <returns>
		/// the next string from the input, up to an optional newline, with
		///         newline stripped if present
		/// </returns>
		/// <exception cref="System.IO.EndOfStreamException">if EOF was reached.</exception>
		/// <exception cref="System.IO.IOException">if an error occurred during reading.</exception>
		string Read();
	}

	internal sealed class StringReaderLambda(System.Func<string> body) : IStringReader {
		public string Read() {
			return body();
		}
	}

	internal class PacketLineReader : PushCertificateParser.IStringReader {
		internal readonly PacketLineIn pckIn;

		internal PacketLineReader(PacketLineIn pckIn) {
			this.pckIn = pckIn;
		}

		public virtual string Read() {
			return pckIn.ReadString();
		}
	}

	internal class StreamReader : PushCertificateParser.IStringReader {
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

	/// <summary>Parse a push certificate from a reader.</summary>
	/// <param name="r">
	/// input reader; consumed only up until the end of the next
	///            signature in the input.
	/// </param>
	/// <returns>the parsed certificate, or null if the reader was at EOF.</returns>
	/// <exception cref="PackProtocolException">if the certificate is malformed.</exception>
	/// <exception cref="System.IO.IOException">if there was an error reading from the input.</exception>
	/// <remarks>
	/// <para>
	/// Differences from the <see cref="PacketLineIn"/>
	/// receiver methods:
	/// </para><list type="bullet">
	/// <item><description>Does not use pkt-line framing.</description></item>
	/// <item><description>Reads an entire cert in one call rather than depending on a loop in
	/// the caller.</description></item>
	/// <item><description>Does not assume a <c>"push-cert-end"</c> line.</description></item>
	/// </list>
	/// </remarks>
	public static PushCertificate FromReader(Reader r) {
		return (new PushCertificateParser()).Parse(r);
	}

	/// <summary>Parse a push certificate from a string.</summary>
	/// <seealso cref="PushCertificateParser.FromReader"/>
	/// <param name="str">input string.</param>
	/// <returns>the parsed certificate.</returns>
	/// <exception cref="PackProtocolException">if the certificate is malformed.</exception>
	/// <exception cref="System.IO.IOException">if there was an error reading from the input.</exception>
	public static PushCertificate FromString(string str) {
		return FromReader(new StringReader(str));
	}

	private bool received;

	private string version;

	private PushCertificateIdent pusher;

	private string pushee;

	/// <summary>The nonce that was sent to the client.</summary>
	private string sentNonce;

	/// <summary>The nonce the pusher signed.</summary>
	/// <remarks>
	/// This may vary from <c>sentNonce</c>; see git-core documentation for
	/// reasons.
	/// </remarks>
	private string receivedNonce;

	private PushCertificate.NonceStatus nonceStatus;

	private string signature;

	/// <summary>Database we write the push certificate into.</summary>
	private readonly Repository db;

	/// <summary>
	/// The maximum time difference which is acceptable between advertised nonce
	/// and received signed nonce.
	/// </summary>
	private readonly int nonceSlopLimit;

	private readonly bool enabled;

	private readonly INonceGenerator nonceGenerator;

	private readonly List<ReceiveCommand> commands = new ArrayList<ReceiveCommand>();

	private readonly List<string> pushOptions = new ArrayList<string>();

	/// <summary>Constructor for PushCertificateParser.</summary>
	/// <param name="into">destination repository for the push.</param>
	/// <param name="cfg">configuration for signed push.</param>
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

	/// <summary>Parse a push certificate from a reader.</summary>
	/// <seealso cref="PushCertificateParser.FromReader"/>
	/// <param name="r">
	/// input reader; consumed only up until the end of the next
	///            signature in the input.
	/// </param>
	/// <returns>the parsed certificate, or null if the reader was at EOF.</returns>
	/// <exception cref="PackProtocolException">if the certificate is malformed.</exception>
	/// <exception cref="System.IO.IOException">if there was an error reading from the input.</exception>
	public virtual PushCertificate Parse(Reader r) {
		PushCertificateParser.StreamReader reader = new PushCertificateParser.StreamReader(r);
		ReceiveHeader(reader, true);
		string line;
		try {
			while (!(line = reader.Read()).IsEmpty()) {
				if (line.Equals(BeginSignature)) {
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

	/// <summary>Build the parsed certificate</summary>
	/// <returns>
	/// the parsed certificate, or null if push certificates are
	///         disabled.
	/// </returns>
	/// <exception cref="System.IO.IOException">if the push certificate has missing or invalid fields.</exception>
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

	/// <summary>
	/// Whether the repository is configured to use signed pushes in this
	/// context.
	/// </summary>
	/// <returns>
	/// if the repository is configured to use signed pushes in this
	///         context.
	/// </returns>
	public virtual bool Enabled() {
		return enabled;
	}

	/// <summary>
	/// Get the whole string for the nonce to be included into the capability
	/// advertisement
	/// </summary>
	/// <value>
	/// the whole string for the nonce to be included into the capability
	///         advertisement, or null if push certificates are disabled.
	/// </value>
	public virtual string AdvertiseNonce {
		get {
			string nonce = SentNonce();
			if (nonce == null) {
				return null;
			}
			return GitProtocolConstants.CapabilityPushCert + '=' + nonce;
		}
	}

	private string SentNonce() {
		if (sentNonce == null && nonceGenerator != null) {
			sentNonce = nonceGenerator.CreateNonce(db, TimeUnit.MILLISECONDS.ToSeconds(JavaSystem.CurrentTimeMillis()));
		}
		return sentNonce;
	}

	private static string ParseHeader(PushCertificateParser.IStringReader reader, string header) {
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

	/// <summary>
	/// Receive a list of commands from the input encapsulated in a push
	/// certificate.
	/// </summary>
	/// <param name="pckIn">where we take the push certificate header from.</param>
	/// <param name="stateless">
	/// affects nonce verification. When <c>stateless = true</c> the
	///            <c>NonceGenerator</c> will allow for some time skew caused by
	///            clients disconnected and reconnecting in the stateless smart
	///            HTTP protocol.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// if the certificate from the client is badly malformed or the
	///             client disconnects before sending the entire certificate.
	/// </exception>
	/// <remarks>
	/// This method doesn't parse the first line <c>"push-cert \NUL
	/// &lt;capabilities&gt;"</c>, but assumes the first line including the
	/// capabilities has already been handled by the caller.
	/// </remarks>
	public virtual void ReceiveHeader(PacketLineIn pckIn, bool stateless) {
		ReceiveHeader(new PushCertificateParser.PacketLineReader(pckIn), stateless);
	}

	private void ReceiveHeader(PushCertificateParser.IStringReader reader, bool stateless) {
		try {
			try {
				version = ParseHeader(reader, Version);
			}
			catch (System.IO.EndOfStreamException e) {
				return;
			}
			received = true;
			if (!version.Equals(Version0_1)) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidFieldValue, Version, version));
			}
			string rawPusher = ParseHeader(reader, Pusher);
			pusher = PushCertificateIdent.Parse(rawPusher);
			if (pusher == null) {
				throw new PackProtocolException(MessageFormat.Format(JGitText.Get().pushCertificateInvalidFieldValue, Pusher, rawPusher));
			}
			string next = reader.Read();
			if (next.StartsWithOrdinal(Pushee)) {
				pushee = ParseHeader(next, Pushee);
				receivedNonce = ParseHeader(reader, Nonce);
			}
			else {
				receivedNonce = ParseHeader(next, Nonce);
			}
			nonceStatus = nonceGenerator != null ? nonceGenerator.Verify(receivedNonce, SentNonce(), db, stateless, nonceSlopLimit) : PushCertificate.NonceStatus.Unsolicited;
			// Read push-option lines (if any) before the empty line separator
			string line;
			while (!(line = reader.Read()).IsEmpty()) {
				if (line.StartsWithOrdinal(PushOption + " ")) {
					//$NON-NLS-1$
					pushOptions.Add(ParseHeader(line, PushOption));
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

	/// <summary>Read the PGP signature.</summary>
	/// <param name="pckIn">where we read the signature from.</param>
	/// <exception cref="System.IO.IOException">if the signature is invalid.</exception>
	/// <remarks>
	/// This method assumes the line
	/// <c>"-----BEGIN PGP SIGNATURE-----"</c> has already been parsed,
	/// and continues parsing until an <c>"-----END PGP SIGNATURE-----"</c> is
	/// found, followed by <c>"push-cert-end"</c>.
	/// </remarks>
	public virtual void ReceiveSignature(PacketLineIn pckIn) {
		PushCertificateParser.IStringReader reader = new PushCertificateParser.PacketLineReader(pckIn);
		ReceiveSignature(reader);
		if (!reader.Read().Equals(EndCert)) {
			throw new PackProtocolException(JGitText.Get().pushCertificateInvalidSignature);
		}
	}

	private void ReceiveSignature(PushCertificateParser.IStringReader reader) {
		received = true;
		try {
			StringBuilder sig = (new StringBuilder(BeginSignature)).Append('\n');
			string line;
			while (!(line = reader.Read()).Equals(EndSignature)) {
				sig.Append(line).Append('\n');
			}
			signature = sig.Append(EndSignature).Append('\n').ToString();
		}
		catch (System.IO.EndOfStreamException eof) {
			throw new PackProtocolException(JGitText.Get().pushCertificateInvalidSignature, eof);
		}
	}

	/// <summary>Add a command to the signature.</summary>
	/// <param name="cmd">the command.</param>
	public virtual void AddCommand(ReceiveCommand cmd) {
		commands.Add(cmd);
	}

	/// <summary>Add a command to the signature.</summary>
	/// <param name="line">
	/// the line read from the wire that produced this
	///            command, with optional trailing newline already trimmed.
	/// </param>
	/// <exception cref="PackProtocolException">if the raw line cannot be parsed to a command.</exception>
	public virtual void AddCommand(string line) {
		commands.Add(ReceivePack.ParseCommand(line));
	}
}
