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

/// <summary>
/// Used to obtain the list of remotes.
///
/// This class has setters for all supported options and arguments of this
/// command and a <c>call()</c> method to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-remote.html"/>
public class RemoteListCommand : GitCommand<List<RemoteConfig>> {
	/// <summary>Constructor for RemoteListCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RemoteListCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// Executes the <c>remote</c> command with all the options and parameters
	/// collected by the setter methods of this class.
	/// </summary>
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
