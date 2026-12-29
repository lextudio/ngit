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

/*
 * Typed access to GPG related configuration options.
 *
 * @since 5.2
 */
public class GpgConfig {
	/*
	 * Config values for gpg.format.
	 */
	public class GpgFormat : Sharpen.Enum, Config.ConfigEnum {
		/* Value for openpgp */
		public static readonly GpgFormat OPENPGP = (GpgFormat)new GpgFormat("openpgp").Init("OPENPGP", 0);

		//$NON-NLS-1$
		/* Value for x509 */
		public static readonly GpgFormat X509 = (GpgFormat)new GpgFormat("x509").Init("X509", 1);

		//$NON-NLS-1$
		/*
		 * Value for ssh.
		 *
		 * @since 7.0
		 */
		public static readonly GpgFormat SSH = (GpgFormat)new GpgFormat("ssh").Init("SSH", 2);

		private static readonly GpgFormat[] values_ = { OPENPGP, X509, SSH };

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

	/*
	 * Create a new GPG config that reads the configuration from config.
	 *
	 * @param config
	 *            the config to read from
	 */
	public GpgConfig(Config config) {
		keyFormat = config.GetEnum<GpgConfig.GpgFormat>(ConfigConstants.CONFIG_GPG_SECTION, null, ConfigConstants.CONFIG_KEY_FORMAT, GpgConfig.GpgFormat.OPENPGP);
		signingKey = config.GetString(ConfigConstants.CONFIG_USER_SECTION, null, ConfigConstants.CONFIG_KEY_SIGNINGKEY);
		string exe = config.GetString(ConfigConstants.CONFIG_GPG_SECTION, keyFormat.ToConfigValue(), ConfigConstants.CONFIG_KEY_PROGRAM);
		if (exe == null && GpgConfig.GpgFormat.OPENPGP.Equals(keyFormat)) {
			exe = config.GetString(ConfigConstants.CONFIG_GPG_SECTION, null, ConfigConstants.CONFIG_KEY_PROGRAM);
		}
		program = exe;
		signCommits = config.GetBoolean(ConfigConstants.CONFIG_COMMIT_SECTION, ConfigConstants.CONFIG_KEY_GPGSIGN, false);
		signAllTags = config.GetBoolean(ConfigConstants.CONFIG_TAG_SECTION, ConfigConstants.CONFIG_KEY_GPGSIGN, false);
		forceAnnotated = config.GetBoolean(ConfigConstants.CONFIG_TAG_SECTION, ConfigConstants.CONFIG_KEY_FORCE_SIGN_ANNOTATED, false);
		sshDefaultKeyCommand = config.GetString(ConfigConstants.CONFIG_GPG_SECTION, ConfigConstants.CONFIG_SSH_SUBSECTION, ConfigConstants.CONFIG_KEY_SSH_DEFAULT_KEY_COMMAND);
		sshAllowedSignersFile = config.GetString(ConfigConstants.CONFIG_GPG_SECTION, ConfigConstants.CONFIG_SSH_SUBSECTION, ConfigConstants.CONFIG_KEY_SSH_ALLOWED_SIGNERS_FILE);
		sshRevocationFile = config.GetString(ConfigConstants.CONFIG_GPG_SECTION, ConfigConstants.CONFIG_SSH_SUBSECTION, ConfigConstants.CONFIG_KEY_SSH_REVOCATION_FILE);
	}

	/*
	 * Retrieves the config value of gpg.format.
	 *
	 * @return the {@link org.eclipse.jgit.lib.GpgConfig.GpgFormat}
	 */
	public virtual GpgConfig.GpgFormat GetKeyFormat() {
		return keyFormat;
	}

	/*
	 * Retrieves the value of the configured GPG program to use, as defined by
	 * gpg.openpgp.program, gpg.x509.program (depending on the defined
	 * {@link #getKeyFormat() format}), or gpg.program.
	 *
	 * @return the program string configured, or {@code null} if none
	 * @since 5.11
	 */
	public virtual string GetProgram() {
		return program;
	}

	/*
	 * Retrieves the config value of user.signingKey.
	 *
	 * @return the value of user.signingKey (may be <code>null</code>)
	 */
	public virtual string GetSigningKey() {
		return signingKey;
	}

	/*
	 * Retrieves the config value of commit.gpgSign.
	 *
	 * @return the value of commit.gpgSign (defaults to <code>false</code>)
	 */
	public virtual bool IsSignCommits() {
		return signCommits;
	}

	/*
	 * Retrieves the value of git config {@code tag.gpgSign}.
	 *
	 * @return the value of {@code tag.gpgSign}; by default {@code false}
	 *
	 * @since 5.11
	 */
	public virtual bool IsSignAllTags() {
		return signAllTags;
	}

	/*
	 * Retrieves the value of git config {@code tag.forceSignAnnotated}.
	 *
	 * @return the value of {@code tag.forceSignAnnotated}; by default
	 *         {@code false}
	 *
	 * @since 5.11
	 */
	public virtual bool IsSignAnnotated() {
		return forceAnnotated;
	}

	/*
	 * Retrieves the value of git config {@code gpg.ssh.defaultKeyCommand}.
	 *
	 * @return the value of {@code gpg.ssh.defaultKeyCommand}
	 *
	 * @since 7.1
	 */
	public virtual string GetSshDefaultKeyCommand() {
		return sshDefaultKeyCommand;
	}

	/*
	 * Retrieves the value of git config {@code gpg.ssh.allowedSignersFile}.
	 *
	 * @return the value of {@code gpg.ssh.allowedSignersFile}
	 *
	 * @since 7.1
	 */
	public virtual string GetSshAllowedSignersFile() {
		return sshAllowedSignersFile;
	}

	/*
	 * Retrieves the value of git config {@code gpg.ssh.revocationFile}.
	 *
	 * @return the value of {@code gpg.ssh.revocationFile}
	 *
	 * @since 7.1
	 */
	public virtual string GetSshRevocationFile() {
		return sshRevocationFile;
	}
}
