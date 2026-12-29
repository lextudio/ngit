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
using StoredConfig = NGit.StoredConfig;
using URIish = NGit.Transport.URIish;

/*
 * Used to change the URL of a remote.
 *
 * This class has setters for all supported options and arguments of this
 * command and a {@link #call()} method to finally execute the command.
 *
 * @see <a href=
 *      "http://www.kernel.org/pub/software/scm/git/docs/git-remote.html" > Git
 *      documentation about Remote</a>
 * @since 4.2
 */
public class RemoteSetUrlCommand : GitCommand<RemoteConfig> {
	/*
	 * The available URI types for the remote.
	 *
	 * @since 5.3
	 */
	public class UriType : Sharpen.Enum {
		/*
		 * Fetch URL for the remote.
		 */
		public static readonly UriType FETCH = (UriType)new UriType().Init("FETCH", 0);

		/*
		 * Push URL for the remote.
		 */
		public static readonly UriType PUSH = (UriType)new UriType().Init("PUSH", 1);

		private static readonly UriType[] values_ = { FETCH, PUSH };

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

	/*
	 * <p>
	 * Constructor for RemoteSetUrlCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal RemoteSetUrlCommand(Repository repo) : base(repo) {
	}

	/*
	 * The name of the remote to change the URL for.
	 *
	 * @param remoteName
	 *            a remote remoteName
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual RemoteSetUrlCommand SetRemoteName(string remoteName) {
		this.remoteName = remoteName;
		return this;
	}

	/*
	 * The new URL for the remote.
	 *
	 * @param remoteUri
	 *            an URL for the remote
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual RemoteSetUrlCommand SetRemoteUri(URIish remoteUri) {
		this.remoteUri = remoteUri;
		return this;
	}

	/*
	 * Whether to change the push URL of the remote instead of the fetch URL.
	 *
	 * @param type
	 *            the <code>UriType</code> value to set
	 * @return {@code this}
	 * @since 5.3
	 */
	public virtual RemoteSetUrlCommand SetUriType(RemoteSetUrlCommand.UriType type) {
		this.type = type;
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
			if (type == RemoteSetUrlCommand.UriType.PUSH) {
				List<URIish> uris = remote.GetPushURIs();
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
				List<URIish> uris = remote.GetURIs();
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
