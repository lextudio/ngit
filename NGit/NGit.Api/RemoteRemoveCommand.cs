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
using StoredConfig = NGit.StoredConfig;

/// <summary>
/// Used to remove an existing remote.
///
/// This class has setters for all supported options and arguments of this
/// command and a <c>call()</c> method to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-remote.html"/>
public class RemoteRemoveCommand : GitCommand<RemoteConfig> {
	private string remoteName;

	/// <summary>Constructor for RemoteRemoveCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RemoteRemoveCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>The name of the remote to remove.</summary>
	/// <param name="remoteName">a remote name</param>
	/// <returns><c>this</c></returns>
	public virtual RemoteRemoveCommand SetRemoteName(string remoteName) {
		this.remoteName = remoteName;
		return this;
	}

	/// <summary>
	/// Executes the <c>remote</c> command with all the options and parameters
	/// collected by the setter methods of this class.
	/// </summary>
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
