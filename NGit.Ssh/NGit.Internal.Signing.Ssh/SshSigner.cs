/*
 * Copyright (C) 2024, Thomas Wolf <twolf@apache.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Signing.Ssh;

using Sharpen;
using AuthenticationCanceledException = NGit.Internal.Transport.Sshd.AuthenticationCanceledException;
using Base64 = NGit.Util.Base64;
using Buffer = SshdSharp.Common.Util.Buffer.Buffer;
using BuiltinSignatures = SshdSharp.Common.Signature.BuiltinSignatures;
using ByteArrayBuffer = SshdSharp.Common.Util.Buffer.ByteArrayBuffer;
using CanceledException = NGit.Api.Errors.CanceledException;
using Connector = NGit.Transport.Sshd.Agent.Connector;
using ConnectorFactory = NGit.Transport.Sshd.Agent.ConnectorFactory;
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using FS = NGit.Util.FS;
using GpgConfig = NGit.GpgConfig;
using GpgSignature = NGit.GpgSignature;
using KeyPairProvider = SshdSharp.Common.Keyprovider.KeyPairProvider;
using KeyPairResourceParser = SshdSharp.Common.Config.Keys.Loader.KeyPairResourceParser;
using KeyPasswordProvider = NGit.Transport.Sshd.KeyPasswordProvider;
using KeyPasswordProviderFactory = NGit.Transport.Sshd.KeyPasswordProviderFactory;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using OpenSshCertificate = SshdSharp.Common.Config.Keys.OpenSshCertificate;
using PasswordProviderWrapper = NGit.Internal.Transport.Sshd.PasswordProviderWrapper;
using PersonIdent = NGit.PersonIdent;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;
using PublicKeyEntryResolver = SshdSharp.Common.Config.Keys.PublicKeyEntryResolver;
using PublicKeyIdentity = SshdSharp.Client.Auth.Pubkey.PublicKeyIdentity;
using Repository = NGit.Repository;
using SecurityUtils = SshdSharp.Common.Util.Security.SecurityUtils;
using SessionContext = SshdSharp.Common.Session.SessionContext;
using Signature = SshdSharp.Common.Signature.Signature;
using Signer = NGit.Signer;
using SshAgentClient = NGit.Internal.Transport.Sshd.Agent.SshAgentClient;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;

/*
 * A {@link Signer} to create SSH signatures.
 *
 * @see <a href=
 *      "https://github.com/openssh/openssh-portable/blob/master/PROTOCOL.sshsig">PROTOCOL.sshsig</a>
 */
