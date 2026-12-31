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
using CredentialsProvider = NGit.Transport.CredentialsProvider;
using FS = NGit.Util.FS;
using GpgConfig = NGit.GpgConfig;
using GpgSignature = NGit.GpgSignature;
using IConnector = NGit.Transport.Sshd.Agent.IConnector;
using IConnectorFactory = NGit.Transport.Sshd.Agent.IConnectorFactory;
using IKeyPairProvider = SshdSharp.Common.Keyprovider.IKeyPairProvider;
using IKeyPairResourceParser = SshdSharp.Common.Config.Keys.Loader.IKeyPairResourceParser;
using IKeyPasswordProvider = NGit.Transport.Sshd.IKeyPasswordProvider;
using IOpenSshCertificate = SshdSharp.Common.Config.Keys.IOpenSshCertificate;
using IPublicKeyEntryResolver = SshdSharp.Common.Config.Keys.IPublicKeyEntryResolver;
using IPublicKeyIdentity = SshdSharp.Client.Auth.Pubkey.IPublicKeyIdentity;
using ISessionContext = SshdSharp.Common.Session.ISessionContext;
using ISignature = SshdSharp.Common.Signature.ISignature;
using ISigner = NGit.ISigner;
using KeyPasswordProviderFactory = NGit.Transport.Sshd.KeyPasswordProviderFactory;
using KeyUtils = SshdSharp.Common.Config.Keys.KeyUtils;
using PasswordProviderWrapper = NGit.Internal.Transport.Sshd.PasswordProviderWrapper;
using PersonIdent = NGit.PersonIdent;
using PublicKeyEntry = SshdSharp.Common.Config.Keys.PublicKeyEntry;
using Repository = NGit.Repository;
using SecurityUtils = SshdSharp.Common.Util.Security.SecurityUtils;
using SshAgentClient = NGit.Internal.Transport.Sshd.Agent.SshAgentClient;
using SshdText = NGit.Internal.Transport.Sshd.SshdText;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;
using UnsupportedSigningFormatException = NGit.Api.Errors.UnsupportedSigningFormatException;

