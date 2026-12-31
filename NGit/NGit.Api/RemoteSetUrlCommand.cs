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
using StoredConfig = NGit.StoredConfig;
using URIish = NGit.Transport.URIish;

/// <summary>
/// Used to change the URL of a remote.
///
/// This class has setters for all supported options and arguments of this
/// command and a <c>call()</c> method to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-remote.html"/>
public class RemoteSetUrlCommand : GitCommand<RemoteConfig> {
	/// <summary>The available URI types for the remote.</summary>
	public class UriType : Sharpen.Enum {
		/// <summary>Fetch URL for the remote.</summary>
		[Sharpen.JavaName("FETCH")] public static readonly UriType Fetch = (UriType)new UriType().Init("FETCH", 0);

		/// <summary>Push URL for the remote.</summary>
		[Sharpen.JavaName("PUSH")] public static readonly UriType Push = (UriType)new UriType().Init("PUSH", 1);

		private static readonly UriType[] values_ = { Fetch, Push };

		public static UriType[] Values() {
			return (UriType[])values_.Clone();
		}

		public static UriType ValueOf(string name) {
			return (UriType)Sharpen.Enum.ValueOf(typeof(UriType), name);
		}
	}

	private string remoteName;

	private URIish remoteUri;

	private RemoteSetUrlCommand.UriType type;

	/// <summary>Constructor for RemoteSetUrlCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal RemoteSetUrlCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>The name of the remote to change the URL for.</summary>
	/// <param name="remoteName">a remote remoteName</param>
	/// <returns><c>this</c></returns>
	public virtual RemoteSetUrlCommand SetRemoteName(string remoteName) {
		this.remoteName = remoteName;
		return this;
	}

	/// <summary>The new URL for the remote.</summary>
	/// <param name="remoteUri">an URL for the remote</param>
	/// <returns><c>this</c></returns>
	public virtual RemoteSetUrlCommand SetRemoteUri(URIish remoteUri) {
		this.remoteUri = remoteUri;
		return this;
	}

	/// <summary>Whether to change the push URL of the remote instead of the fetch URL.</summary>
	/// <param name="type">the <c>UriType</c> value to set</param>
	/// <returns><c>this</c></returns>
	public virtual RemoteSetUrlCommand SetUriType(RemoteSetUrlCommand.UriType type) {
		this.type = type;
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
			if (type == RemoteSetUrlCommand.UriType.Push) {
				List<URIish> uris = remote.PushURIs;
				if (uris.Size() > 1) {
					throw new JGitInternalException("remote.newtest.pushurl has multiple values");
					//$NON-NLS-1$
				}
				else if (uris.Size() == 1) {
					remote.RemovePushURI(uris.Get(0));
				}
				remote.AddPushURI(remoteUri);
			}
			else {
				List<URIish> uris = remote.URIs;
				if (uris.Size() > 1) {
					throw new JGitInternalException("remote.newtest.url has multiple values");
					//$NON-NLS-1$
				}
				else if (uris.Size() == 1) {
					remote.RemoveURI(uris.Get(0));
				}
				remote.AddURI(remoteUri);
			}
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
