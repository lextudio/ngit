/*
 * Copyright (C) 2018, 2021 Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;

/// <summary>Constants relating to ssh.</summary>
public sealed class SshConstants {
	private SshConstants() {
		// No instances, please.
	}

	/// <summary>IANA assigned port number for ssh.</summary>
	[Sharpen.JavaName("SSH_DEFAULT_PORT")] public const int SshDefaultPort = 22;

	/// <summary>URI scheme for ssh.</summary>
	[Sharpen.JavaName("SSH_SCHEME")] public const string SshScheme = "ssh";

	/// <summary>URI scheme for sftp.</summary>
	[Sharpen.JavaName("SFTP_SCHEME")] public const string SftpScheme = "sftp";

	/// <summary>Default name for a ssh directory.</summary>
	[Sharpen.JavaName("SSH_DIR")] public const string SshDir = ".ssh";

	/// <summary>Name of the ssh config file.</summary>
	[Sharpen.JavaName("CONFIG")] public const string Config = "config";

	/// <summary>Default name of the user "known hosts" file.</summary>
	[Sharpen.JavaName("KNOWN_HOSTS")] public const string KnownHosts = "known_hosts";

	// Config file keys
	/// <summary>
	/// Property to control whether private keys are added to an SSH agent, if
	/// one is running, after having been loaded.
	/// </summary>
	[Sharpen.JavaName("ADD_KEYS_TO_AGENT")] public const string AddKeysToAgent = "AddKeysToAgent";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("BATCH_MODE")] public const string BatchMode = "BatchMode";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("CANONICAL_DOMAINS")] public const string CanonicalDomains = "CanonicalDomains";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("CERTIFICATE_FILE")] public const string CertificateFile = "CertificateFile";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("CIPHERS")] public const string Ciphers = "Ciphers";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("COMPRESSION")] public const string Compression = "Compression";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("CONNECTION_ATTEMPTS")] public const string ConnectionAttempts = "ConnectionAttempts";

	/// <summary>
	/// An OpenSSH time value for the connection timeout. In OpenSSH, this
	/// includes everything until the end of the initial key exchange; in JGit it
	/// covers only the underlying TCP connect.
	/// </summary>
	[Sharpen.JavaName("CONNECT_TIMEOUT")] public const string ConnectTimeout = "ConnectTimeout";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("CONTROL_PATH")] public const string ControlPath = "ControlPath";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("GLOBAL_KNOWN_HOSTS_FILE")] public const string GlobalKnownHostsFile = "GlobalKnownHostsFile";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("HASH_KNOWN_HOSTS")] public const string HashKnownHosts = "HashKnownHosts";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("HOST")] public const string Host = "Host";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("HOST_KEY_ALGORITHMS")] public const string HostKeyAlgorithms = "HostKeyAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("HOST_NAME")] public const string HostName = "HostName";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("IDENTITIES_ONLY")] public const string IdentitiesOnly = "IdentitiesOnly";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("IDENTITY_AGENT")] public const string IdentityAgent = "IdentityAgent";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("IDENTITY_FILE")] public const string IdentityFile = "IdentityFile";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("KEX_ALGORITHMS")] public const string KexAlgorithms = "KexAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("LOCAL_COMMAND")] public const string LocalCommand = "LocalCommand";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("LOCAL_FORWARD")] public const string LocalForward = "LocalForward";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("MACS")] public const string Macs = "MACs";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("NUMBER_OF_PASSWORD_PROMPTS")] public const string NumberOfPasswordPrompts = "NumberOfPasswordPrompts";

	/// <summary>Path to a shared library of a PKCS11 key provider, or "none".</summary>
	/// <remarks>If set and not "none", the provider's keys should be used.</remarks>
	[Sharpen.JavaName("PKCS11_PROVIDER")] public const string Pkcs11Provider = "PKCS11Provider";

	/// <summary>
	/// Non-standard JGit addition: specify the PKCS#11 slot list index of the
	/// token to use. A positive number; defaults to zero; ignored if negative
	/// (in which case zero is used, too).
	/// </summary>
	[Sharpen.JavaName("PKCS11_SLOT_LIST_INDEX")] public const string Pkcs11SlotListIndex = "PKCS11SlotListIndex";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("PORT")] public const string Port = "Port";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("PREFERRED_AUTHENTICATIONS")] public const string PreferredAuthentications = "PreferredAuthentications";

	/// <summary>
	/// Key in an ssh config file; defines signature algorithms for public key
	/// authentication as a comma-separated list.
	/// </summary>
	[Sharpen.JavaName("PUBKEY_ACCEPTED_ALGORITHMS")] public const string PubkeyAcceptedAlgorithms = "PubkeyAcceptedAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("PROXY_COMMAND")] public const string ProxyCommand = "ProxyCommand";

	/// <summary>
	/// Comma-separated list of jump hosts, defining a jump host chain in
	/// reverse order. Each jump host is a SSH URI or "[user@]host[:port]".
	/// </summary>
	/// <remarks>
	/// <para>
	/// Reverse order means: to connect A -&gt; B -&gt; target, one can do
	/// in <c>~/.ssh/config</c> either of:
	/// </para>
	///
	/// <code>
	/// Host target
	///   ProxyJump B,A
	/// </code>
	/// <para>
	/// or
	/// </para>
	///
	/// <code>
	/// Host target
	///   ProxyJump B
	///
	/// Host B
	///   ProxyJump A
	/// </code>
	/// </remarks>
	[Sharpen.JavaName("PROXY_JUMP")] public const string ProxyJump = "ProxyJump";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("REMOTE_COMMAND")] public const string RemoteCommand = "RemoteCommand";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("REMOTE_FORWARD")] public const string RemoteForward = "RemoteForward";

	/// <summary>
	/// (Absolute) path to a middleware library the SSH agent shall use to load
	/// SK (U2F) keys.
	/// </summary>
	[Sharpen.JavaName("SECURITY_KEY_PROVIDER")] public const string SecurityKeyProvider = "SecurityKeyProvider";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("SEND_ENV")] public const string SendEnv = "SendEnv";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("STRICT_HOST_KEY_CHECKING")] public const string StrictHostKeyChecking = "StrictHostKeyChecking";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("USER")] public const string User = "User";

	/// <summary>Key in an ssh config file.</summary>
	[Sharpen.JavaName("USER_KNOWN_HOSTS_FILE")] public const string UserKnownHostsFile = "UserKnownHostsFile";

	// Values
	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("YES")] public const string Yes = "yes";

	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("ON")] public const string On = "on";

	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("TRUE")] public const string True = "true";

	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("NO")] public const string No = "no";

	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("OFF")] public const string Off = "off";

	/// <summary>Flag value.</summary>
	[Sharpen.JavaName("FALSE")] public const string False = "false";

	/// <summary>
	/// Property value. Some keys accept a special 'none' value to override and
	/// clear a setting otherwise contributed by another host entry, for instance
	/// <see cref="SshConstants.ProxyCommand"/> or <see cref="SshConstants.ProxyJump"/>. Example:
	/// </summary>
	/// <remarks>
	/// <code>
	/// Host bastion.example.org
	///   ProxyJump none
	///
	/// Host *.example.org
	///   ProxyJump bastion.example.org
	/// </code>
	/// <para>
	/// OpenSSH supports this since OpenSSH 7.8.
	/// </para>
	/// </remarks>
	[Sharpen.JavaName("NONE")] public const string None = "none";

	// Default identity file names
	/// <summary>Name of the default RSA private identity file.</summary>
	[Sharpen.JavaName("ID_RSA")] public const string IdRsa = "id_rsa";

	/// <summary>Name of the default DSA private identity file.</summary>
	[Sharpen.JavaName("ID_DSA")] public const string IdDsa = "id_dsa";

	/// <summary>Name of the default ECDSA private identity file.</summary>
	[Sharpen.JavaName("ID_ECDSA")] public const string IdEcdsa = "id_ecdsa";

	/// <summary>Name of the default ED25519 private identity file.</summary>
	[Sharpen.JavaName("ID_ED25519")] public const string IdEd25519 = "id_ed25519";

	/// <summary>All known default identity file names.</summary>
	[Sharpen.JavaName("DEFAULT_IDENTITIES")] public static readonly string[] DefaultIdentities = new string[] { IdRsa, IdDsa, IdEcdsa, IdEd25519 };

	/// <summary>
	/// Name of the environment variable holding the Unix domain socket for
	/// communication with an SSH agent.
	/// </summary>
	[Sharpen.JavaName("ENV_SSH_AUTH_SOCKET")] public const string EnvSshAuthSocket = "SSH_AUTH_SOCK";
}
