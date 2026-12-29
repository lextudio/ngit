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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using RemoteConfig = NGit.Transport.RemoteConfig;
using Repository = NGit.Repository;

/*
 * Used to obtain the list of remotes.
 *
 * This class has setters for all supported options and arguments of this
 * command and a {@link #call()} method to finally execute the command.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-remote.html" > Git
 *      documentation about Remote</a>
 * @since 4.2
 */
public class RemoteListCommand : GitCommand<List<RemoteConfig>> {
	/*
	 * <p>
	 * Constructor for RemoteListCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal RemoteListCommand(Repository repo) : base(repo) {
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code remote} command with all the options and parameters
	 * collected by the setter methods of this class.
	 */
	public override List<RemoteConfig> Call() {
		CheckCallable();
		try {
			return RemoteConfig.GetAllRemoteConfigs(repo.GetConfig());
		}
		catch (URISyntaxException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}
}
