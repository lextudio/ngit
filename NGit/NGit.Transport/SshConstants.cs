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

/*
 * Constants relating to ssh.
 *
 * @since 5.2
 */
public sealed class SshConstants {
	private SshConstants() {
		// No instances, please.
	}

	/* IANA assigned port number for ssh. */
	public const int SSH_DEFAULT_PORT = 22;

	/* URI scheme for ssh. */
	public const string SSH_SCHEME = "ssh";

	/* URI scheme for sftp. */
	public const string SFTP_SCHEME = "sftp";

	/* Default name for a ssh directory. */
	public const string SSH_DIR = ".ssh";

	/* Name of the ssh config file. */
	public const string CONFIG = "config";

	/* Default name of the user "known hosts" file. */
	public const string KNOWN_HOSTS = "known_hosts";

	// Config file keys
	/*
	 * Property to control whether private keys are added to an SSH agent, if
	 * one is running, after having been loaded.
	 *
	 * @since 6.1
	 */
	public const string ADD_KEYS_TO_AGENT = "AddKeysToAgent";

	/* Key in an ssh config file. */
	public const string BATCH_MODE = "BatchMode";

	/* Key in an ssh config file. */
	public const string CANONICAL_DOMAINS = "CanonicalDomains";

	/* Key in an ssh config file. */
	public const string CERTIFICATE_FILE = "CertificateFile";

	/* Key in an ssh config file. */
	public const string CIPHERS = "Ciphers";

	/* Key in an ssh config file. */
	public const string COMPRESSION = "Compression";

	/* Key in an ssh config file. */
	public const string CONNECTION_ATTEMPTS = "ConnectionAttempts";

	/*
	 * An OpenSSH time value for the connection timeout. In OpenSSH, this
	 * includes everything until the end of the initial key exchange; in JGit it
	 * covers only the underlying TCP connect.
	 *
	 * @since 6.1
	 */
	public const string CONNECT_TIMEOUT = "ConnectTimeout";

	/* Key in an ssh config file. */
	public const string CONTROL_PATH = "ControlPath";

	/* Key in an ssh config file. */
	public const string GLOBAL_KNOWN_HOSTS_FILE = "GlobalKnownHostsFile";

	/*
	 * Key in an ssh config file.
	 *
	 * @since 5.5
	 */
	public const string HASH_KNOWN_HOSTS = "HashKnownHosts";

	/* Key in an ssh config file. */
	public const string HOST = "Host";

	/* Key in an ssh config file. */
	public const string HOST_KEY_ALGORITHMS = "HostKeyAlgorithms";

	/* Key in an ssh config file. */
	public const string HOST_NAME = "HostName";

	/* Key in an ssh config file. */
	public const string IDENTITIES_ONLY = "IdentitiesOnly";

	/* Key in an ssh config file. */
	public const string IDENTITY_AGENT = "IdentityAgent";

	/* Key in an ssh config file. */
	public const string IDENTITY_FILE = "IdentityFile";

	/* Key in an ssh config file. */
	public const string KEX_ALGORITHMS = "KexAlgorithms";

	/* Key in an ssh config file. */
	public const string LOCAL_COMMAND = "LocalCommand";

	/* Key in an ssh config file. */
	public const string LOCAL_FORWARD = "LocalForward";

	/* Key in an ssh config file. */
	public const string MACS = "MACs";

	/* Key in an ssh config file. */
	public const string NUMBER_OF_PASSWORD_PROMPTS = "NumberOfPasswordPrompts";

	/*
	 * Path to a shared library of a PKCS11 key provider, or "none".
	 * <p>
	 * If set and not "none", the provider's keys should be used.
	 * </p>
	 *
	 * @since 6.7
	 */
	public const string PKCS11_PROVIDER = "PKCS11Provider";

	/*
	 * Non-standard JGit addition: specify the PKCS#11 slot list index of the
	 * token to use. A positive number; defaults to zero; ignored if negative
	 * (in which case zero is used, too).
	 *
	 * @since 6.7
	 */
	public const string PKCS11_SLOT_LIST_INDEX = "PKCS11SlotListIndex";

