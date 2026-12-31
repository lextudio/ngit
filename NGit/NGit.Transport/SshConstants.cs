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
	public const int SSH_DEFAULT_PORT = 22;

	/// <summary>URI scheme for ssh.</summary>
	public const string SSH_SCHEME = "ssh";

	/// <summary>URI scheme for sftp.</summary>
	public const string SFTP_SCHEME = "sftp";

	/// <summary>Default name for a ssh directory.</summary>
	public const string SSH_DIR = ".ssh";

	/// <summary>Name of the ssh config file.</summary>
	public const string CONFIG = "config";

	/// <summary>Default name of the user "known hosts" file.</summary>
	public const string KNOWN_HOSTS = "known_hosts";

	// Config file keys
	/// <summary>
	/// Property to control whether private keys are added to an SSH agent, if
	/// one is running, after having been loaded.
	/// </summary>
	public const string ADD_KEYS_TO_AGENT = "AddKeysToAgent";

	/// <summary>Key in an ssh config file.</summary>
	public const string BATCH_MODE = "BatchMode";

	/// <summary>Key in an ssh config file.</summary>
	public const string CANONICAL_DOMAINS = "CanonicalDomains";

	/// <summary>Key in an ssh config file.</summary>
	public const string CERTIFICATE_FILE = "CertificateFile";

	/// <summary>Key in an ssh config file.</summary>
	public const string CIPHERS = "Ciphers";

	/// <summary>Key in an ssh config file.</summary>
	public const string COMPRESSION = "Compression";

	/// <summary>Key in an ssh config file.</summary>
	public const string CONNECTION_ATTEMPTS = "ConnectionAttempts";

	/// <summary>
	/// An OpenSSH time value for the connection timeout. In OpenSSH, this
	/// includes everything until the end of the initial key exchange; in JGit it
	/// covers only the underlying TCP connect.
	/// </summary>
	public const string CONNECT_TIMEOUT = "ConnectTimeout";

	/// <summary>Key in an ssh config file.</summary>
	public const string CONTROL_PATH = "ControlPath";

	/// <summary>Key in an ssh config file.</summary>
	public const string GLOBAL_KNOWN_HOSTS_FILE = "GlobalKnownHostsFile";

	/// <summary>Key in an ssh config file.</summary>
	public const string HASH_KNOWN_HOSTS = "HashKnownHosts";

	/// <summary>Key in an ssh config file.</summary>
	public const string HOST = "Host";

	/// <summary>Key in an ssh config file.</summary>
	public const string HOST_KEY_ALGORITHMS = "HostKeyAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	public const string HOST_NAME = "HostName";

	/// <summary>Key in an ssh config file.</summary>
	public const string IDENTITIES_ONLY = "IdentitiesOnly";

	/// <summary>Key in an ssh config file.</summary>
	public const string IDENTITY_AGENT = "IdentityAgent";

	/// <summary>Key in an ssh config file.</summary>
	public const string IDENTITY_FILE = "IdentityFile";

	/// <summary>Key in an ssh config file.</summary>
	public const string KEX_ALGORITHMS = "KexAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	public const string LOCAL_COMMAND = "LocalCommand";

	/// <summary>Key in an ssh config file.</summary>
	public const string LOCAL_FORWARD = "LocalForward";

	/// <summary>Key in an ssh config file.</summary>
	public const string MACS = "MACs";

	/// <summary>Key in an ssh config file.</summary>
	public const string NUMBER_OF_PASSWORD_PROMPTS = "NumberOfPasswordPrompts";

	/// <summary>Path to a shared library of a PKCS11 key provider, or "none".</summary>
	/// <remarks>If set and not "none", the provider's keys should be used.</remarks>
	public const string PKCS11_PROVIDER = "PKCS11Provider";

	/// <summary>
	/// Non-standard JGit addition: specify the PKCS#11 slot list index of the
	/// token to use. A positive number; defaults to zero; ignored if negative
	/// (in which case zero is used, too).
	/// </summary>
	public const string PKCS11_SLOT_LIST_INDEX = "PKCS11SlotListIndex";

	/// <summary>Key in an ssh config file.</summary>
	public const string PORT = "Port";

	/// <summary>Key in an ssh config file.</summary>
	public const string PREFERRED_AUTHENTICATIONS = "PreferredAuthentications";

	/// <summary>
	/// Key in an ssh config file; defines signature algorithms for public key
	/// authentication as a comma-separated list.
	/// </summary>
	public const string PUBKEY_ACCEPTED_ALGORITHMS = "PubkeyAcceptedAlgorithms";

	/// <summary>Key in an ssh config file.</summary>
	public const string PROXY_COMMAND = "ProxyCommand";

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
	public const string PROXY_JUMP = "ProxyJump";

	/// <summary>Key in an ssh config file.</summary>
	public const string REMOTE_COMMAND = "RemoteCommand";

	/// <summary>Key in an ssh config file.</summary>
	public const string REMOTE_FORWARD = "RemoteForward";

	/// <summary>
	/// (Absolute) path to a middleware library the SSH agent shall use to load
	/// SK (U2F) keys.
	/// </summary>
	public const string SECURITY_KEY_PROVIDER = "SecurityKeyProvider";

	/// <summary>Key in an ssh config file.</summary>
	public const string SEND_ENV = "SendEnv";

	/// <summary>Key in an ssh config file.</summary>
	public const string STRICT_HOST_KEY_CHECKING = "StrictHostKeyChecking";

	/// <summary>Key in an ssh config file.</summary>
	public const string USER = "User";

	/// <summary>Key in an ssh config file.</summary>
	public const string USER_KNOWN_HOSTS_FILE = "UserKnownHostsFile";

	// Values
	/// <summary>Flag value.</summary>
	public const string YES = "yes";

	/// <summary>Flag value.</summary>
	public const string ON = "on";

	/// <summary>Flag value.</summary>
	public const string TRUE = "true";

	/// <summary>Flag value.</summary>
	public const string NO = "no";

	/// <summary>Flag value.</summary>
	public const string OFF = "off";

	/// <summary>Flag value.</summary>
	public const string FALSE = "false";

	/// <summary>
	/// Property value. Some keys accept a special 'none' value to override and
	/// clear a setting otherwise contributed by another host entry, for instance
	/// <see cref="SshConstants.PROXY_COMMAND"/> or <see cref="SshConstants.PROXY_JUMP"/>. Example:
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
	public const string NONE = "none";

	// Default identity file names
	/// <summary>Name of the default RSA private identity file.</summary>
	public const string ID_RSA = "id_rsa";

	/// <summary>Name of the default DSA private identity file.</summary>
	public const string ID_DSA = "id_dsa";

	/// <summary>Name of the default ECDSA private identity file.</summary>
	public const string ID_ECDSA = "id_ecdsa";

	/// <summary>Name of the default ED25519 private identity file.</summary>
	public const string ID_ED25519 = "id_ed25519";

	/// <summary>All known default identity file names.</summary>
	public static readonly string[] DEFAULT_IDENTITIES = new string[] { ID_RSA, ID_DSA, ID_ECDSA, ID_ED25519 };

	/// <summary>
	/// Name of the environment variable holding the Unix domain socket for
	/// communication with an SSH agent.
	/// </summary>
	public const string ENV_SSH_AUTH_SOCKET = "SSH_AUTH_SOCK";
}
