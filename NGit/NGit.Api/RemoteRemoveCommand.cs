/*
 * Copyright (C) 2015, Kaloyan Raev <kaloyan.r@zend.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using RemoteConfig = NGit.Transport.RemoteConfig;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;

/*
 * Used to remove an existing remote.
 *
 * This class has setters for all supported options and arguments of this
 * command and a {@link #call()} method to finally execute the command.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-remote.html" > Git
 *      documentation about Remote</a>
 * @since 4.2
 */
public class RemoteRemoveCommand : GitCommand<RemoteConfig> {
	private string remoteName;

	/*
	 * <p>
	 * Constructor for RemoteRemoveCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal RemoteRemoveCommand(Repository repo) : base(repo) {
	}

	/*
	 * The name of the remote to remove.
	 *
	 * @param remoteName
	 *            a remote name
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual RemoteRemoveCommand SetRemoteName(string remoteName) {
		this.remoteName = remoteName;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code remote} command with all the options and parameters
	 * collected by the setter methods of this class.
	 */
	public override RemoteConfig Call() {
		CheckCallable();
		try {
			StoredConfig config = repo.GetConfig();
			RemoteConfig remote = new RemoteConfig(config, remoteName);
			config.UnsetSection(ConfigConstants.CONFIG_KEY_REMOTE, remoteName);
			config.Save();
			return remote;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (URISyntaxException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}
}