	/* Key in an ssh config file. */
	public const string PORT = "Port";

	/* Key in an ssh config file. */
	public const string PREFERRED_AUTHENTICATIONS = "PreferredAuthentications";

	/*
	 * Key in an ssh config file; defines signature algorithms for public key
	 * authentication as a comma-separated list.
	 *
	 * @since 5.11.1
	 */
	public const string PUBKEY_ACCEPTED_ALGORITHMS = "PubkeyAcceptedAlgorithms";

	/* Key in an ssh config file. */
	public const string PROXY_COMMAND = "ProxyCommand";

	/*
	 * Comma-separated list of jump hosts, defining a jump host chain <em>in
	 * reverse order</em>. Each jump host is a SSH URI or "[user@]host[:port]".
	 * <p>
	 * Reverse order means: to connect {@literal A -> B -> target}, one can do
	 * in {@code ~/.ssh/config} either of:
	 * </p>
	 *
	 * <pre>
	 * Host target
	 *   ProxyJump B,A
	 * </pre>
	 * <p>
	 * <em>or</em>
	 * </p>
	 *
	 * <pre>
	 * Host target
	 *   ProxyJump B
	 *
	 * Host B
	 *   ProxyJump A
	 * </pre>
	 *
	 * @since 5.10
	 */
	public const string PROXY_JUMP = "ProxyJump";

	/* Key in an ssh config file. */
	public const string REMOTE_COMMAND = "RemoteCommand";

	/* Key in an ssh config file. */
	public const string REMOTE_FORWARD = "RemoteForward";

	/*
	 * (Absolute) path to a middleware library the SSH agent shall use to load
	 * SK (U2F) keys.
	 *
	 * @since 6.1
	 */
	public const string SECURITY_KEY_PROVIDER = "SecurityKeyProvider";

	/* Key in an ssh config file. */
	public const string SEND_ENV = "SendEnv";

	/* Key in an ssh config file. */
	public const string STRICT_HOST_KEY_CHECKING = "StrictHostKeyChecking";

	/* Key in an ssh config file. */
	public const string USER = "User";

	/* Key in an ssh config file. */
	public const string USER_KNOWN_HOSTS_FILE = "UserKnownHostsFile";

	// Values
	/* Flag value. */
	public const string YES = "yes";

	/* Flag value. */
	public const string ON = "on";

	/* Flag value. */
	public const string TRUE = "true";

	/* Flag value. */
	public const string NO = "no";

	/* Flag value. */
	public const string OFF = "off";

	/* Flag value. */
	public const string FALSE = "false";

	/*
	 * Property value. Some keys accept a special 'none' value to override and
	 * clear a setting otherwise contributed by another host entry, for instance
	 * {@link #PROXY_COMMAND} or {@link #PROXY_JUMP}. Example:
	 *
	 * <pre>
	 * Host bastion.example.org
	 *   ProxyJump none
	 *
	 * Host *.example.org
	 *   ProxyJump bastion.example.org
	 * </pre>
	 * <p>
	 * OpenSSH supports this since OpenSSH 7.8.
	 * </p>
	 *
	 * @since 6.0
	 */
	public const string NONE = "none";

	// Default identity file names
	/* Name of the default RSA private identity file. */
	public const string ID_RSA = "id_rsa";

	/* Name of the default DSA private identity file. */
	public const string ID_DSA = "id_dsa";

	/* Name of the default ECDSA private identity file. */
	public const string ID_ECDSA = "id_ecdsa";

	/* Name of the default ED25519 private identity file. */
	public const string ID_ED25519 = "id_ed25519";

	/* All known default identity file names. */
	public static readonly string[] DEFAULT_IDENTITIES = new string[] { ID_RSA, ID_DSA, ID_ECDSA, ID_ED25519 };

	/*
	 * Name of the environment variable holding the Unix domain socket for
	 * communication with an SSH agent.
	 *
	 * @since 6.1
	 */
	public const string ENV_SSH_AUTH_SOCKET = "SSH_AUTH_SOCK";
}