public class SshSigner : Signer {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(SshSigner));

	private const string GIT_KEY_PREFIX = "key::";

	//$NON-NLS-1$
	// Base64 encoded lines should not be longer than 75 characters, plus the
	// newline.
	private const int LINE_LENGTH = 75;

	public virtual GpgSignature Sign(Repository repository, GpgConfig config, byte[] data, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider) {
		byte[] hash;
		try {
			hash = MessageDigest.GetInstance("SHA512").Digest(data);
			//$NON-NLS-1$
		}
		catch (NoSuchAlgorithmException e) {
			throw new UnsupportedSigningFormatException(MessageFormat.Format(SshdText.Get().signUnknownHashAlgorithm, "SHA512"), e);
		}
		Buffer toSign = new ByteArrayBuffer();
		toSign.PutRawBytes(SshSignatureConstants.MAGIC);
		toSign.PutString(SshSignatureConstants.NAMESPACE);
		toSign.PutUInt(0);
		// reserved: zero-length string
		toSign.PutString("sha512");
		//$NON-NLS-1$
		toSign.PutBytes(hash);
		string key = signingKey;
		if (StringUtils.IsEmptyOrNull(key)) {
			key = config.GetSigningKey();
		}
		if (StringUtils.IsEmptyOrNull(key)) {
			key = DefaultKeyCommand(repository, config);
			// According to documentation, this is supposed to return a
			// valid SSH public key prefixed with "key::". We don't enforce
			// this: there might be older command implementations (like just
			// calling "ssh-add -L") that return keys without prefix.
		}
		PublicKeyIdentity identity;
		try {
			identity = GetIdentity(key, committer, credentialsProvider);
		}
		catch (GeneralSecurityException e) {
			throw new UnsupportedSigningFormatException(MessageFormat.Format(SshdText.Get().signPublicKeyError, key), e);
		}
		string algorithm = KeyUtils.GetKeyType(identity.GetKeyIdentity().GetPublic());
		switch (algorithm) {
		case KeyPairProvider.SSH_DSS:
		case KeyPairProvider.SSH_DSS_CERT:
			throw new UnsupportedSigningFormatException(SshdText.Get().signInvalidKeyDSA);
		case KeyPairProvider.SSH_RSA:
			algorithm = KeyUtils.RSA_SHA512_KEY_TYPE_ALIAS;
			break;
		case KeyPairProvider.SSH_RSA_CERT:
			algorithm = KeyUtils.RSA_SHA512_CERT_TYPE_ALIAS;
			break;
		default:
			break;
		}
		Map.Entry<string, byte[]> rawSignature;
		try {
			rawSignature = identity.Sign(null, algorithm, toSign.GetCompactData());
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			throw new UnsupportedSigningFormatException(SshdText.Get().signSignatureError, e);
		}
		algorithm = rawSignature.GetKey();
		Buffer signature = new ByteArrayBuffer();
		signature.PutRawBytes(SshSignatureConstants.MAGIC);
		signature.PutUInt(SshSignatureConstants.VERSION);
		signature.PutPublicKey(identity.GetKeyIdentity().GetPublic());
		signature.PutString(SshSignatureConstants.NAMESPACE);
		signature.PutUInt(0);
		// reserved: zero-length string
		signature.PutString("sha512");
		//$NON-NLS-1$
		Buffer sig = new ByteArrayBuffer();
		sig.PutString(KeyUtils.GetSignatureAlgorithm(algorithm, identity.GetKeyIdentity().GetPublic()));
		sig.PutBytes(rawSignature.GetValue());
		signature.PutBytes(sig.GetCompactData());
		return Armor(signature.GetCompactData());
	}

	private static string DefaultKeyCommand(Repository repository, GpgConfig config) {
		string command = config.GetSshDefaultKeyCommand();
		if (StringUtils.IsEmptyOrNull(command)) {
			return null;
		}
		FS fileSystem = repository.GetFS();
		if (fileSystem == null) {
			fileSystem = FS.DETECTED;
		}
		ProcessBuilder builder = fileSystem.RunInShell(command, new string[] {  });
		FS.ExecutionResult result = null;
		try {
			result = fileSystem.Execute(builder, null);
			int exitCode = result.GetRc();
			if (exitCode == 0) {
				// The command is supposed to return a public key in its first
				// line on stdout.
				using (BufferedReader r = new BufferedReader(new InputStreamReader(result.GetStdout().OpenInputStream(), SystemReader.GetInstance().GetDefaultCharset())))
				{
					string line = r.ReadLine();
					if (line != null) {
						line = line.Strip();
					}
					if (StringUtils.IsEmptyOrNull(line)) {
						throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signDefaultKeyEmpty, command));
					}
					return line;
				}
			}
			TemporaryBuffer stderr = result.GetStderr();
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signDefaultKeyFailed, command, Integer.ToString(exitCode), ToString(stderr)));
		}
		catch (System.Threading.ThreadInterruptedException e) {
			Thread.CurrentThread().Interrupt();
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signDefaultKeyInterrupted, command), e);
		}
		finally {
			if (result != null) {
				if (result.GetStderr() != null) {
					result.GetStderr().Destroy();
				}
				if (result.GetStdout() != null) {
					result.GetStdout().Destroy();
				}
			}
		}
	}

	private static string ToString(TemporaryBuffer b) {
		if (b != null) {
			try {
				return Strings.New(b.ToByteArray(4000), SystemReader.GetInstance().GetDefaultCharset());
			}
			catch (System.IO.IOException e) {
				LOG.Warn("{}", SshdText.Get().signStderr, e);
				//$NON-NLS-1$
			}
		}
		return "";
		//$NON-NLS-1$
	}

	private static PublicKeyIdentity GetIdentity(string signingKey, PersonIdent committer, CredentialsProvider credentials) {
		if (StringUtils.IsEmptyOrNull(signingKey)) {
			throw new System.ArgumentException(SshdText.Get().signNoSigningKey);
		}
		PublicKey publicKey = null;
		PrivateKey privateKey = null;
		File keyFile = null;
		if (signingKey.StartsWithOrdinal(GIT_KEY_PREFIX)) {
			publicKey = PublicKeyEntry.ParsePublicKeyEntry(signingKey.Substring(GIT_KEY_PREFIX.Length)).ResolvePublicKey(null, Collections.EmptyMap<string, string>(), PublicKeyEntryResolver.FAILING);
		}
		else if (signingKey.StartsWithOrdinal("~/") || signingKey.StartsWithOrdinal('~' + File.separator)) {
			keyFile = new File(FS.DETECTED.UserHome(), signingKey.Substring(2));
		}
		else {
			try {
				publicKey = PublicKeyEntry.ParsePublicKeyEntry(signingKey).ResolvePublicKey(null, Collections.EmptyMap<string, string>(), PublicKeyEntryResolver.FAILING);
			}
			catch (System.ArgumentException e) {
				// Ignore and try to read as a file
				keyFile = new File(signingKey);
			}
		}
		if (keyFile != null && keyFile.IsFile()) {
			try {
				publicKey = KeyUtils.LoadPublicKey(keyFile.ToPath());
				if (publicKey == null) {
					throw new StreamCorruptedException();
				}
				// Try to find the private key so we don't go looking for
				// the agent (or PKCS#11) in vain.
				keyFile = GetPrivateKeyFile(keyFile.GetParentFile(), keyFile.GetName());
				if (keyFile != null) {
					try {
						KeyPair pair = LoadPrivateKey(keyFile.ToPath(), credentials);
						if (pair != null) {
							PublicKey pk = pair.GetPublic();
							if (pk == null) {
								privateKey = pair.GetPrivate();
							}
							else {
								PublicKey original = publicKey;
								if (publicKey is OpenSshCertificate cert) {
									original = cert.GetCertPubKey();
								}
								if (KeyUtils.CompareKeys(original, pk)) {
									privateKey = pair.GetPrivate();
								}
							}
						}
					}
					catch (System.IO.IOException e) {
						// Apparently it wasn't a private key file. Ignore.
					}
				}
			}
			catch (StreamCorruptedException e) {
				// File is readable, but apparently not a public key. Try to
				// load it as a private key.
				KeyPair pair = LoadPrivateKey(keyFile.ToPath(), credentials);
				if (pair != null) {
					publicKey = pair.GetPublic();
					privateKey = pair.GetPrivate();
				}
			}
		}
		if (publicKey == null) {
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signNoPublicKey, signingKey));
		}
		if (publicKey is OpenSshCertificate cert_1) {
			string message = SshCertificateUtils.Verify(cert_1, committer.GetWhenAsInstant());
			if (message != null) {
				throw new System.IO.IOException(message);
			}
		}
		if (privateKey == null) {
			// Could be in the agent, or a PKCS#11 key. The normal procedure
			// with PKCS#11 keys is to put them in the agent and let the agent
			// deal with it.
			//
			// This may or may not work well. For instance, the agent might ask
			// for a passphrase for PKCS#11 keys... also, the OpenSSH ssh-agent
			// had a bug with signing using PKCS#11 certificates in the agent;
			// see https://bugzilla.mindrot.org/show_bug.cgi?id=3613 . If there
			// are troubles, we might do the PKCS#11 dance ourselves, but we'd
			// need additional configuration for the PKCS#11 library. (Plus
			// some refactoring in the Pkcs11Provider.)
			return new SshSigner.AgentIdentity(publicKey);
		}
		return new SshSigner.KeyPairIdentity(new KeyPair(publicKey, privateKey));
	}

	private static File GetPrivateKeyFile(File directory, string publicKeyName) {
		if (publicKeyName.EndsWithOrdinal(".pub")) {
			//$NON-NLS-1$
			string privateKeyName = publicKeyName.SubstringTo(0, publicKeyName.Length - 4);
			if (!privateKeyName.IsEmpty()) {
				File keyFile = new File(directory, privateKeyName);
				if (keyFile.IsFile()) {
					return keyFile;
				}
				if (privateKeyName.EndsWithOrdinal("-cert")) {
					//$NON-NLS-1$
					privateKeyName = privateKeyName.SubstringTo(0, privateKeyName.Length - 5);
					if (!privateKeyName.IsEmpty()) {
						keyFile = new File(directory, privateKeyName);
						if (keyFile.IsFile()) {
							return keyFile;
						}
					}
				}
			}
		}
		return null;
	}

	private static KeyPair LoadPrivateKey(Path path, CredentialsProvider credentials) {
		if (!Files.IsRegularFile(path)) {
			return null;
		}
		KeyPairResourceParser parser = SecurityUtils.GetKeyPairResourceParser();
		if (parser != null) {
			PasswordProviderWrapper provider = null;
			if (credentials != null) {
				provider = new PasswordProviderWrapper(new SupplierLambda<KeyPasswordProvider>(() => KeyPasswordProviderFactory.GetInstance().Apply(credentials)));
			}
			try {
				Collection<KeyPair> keyPairs = parser.LoadKeyPairs(null, path, provider);
				if (keyPairs.Size() != 1) {
					throw new GeneralSecurityException(MessageFormat.Format(SshdText.Get().signTooManyPrivateKeys, path));
				}
				return keyPairs.Iterator().Next();
			}
			catch (AuthenticationCanceledException e) {
				throw new CanceledException(e.Message);
			}
		}
		return null;
	}

	private static GpgSignature Armor(byte[] data) {
		using (ByteArrayOutputStream b = new ByteArrayOutputStream())
		{
			b.Write(SshSignatureConstants.ARMOR_HEAD);
			b.Write('\n');
			string encoded = Base64.EncodeBytes(data);
			int length = encoded.Length;
			int column = 0;
			for (int i = 0; i < length; i++) {
				b.Write(encoded[i]);
				column++;
				if (column == LINE_LENGTH) {
					b.Write('\n');
					column = 0;
				}
			}
			if (column > 0) {
				b.Write('\n');
			}
			b.Write(SshSignatureConstants.ARMOR_END);
			b.Write('\n');
			return new GpgSignature(b.ToByteArray());
		}
	}

	public virtual bool CanLocateSigningKey(Repository repository, GpgConfig config, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider) {
		string key = signingKey;
		if (key == null) {
			key = config.GetSigningKey();
		}
		return !(StringUtils.IsEmptyOrNull(key) && StringUtils.IsEmptyOrNull(config.GetSshDefaultKeyCommand()));
	}

	internal class KeyPairIdentity : PublicKeyIdentity {
		internal readonly KeyPair pair;

		internal KeyPairIdentity(KeyPair pair) {
			this.pair = pair;
		}

		public virtual KeyPair GetKeyIdentity() {
			return pair;
		}

		public virtual Map.Entry<string, byte[]> Sign(SessionContext session, string algo, byte[] data) {
			BuiltinSignatures factory = BuiltinSignatures.FromFactoryName(algo);
			if (factory == null || !factory.IsSupported()) {
				throw new GeneralSecurityException(MessageFormat.Format(SshdText.Get().signUnknownSignatureAlgorithm, algo));
			}
			Signature signer = factory.Create();
			signer.InitSigner(null, pair.GetPrivate());
			signer.Update(null, data);
			return new AbstractMap.SimpleImmutableEntry<string, byte[]>(factory.GetName(), signer.Sign(null));
		}
	}

	internal class AgentIdentity : SshSigner.KeyPairIdentity {
		internal AgentIdentity(PublicKey publicKey) : base(new KeyPair(publicKey, null)) {
		}

		public override Map.Entry<string, byte[]> Sign(SessionContext session, string algo, byte[] data) {
			ConnectorFactory factory = ConnectorFactory.GetDefault();
			Connector connector = factory == null ? null : factory.Create("", null);
			//$NON-NLS-1$
			if (connector == null) {
				throw new System.IO.IOException(SshdText.Get().signNoAgent);
			}
			using (SshAgentClient agent = new SshAgentClient(connector))
			{
				return agent.Sign(null, GetKeyIdentity().GetPublic(), algo, data);
			}
		}
	}
}