/// <summary>A <see cref="ISigner"/> to create SSH signatures.</summary>
/// <seealso href="https://github.com/openssh/openssh-portable/blob/master/PROTOCOL.sshsig"/>
public class SshSigner : ISigner {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(SshSigner));

	[Sharpen.JavaName("GIT_KEY_PREFIX")] private const string GitKeyPrefix = "key::";

	//$NON-NLS-1$
	// Base64 encoded lines should not be longer than 75 characters, plus the
	// newline.
	[Sharpen.JavaName("LINE_LENGTH")] private const int LineLength = 75;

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
		toSign.PutRawBytes(SshSignatureConstants.Magic);
		toSign.PutString(SshSignatureConstants.Namespace);
		toSign.PutUInt(0);
		// reserved: zero-length string
		toSign.PutString("sha512");
		//$NON-NLS-1$
		toSign.PutBytes(hash);
		string key = signingKey;
		if (StringUtils.IsEmptyOrNull(key)) {
			key = config.SigningKey;
		}
		if (StringUtils.IsEmptyOrNull(key)) {
			key = DefaultKeyCommand(repository, config);
			// According to documentation, this is supposed to return a
			// valid SSH public key prefixed with "key::". We don't enforce
			// this: there might be older command implementations (like just
			// calling "ssh-add -L") that return keys without prefix.
		}
		IPublicKeyIdentity identity;
		try {
			identity = GetIdentity(key, committer, credentialsProvider);
		}
		catch (GeneralSecurityException e) {
			throw new UnsupportedSigningFormatException(MessageFormat.Format(SshdText.Get().signPublicKeyError, key), e);
		}
		string algorithm = KeyUtils.GetKeyType(identity.KeyIdentity.GetPublic());
		switch (algorithm) {
		case IKeyPairProvider.SshDss:
		case IKeyPairProvider.SshDssCert:
			throw new UnsupportedSigningFormatException(SshdText.Get().signInvalidKeyDSA);
		case IKeyPairProvider.SshRsa:
			algorithm = KeyUtils.RsaSha512KeyTypeAlias;
			break;
		case IKeyPairProvider.SshRsaCert:
			algorithm = KeyUtils.RsaSha512CertTypeAlias;
			break;
		default:
			break;
		}
		Map.Entry<string, byte[]> rawSignature;
		try {
			rawSignature = identity.Sign(null, algorithm, toSign.CompactData);
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			throw new UnsupportedSigningFormatException(SshdText.Get().signSignatureError, e);
		}
		algorithm = rawSignature.GetKey();
		Buffer signature = new ByteArrayBuffer();
		signature.PutRawBytes(SshSignatureConstants.Magic);
		signature.PutUInt(SshSignatureConstants.Version);
		signature.PutPublicKey(identity.KeyIdentity.GetPublic());
		signature.PutString(SshSignatureConstants.Namespace);
		signature.PutUInt(0);
		// reserved: zero-length string
		signature.PutString("sha512");
		//$NON-NLS-1$
		Buffer sig = new ByteArrayBuffer();
		sig.PutString(KeyUtils.GetSignatureAlgorithm(algorithm, identity.KeyIdentity.GetPublic()));
		sig.PutBytes(rawSignature.GetValue());
		signature.PutBytes(sig.CompactData);
		return Armor(signature.CompactData);
	}

	private static string DefaultKeyCommand(Repository repository, GpgConfig config) {
		string command = config.SshDefaultKeyCommand;
		if (StringUtils.IsEmptyOrNull(command)) {
			return null;
		}
		FS fileSystem = repository.FS;
		if (fileSystem == null) {
			fileSystem = FS.Detected;
		}
		ProcessBuilder builder = fileSystem.RunInShell(command, new string[] {  });
		FS.ExecutionResult result = null;
		try {
			result = fileSystem.Execute(builder, null);
			int exitCode = result.Rc;
			if (exitCode == 0) {
				// The command is supposed to return a public key in its first
				// line on stdout.
				using (BufferedReader r = new BufferedReader(new InputStreamReader(result.Stdout.OpenInputStream(), SystemReader.GetInstance().DefaultCharset)))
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
			TemporaryBuffer stderr = result.Stderr;
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signDefaultKeyFailed, command, Integer.ToString(exitCode), ToString(stderr)));
		}
		catch (System.Threading.ThreadInterruptedException e) {
			Thread.CurrentThread().Interrupt();
			throw new System.IO.IOException(MessageFormat.Format(SshdText.Get().signDefaultKeyInterrupted, command), e);
		}
		finally {
			if (result != null) {
				if (result.Stderr != null) {
					result.Stderr.Destroy();
				}
				if (result.Stdout != null) {
					result.Stdout.Destroy();
				}
			}
		}
	}

	private static string ToString(TemporaryBuffer b) {
		if (b != null) {
			try {
				return Strings.New(b.ToByteArray(4000), SystemReader.GetInstance().DefaultCharset);
			}
			catch (System.IO.IOException e) {
				Log.Warn("{}", SshdText.Get().signStderr, e);
				//$NON-NLS-1$
			}
		}
		return "";
		//$NON-NLS-1$
	}

	private static IPublicKeyIdentity GetIdentity(string signingKey, PersonIdent committer, CredentialsProvider credentials) {
		if (StringUtils.IsEmptyOrNull(signingKey)) {
			throw new System.ArgumentException(SshdText.Get().signNoSigningKey);
		}
		PublicKey publicKey = null;
		PrivateKey privateKey = null;
		File keyFile = null;
		if (signingKey.StartsWithOrdinal(GitKeyPrefix)) {
			publicKey = PublicKeyEntry.ParsePublicKeyEntry(signingKey.Substring(GitKeyPrefix.Length)).ResolvePublicKey(null, Collections.EmptyMap<string, string>(), IPublicKeyEntryResolver.Failing);
		}
		else if (signingKey.StartsWithOrdinal("~/") || signingKey.StartsWithOrdinal('~' + File.separator)) {
			keyFile = new File(FS.Detected.UserHome(), signingKey.Substring(2));
		}
		else {
			try {
				publicKey = PublicKeyEntry.ParsePublicKeyEntry(signingKey).ResolvePublicKey(null, Collections.EmptyMap<string, string>(), IPublicKeyEntryResolver.Failing);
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
								if (publicKey is IOpenSshCertificate cert) {
									original = cert.CertPubKey;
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
		if (publicKey is IOpenSshCertificate cert_1) {
			string message = SshCertificateUtils.Verify(cert_1, committer.WhenAsInstant);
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
		IKeyPairResourceParser parser = SecurityUtils.GetKeyPairResourceParser();
		if (parser != null) {
			PasswordProviderWrapper provider = null;
			if (credentials != null) {
				provider = new PasswordProviderWrapper(new SupplierLambda<IKeyPasswordProvider>(() => KeyPasswordProviderFactory.GetInstance().Apply(credentials)));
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
			b.Write(SshSignatureConstants.ArmorHead);
			b.Write('\n');
			string encoded = Base64.EncodeBytes(data);
			int length = encoded.Length;
			int column = 0;
			for (int i = 0; i < length; i++) {
				b.Write(encoded[i]);
				column++;
				if (column == LineLength) {
					b.Write('\n');
					column = 0;
				}
			}
			if (column > 0) {
				b.Write('\n');
			}
			b.Write(SshSignatureConstants.ArmorEnd);
			b.Write('\n');
			return new GpgSignature(b.ToByteArray());
		}
	}

	public virtual bool CanLocateSigningKey(Repository repository, GpgConfig config, PersonIdent committer, string signingKey, CredentialsProvider credentialsProvider) {
		string key = signingKey;
		if (key == null) {
			key = config.SigningKey;
		}
		return !(StringUtils.IsEmptyOrNull(key) && StringUtils.IsEmptyOrNull(config.SshDefaultKeyCommand));
	}

	internal class KeyPairIdentity : IPublicKeyIdentity {
		internal readonly KeyPair pair;

		internal KeyPairIdentity(KeyPair pair) {
			this.pair = pair;
		}

		public virtual KeyPair KeyIdentity => pair;

		public virtual Map.Entry<string, byte[]> Sign(ISessionContext session, string algo, byte[] data) {
			BuiltinSignatures factory = BuiltinSignatures.FromFactoryName(algo);
			if (factory == null || !factory.IsSupported) {
				throw new GeneralSecurityException(MessageFormat.Format(SshdText.Get().signUnknownSignatureAlgorithm, algo));
			}
			ISignature signer = factory.Create();
			signer.InitSigner(null, pair.GetPrivate());
			signer.Update(null, data);
			return new AbstractMap.SimpleImmutableEntry<string, byte[]>(factory.Name, signer.Sign(null));
		}
	}

	internal class AgentIdentity : SshSigner.KeyPairIdentity {
		internal AgentIdentity(PublicKey publicKey) : base(new KeyPair(publicKey, null)) {
		}

		public override Map.Entry<string, byte[]> Sign(ISessionContext session, string algo, byte[] data) {
			IConnectorFactory factory = IConnectorFactory.GetDefault();
			IConnector connector = factory == null ? null : factory.Create("", null);
			//$NON-NLS-1$
			if (connector == null) {
				throw new System.IO.IOException(SshdText.Get().signNoAgent);
			}
			using (SshAgentClient agent = new SshAgentClient(connector))
			{
				return agent.Sign(null, KeyIdentity.GetPublic(), algo, data);
			}
		}
	}
}
