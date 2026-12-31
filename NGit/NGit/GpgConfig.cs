/*
 * Copyright (C) 2018, 2021 Salesforce and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>Typed access to GPG related configuration options.</summary>
public class GpgConfig {
	/// <summary>Config values for gpg.format.</summary>
	public class GpgFormat : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>Value for openpgp</summary>
		[Sharpen.JavaName("OPENPGP")] public static readonly GpgFormat Openpgp = (GpgFormat)new GpgFormat("openpgp").Init("OPENPGP", 0);

		//$NON-NLS-1$
		/// <summary>Value for x509</summary>
		public static readonly GpgFormat X509 = (GpgFormat)new GpgFormat("x509").Init("X509", 1);

		//$NON-NLS-1$
		/// <summary>Value for ssh.</summary>
		[Sharpen.JavaName("SSH")] public static readonly GpgFormat Ssh = (GpgFormat)new GpgFormat("ssh").Init("SSH", 2);

		private static readonly GpgFormat[] values_ = { Openpgp, X509, Ssh };

		public static GpgFormat[] Values() {
			return (GpgFormat[])values_.Clone();
		}

		public static GpgFormat ValueOf(string name) {
			return (GpgFormat)Sharpen.Enum.ValueOf(typeof(GpgFormat), name);
		}

		//$NON-NLS-1$
		internal readonly string configValue;

		internal GpgFormat(string configValue) {
			this.configValue = configValue;
		}

		public virtual bool MatchConfigValue(string s) {
			return configValue.Equals(s);
		}

		public virtual string ToConfigValue() {
			return configValue;
		}
	}

	private readonly GpgConfig.GpgFormat keyFormat;

	private readonly string signingKey;

	private readonly string program;

	private readonly bool signCommits;

	private readonly bool signAllTags;

	private readonly bool forceAnnotated;

	private readonly string sshDefaultKeyCommand;

	private readonly string sshAllowedSignersFile;

	private readonly string sshRevocationFile;

	/// <summary>Create a new GPG config that reads the configuration from config.</summary>
	/// <param name="config">the config to read from</param>
	public GpgConfig(Config config) {
		keyFormat = config.GetEnum<GpgConfig.GpgFormat>(ConfigConstants.ConfigGpgSection, null, ConfigConstants.ConfigKeyFormat, GpgConfig.GpgFormat.Openpgp);
		signingKey = config.GetString(ConfigConstants.ConfigUserSection, null, ConfigConstants.ConfigKeySigningkey);
		string exe = config.GetString(ConfigConstants.ConfigGpgSection, keyFormat.ToConfigValue(), ConfigConstants.ConfigKeyProgram);
		if (exe == null && GpgConfig.GpgFormat.Openpgp.Equals(keyFormat)) {
			exe = config.GetString(ConfigConstants.ConfigGpgSection, null, ConfigConstants.ConfigKeyProgram);
		}
		program = exe;
		signCommits = config.GetBoolean(ConfigConstants.ConfigCommitSection, ConfigConstants.ConfigKeyGpgsign, false);
		signAllTags = config.GetBoolean(ConfigConstants.ConfigTagSection, ConfigConstants.ConfigKeyGpgsign, false);
		forceAnnotated = config.GetBoolean(ConfigConstants.ConfigTagSection, ConfigConstants.ConfigKeyForceSignAnnotated, false);
		sshDefaultKeyCommand = config.GetString(ConfigConstants.ConfigGpgSection, ConfigConstants.ConfigSshSubsection, ConfigConstants.ConfigKeySshDefaultKeyCommand);
		sshAllowedSignersFile = config.GetString(ConfigConstants.ConfigGpgSection, ConfigConstants.ConfigSshSubsection, ConfigConstants.ConfigKeySshAllowedSignersFile);
		sshRevocationFile = config.GetString(ConfigConstants.ConfigGpgSection, ConfigConstants.ConfigSshSubsection, ConfigConstants.ConfigKeySshRevocationFile);
	}

	/// <summary>Retrieves the config value of gpg.format.</summary>
	/// <value>the <see cref="GpgConfig.GpgFormat"/></value>
	public virtual GpgConfig.GpgFormat KeyFormat => keyFormat;

	/// <summary>
	/// Retrieves the value of the configured GPG program to use, as defined by
	/// gpg.openpgp.program, gpg.x509.program (depending on the defined
	/// <see cref="GpgConfig.KeyFormat">format</see>), or gpg.program.
	/// </summary>
	/// <value>the program string configured, or <c>null</c> if none</value>
	public virtual string Program => program;

	/// <summary>Retrieves the config value of user.signingKey.</summary>
	/// <value>the value of user.signingKey (may be <c>null</c>)</value>
	public virtual string SigningKey => signingKey;

	/// <summary>Retrieves the config value of commit.gpgSign.</summary>
	/// <value>the value of commit.gpgSign (defaults to <c>false</c>)</value>
	public virtual bool IsSignCommits => signCommits;

	/// <summary>Retrieves the value of git config <c>tag.gpgSign</c>.</summary>
	/// <value>the value of <c>tag.gpgSign</c>; by default <c>false</c></value>
	public virtual bool IsSignAllTags => signAllTags;

	/// <summary>Retrieves the value of git config <c>tag.forceSignAnnotated</c>.</summary>
	/// <value>
	/// the value of <c>tag.forceSignAnnotated</c>; by default
	///         <c>false</c>
	/// </value>
	public virtual bool IsSignAnnotated => forceAnnotated;

	/// <summary>Retrieves the value of git config <c>gpg.ssh.defaultKeyCommand</c>.</summary>
	/// <value>the value of <c>gpg.ssh.defaultKeyCommand</c></value>
	public virtual string SshDefaultKeyCommand => sshDefaultKeyCommand;

	/// <summary>Retrieves the value of git config <c>gpg.ssh.allowedSignersFile</c>.</summary>
	/// <value>the value of <c>gpg.ssh.allowedSignersFile</c></value>
	public virtual string SshAllowedSignersFile => sshAllowedSignersFile;

	/// <summary>Retrieves the value of git config <c>gpg.ssh.revocationFile</c>.</summary>
	/// <value>the value of <c>gpg.ssh.revocationFile</c></value>
	public virtual string SshRevocationFile => sshRevocationFile;
}
