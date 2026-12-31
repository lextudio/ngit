/*
 * Copyright (C) 2021, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Transport.Sshd.Agent;

using Sharpen;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using BufferException = SshdSharp.Common.Util.Buffer.BufferException;
using BufferUtils = SshdSharp.Common.Util.Buffer.BufferUtils;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using DERParser = SshdSharp.Common.Util.Io.Der.DERParser;
using IConnector = NGit.Transport.Sshd.Agent.IConnector;
using IKeyPairProvider = SshdSharp.Common.Keyprovider.IKeyPairProvider;
using ISessionContext = SshdSharp.Common.Session.ISessionContext;
using ISshAgent = SshdSharp.Agent.ISshAgent;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using SshAgentConstants = SshdSharp.Agent.SshAgentConstants;
using SshAgentKeyConstraint = SshdSharp.Agent.SshAgentKeyConstraint;
using SshException = SshdSharp.Common.SshException;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;

/// <summary>
/// A client for an SSH2 agent. This client supports querying identities,
/// signature requests, and adding keys to an agent (with or without
/// constraints). Removing keys is not supported, and the older SSH1 protocol is
/// not supported.
/// </summary>
/// <seealso href="https://tools.ietf.org/html/draft-miller-ssh-agent-04"/>
public class SshAgentClient : ISshAgent {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshAgentClient));

	// OpenSSH limit
	[Sharpen.JavaName("MAX_NUMBER_OF_KEYS")] private const int MaxNumberOfKeys = 2048;

	private readonly AtomicBoolean closed = new AtomicBoolean();

	private readonly IConnector connector;

	/// <summary>
	/// Creates a new <see cref="SshAgentClient"/> implementing the SSH2 ssh agent
	/// protocol, using the given <see cref="IConnector"/> to connect to the SSH agent
	/// and to exchange messages.
	/// </summary>
	/// <param name="connector"><see cref="IConnector"/> to use</param>
	public SshAgentClient(IConnector connector) {
		this.connector = connector;
	}

	private bool Open(bool debugging) {
		if (closed.Get()) {
			if (debugging) {
				Log.Debug("SSH agent connection already closed");
				//$NON-NLS-1$
			}
			return false;
		}
		bool connected;
		try {
			connected = connector != null && connector.Connect();
			if (!connected && debugging) {
				Log.Debug("No SSH agent");
				//$NON-NLS-1$
			}
		}
		catch (System.IO.IOException e) {
			// Agent not running?
			if (debugging) {
				Log.Debug("No SSH agent", e);
				//$NON-NLS-1$
			}
			throw e;
		}
		return connected;
	}

	public virtual void Close() {
		if (!closed.GetAndSet(true) && connector != null) {
			connector.Close();
		}
	}

	public virtual Iterable<Map.Entry<PublicKey, string>> GetIdentities() {
		bool debugging = Log.IsDebugEnabled();
		if (!Open(debugging)) {
			return Collections.EmptyList<Map.Entry<PublicKey, string>>();
		}
		if (debugging) {
			Log.Debug("Requesting identities from SSH agent");
			//$NON-NLS-1$
		}
		try {
			Buffer reply = Rpc(SshAgentConstants.Ssh2AgentcRequestIdentities);
			byte cmd = reply.GetByte();
			if (cmd != SshAgentConstants.Ssh2AgentIdentitiesAnswer) {
				throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentReplyUnexpected, SshAgentConstants.GetCommandMessageName((sbyte)cmd)));
			}
			int numberOfKeys = reply.GetInt();
			if (numberOfKeys < 0 || numberOfKeys > MaxNumberOfKeys) {
				throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentWrongNumberOfKeys, Integer.ToString(numberOfKeys)));
			}
			if (numberOfKeys == 0) {
				if (debugging) {
					Log.Debug("SSH agent has no keys");
					//$NON-NLS-1$
				}
				return Collections.EmptyList<Map.Entry<PublicKey, string>>();
			}
			if (debugging) {
				Log.Debug("Got {} key(s) from the SSH agent", Integer.ToString(numberOfKeys));
			}
			bool tracing = Log.IsTraceEnabled();
			List<Map.Entry<PublicKey, string>> keys = new ArrayList<Map.Entry<PublicKey, string>>(numberOfKeys);
			for (int i = 0; i < numberOfKeys; i++) {
				PublicKey key = ReadKey(reply);
				string comment = reply.GetString();
				if (key != null) {
					if (tracing) {
						Log.Trace("Got SSH agent {} key: {} {}", KeyUtils.GetKeyType(key), KeyUtils.GetFingerPrint(key), comment);
					}
					keys.Add(new AbstractMap.SimpleImmutableEntry<PublicKey, string>(key, comment));
				}
			}
			return keys;
		}
		catch (BufferException e) {
			throw new SshException(SshdText.Get().sshAgentShortReadBuffer, e);
		}
	}

	public virtual Map.Entry<string, byte[]> Sign(ISessionContext session, PublicKey key, string algorithm, byte[] data) {
		bool debugging = Log.IsDebugEnabled();
		string keyType = KeyUtils.GetKeyType(key);
		string signatureAlgorithm;
		if (algorithm != null) {
			if (!KeyUtils.GetCanonicalKeyType(algorithm).Equals(keyType)) {
				throw new System.ArgumentException(MessageFormat.Format(SshdText.Get().invalidSignatureAlgorithm, algorithm, keyType));
			}
			signatureAlgorithm = algorithm;
		}
		else {
			signatureAlgorithm = keyType;
		}
		if (!Open(debugging)) {
			return null;
		}
		int flags = 0;
		switch (signatureAlgorithm) {
		case KeyUtils.RsaSha512KeyTypeAlias:
		case KeyUtils.RsaSha512CertTypeAlias:
			flags = 4;
			break;
		case KeyUtils.RsaSha256KeyTypeAlias:
		case KeyUtils.RsaSha256CertTypeAlias:
			flags = 2;
			break;
		default:
			break;
		}
		ByteArrayBuffer msg = new ByteArrayBuffer();
		msg.PutInt(0);
		msg.PutByte(SshAgentConstants.Ssh2AgentcSignRequest);
		msg.PutPublicKey(key);
		msg.PutBytes(data);
		msg.PutInt(flags);
		if (debugging) {
			Log.Debug("sign({}): signing request to SSH agent for {} key, {} signature; flags={}", session, keyType, signatureAlgorithm, Integer.ToString(flags));
		}
		Buffer reply = Rpc(SshAgentConstants.Ssh2AgentcSignRequest, msg.CompactData);
		byte cmd = reply.GetByte();
		if (cmd != SshAgentConstants.Ssh2AgentSignResponse) {
			throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentReplyUnexpected, SshAgentConstants.GetCommandMessageName((sbyte)cmd)));
		}
		try {
			Buffer signatureReply = new ByteArrayBuffer(reply.GetBytes());
			string actualAlgorithm = signatureReply.GetString();
			byte[] signature = signatureReply.GetBytes();
			if (Log.IsTraceEnabled()) {
				Log.Trace("sign({}): signature reply from SSH agent for {} key: {} signature={}", session, keyType, actualAlgorithm, BufferUtils.ToHex(':', signature));
			}
			else if (Log.IsDebugEnabled()) {
				Log.Debug("sign({}): signature reply from SSH agent for {} key, {} signature", session, keyType, actualAlgorithm);
			}
			return new AbstractMap.SimpleImmutableEntry<string, byte[]>(actualAlgorithm, signature);
		}
		catch (BufferException e) {
			throw new SshException(SshdText.Get().sshAgentShortReadBuffer, e);
		}
	}

	public virtual void AddIdentity(KeyPair key, string comment, params SshAgentKeyConstraint[] constraints) {
		bool debugging = Log.IsDebugEnabled();
		if (!Open(debugging)) {
			return;
		}
		// Neither Pageant 0.76 nor Win32-OpenSSH 8.6 support command
		// SSH2_AGENTC_ADD_ID_CONSTRAINED. Adding a key with constraints will
		// fail. The only work-around for users is not to use "confirm" or "time
		// spec" with AddKeysToAgent, and not to use sk-* keys.
		//
		// With a true OpenSSH SSH agent, key constraints work.
		byte cmd = (constraints != null && constraints.Length > 0) ? SshAgentConstants.Ssh2AgentcAddIdConstrained : SshAgentConstants.Ssh2AgentcAddIdentity;
		byte[] message = null;
		ByteArrayBuffer msg = new ByteArrayBuffer();
		try {
			msg.PutInt(0);
			msg.PutByte(cmd);
			string keyType = KeyUtils.GetKeyType(key);
			if (IKeyPairProvider.SshEd25519.Equals(keyType)) {
				// Apache MINA sshd 2.8.0 lacks support for writing ed25519
				// private keys to a buffer.
				PutEd25519Key(msg, key);
			}
			else {
				msg.PutKeyPair(key);
			}
			msg.PutString(comment == null ? "" : comment);
			//$NON-NLS-1$
			if (constraints != null) {
				foreach (SshAgentKeyConstraint constraint in constraints) {
					constraint.Put(msg);
				}
			}
			if (debugging) {
				Log.Debug("addIdentity: adding {} key {} to SSH agent; comment {}", keyType, KeyUtils.GetFingerPrint(key.GetPublic()), comment);
			}
			message = msg.CompactData;
		}
		finally {
			// The message contains the private key data, so clear intermediary
			// data ASAP.
			msg.Clear();
		}
		Buffer reply;
		try {
			reply = Rpc(cmd, message);
		}
		finally {
			Arrays.Fill(message, unchecked((byte)(0)));
		}
		int replyLength = reply.Available();
		if (replyLength != 1) {
			throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentReplyUnexpected, MessageFormat.Format(SshdText.Get().sshAgentPayloadLengthError, Integer.ValueOf(1), Integer.ValueOf(replyLength))));
		}
		cmd = reply.GetByte();
		if (cmd != SshAgentConstants.SshAgentSuccess) {
			throw new SshException(MessageFormat.Format(SshdText.Get().sshAgentReplyUnexpected, SshAgentConstants.GetCommandMessageName((sbyte)cmd)));
		}
	}

	/// <summary>
	/// Writes an ed25519 <c>KeyPair</c> to a <see cref="Buffer"/>. OpenSSH specifies
	/// that it expects the 32 public key bytes, followed by 64 bytes formed by
	/// concatenating the 32 private key bytes with the 32 public key bytes.
	/// </summary>
	/// <param name="msg"><see cref="Buffer"/> to write to</param>
	/// <param name="key"><c>KeyPair</c> to write</param>
	/// <exception cref="System.IO.IOException">if the private key cannot be written</exception>
	private static void PutEd25519Key(Buffer msg, KeyPair key) {
		Buffer tmp = new ByteArrayBuffer(36);
		tmp.PutRawPublicKeyBytes(key.GetPublic());
		byte[] publicBytes = tmp.GetBytes();
		msg.PutString(IKeyPairProvider.SshEd25519);
		msg.PutBytes(publicBytes);
		// Next is the concatenation of the 32 byte private key value with the
		// 32 bytes of the public key.
		PrivateKey pk = key.GetPrivate();
		string format = pk.GetFormat();
		if (!"PKCS#8".EqualsIgnoreCase(format)) {
			//$NON-NLS-1$
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().sshAgentEdDSAFormatError, format));
		}
		byte[] privateBytes = null;
		byte[] encoded = pk.GetEncoded();
		try {
			privateBytes = Asn1Parse(encoded, 32);
			byte[] combined = Arrays.CopyOf(privateBytes, 64);
			Arrays.Fill(privateBytes, unchecked((byte)(0)));
			privateBytes = combined;
			JavaSystem.Arraycopy(publicBytes, 0, privateBytes, 32, 32);
			msg.PutBytes(privateBytes);
		}
		finally {
			if (privateBytes != null) {
				Arrays.Fill(privateBytes, unchecked((byte)(0)));
			}
			Arrays.Fill(encoded, unchecked((byte)(0)));
		}
	}

	/// <summary>
	/// Extracts the private key bytes from an encoded ed25519 private key by
	/// parsing the bytes as ASN.1 according to RFC 5958 (PKCS #8 encoding):
	/// </summary>
	/// <param name="encoded">encoded private key to extract the private key bytes from</param>
	/// <param name="n">number of bytes expected</param>
	/// <returns>the extracted private key bytes; of length <c>n</c></returns>
	/// <exception cref="System.IO.IOException">if the private key cannot be extracted</exception>
	/// <seealso href="https://tools.ietf.org/html/rfc5958"/>
	/// <seealso href="https://tools.ietf.org/html/rfc8410"/>
	/// <remarks>
	/// <code>
	/// OneAsymmetricKey ::= SEQUENCE {
	///   version Version,
	///   privateKeyAlgorithm PrivateKeyAlgorithmIdentifier,
	///   privateKey PrivateKey,
	///   ...
	/// }
	///
	/// Version ::= INTEGER
	/// PrivateKeyAlgorithmIdentifier ::= AlgorithmIdentifier
	/// PrivateKey ::= OCTET STRING
	///
	/// AlgorithmIdentifier  ::=  SEQUENCE  {
	///   algorithm   OBJECT IDENTIFIER,
	///   parameters  ANY DEFINED BY algorithm OPTIONAL
	/// }
	/// </code>
	/// <para>
	/// and RFC 8410: "... when encoding a OneAsymmetricKey object, the private
	/// key is wrapped in a CurvePrivateKey object and wrapped by the OCTET
	/// STRING of the 'privateKey' field."
	/// </para>
	///
	/// <code>
	/// CurvePrivateKey ::= OCTET STRING
	/// </code>
	/// </remarks>
	private static byte[] Asn1Parse(byte[] encoded, int n) {
		byte[] privateKey = null;
		try {
			using (DERParser byteParser = new DERParser(encoded))
			using (DERParser oneAsymmetricKey = byteParser.ReadObject().CreateParser())
			{
				oneAsymmetricKey.ReadObject();
				// skip version
				oneAsymmetricKey.ReadObject();
				// skip algorithm identifier
				privateKey = oneAsymmetricKey.ReadObject().Value;
				// The last n bytes of this must be the private key bytes
				return Arrays.CopyOfRange(privateKey, privateKey.Length - n, privateKey.Length);
			}
		}
		finally {
			if (privateKey != null) {
				Arrays.Fill(privateKey, unchecked((byte)(0)));
			}
		}
	}

	/// <summary>
	/// A safe version of <see cref="Buffer.GetPublicKey"/>. Upon return the
	/// buffers's read position is always after the key blob; any exceptions
	/// thrown by trying to read the key are logged and not propagated.
	/// </summary>
	/// <param name="buffer">to read the key from</param>
	/// <returns>
	/// the <c>PublicKey</c>, or <c>null</c> if the key could not be
	///         read
	/// </returns>
	/// <exception cref="BufferException">if the length of the key blob cannot be read or is corrupted</exception>
	/// <remarks>
	/// This is needed because an SSH agent might contain and deliver keys that
	/// we cannot handle (for instance ed448 keys).
	/// </remarks>
	private static PublicKey ReadKey(Buffer buffer) {
		int endOfBuffer = buffer.Wpos();
		int keyLength = buffer.GetInt();
		if (keyLength <= 0 || keyLength > buffer.Available()) {
			throw new BufferException(MessageFormat.Format(SshdText.Get().sshAgentWrongKeyLength, Integer.ToString(keyLength), Integer.ToString(buffer.Rpos()), Integer.ToString(endOfBuffer)));
		}
		int afterKey = buffer.Rpos() + keyLength;
		// Limit subsequent reads to the public key blob
		buffer.Wpos(afterKey);
		try {
			return buffer.GetRawPublicKey(global::SshdSharp.Common.Util.Buffer.Keys.IBufferPublicKeyParser.Default);
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			Log.Warn(SshdText.Get().sshAgentUnknownKey, e);
			return null;
		}
		finally {
			// Restore real buffer end
			buffer.Wpos(endOfBuffer);
			// Set the read position to after this key, even if failed
			buffer.Rpos(afterKey);
		}
	}

	private Buffer Rpc(byte command, byte[] message) {
		return new ByteArrayBuffer(connector.Rpc(command, message));
	}

	private Buffer Rpc(byte command) {
		return new ByteArrayBuffer(connector.Rpc(command));
	}

	public virtual bool IsOpen() {
		return !closed.Get();
	}

	public virtual void RemoveIdentity(PublicKey key) {
		throw new System.NotSupportedException();
	}

	public virtual void RemoveAllIdentities() {
		throw new System.NotSupportedException();
	}
}
