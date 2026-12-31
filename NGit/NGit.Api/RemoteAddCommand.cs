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
using Constants = NGit.Constants;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;
using StoredConfig = NGit.StoredConfig;
using URIish = NGit.Transport.URIish;

/// <summary>
/// Used to add a new remote.
///
/// This class has setters for all supported options and arguments of this
/// command and a <c>call()</c> method to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-remote.html"/>
public class RemoteAddCommand : GitCommand<RemoteConfig> {
	private string name;

	private URIish uri;

	/// <summary>Constructor for RemoteAddCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RemoteAddCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>The name of the remote to add.</summary>
	/// <param name="name">a remote name</param>
	/// <returns>this instance</returns>
	public virtual RemoteAddCommand SetName(string name) {
		this.name = name;
		return this;
	}

	/// <summary>The URL of the repository for the new remote.</summary>
	/// <param name="uri">an URL for the remote</param>
	/// <returns>this instance</returns>
	public virtual RemoteAddCommand SetUri(URIish uri) {
		this.uri = uri;
		return this;
	}

	/// <summary>
	/// Executes the <c>remote add</c> command with all the options and
	/// parameters collected by the setter methods of this class.
	/// </summary>
	public override RemoteConfig Call() {
		CheckCallable();
		try {
			StoredConfig config = repo.GetConfig();
			RemoteConfig remote = new RemoteConfig(config, name);
			RefSpec refSpec = new RefSpec();
			refSpec = refSpec.SetForceUpdate(true);
			refSpec = refSpec.SetSourceDestination(Constants.R_HEADS + "*", Constants.R_REMOTES + name + "/*");
			//$NON-NLS-1$
			remote.AddFetchRefSpec(refSpec);
			remote.AddURI(uri);
			remote.Update(config);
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
