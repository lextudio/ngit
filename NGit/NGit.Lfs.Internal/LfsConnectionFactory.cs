/*
 * Copyright (C) 2017, 2022 Markus Duft <markus.duft@ssi-schaefer.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Internal;

using Sharpen;
using CommandFailedException = NGit.Errors.CommandFailedException;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using HttpConfig = NGit.Transport.HttpConfig;
using HttpSupport = NGit.Util.HttpSupport;
using HttpTransport = NGit.Transport.HttpTransport;
using IHttpConnection = NGit.Transport.Http.IHttpConnection;
using IProtocol = NGit.Lfs.IProtocol;
using LfsConfigInvalidException = NGit.Lfs.Errors.LfsConfigInvalidException;
using LfsPointer = NGit.Lfs.LfsPointer;
using Repository = NGit.Repository;
using SshSupport = NGit.Util.SshSupport;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using URIish = NGit.Transport.URIish;

/// <summary>Provides means to get a valid LFS connection for a given repository.</summary>
public class LfsConnectionFactory {
	[Sharpen.JavaName("SSH_AUTH_TIMEOUT_SECONDS")] private const int SshAuthTimeoutSeconds = 30;

	[Sharpen.JavaName("SCHEME_HTTPS")] private const string SchemeHttps = "https";

	//$NON-NLS-1$
	[Sharpen.JavaName("SCHEME_SSH")] private const string SchemeSsh = "ssh";

	//$NON-NLS-1$
	private static readonly Map<string, LfsConnectionFactory.AuthCache> sshAuthCache = new TreeMap<string, LfsConnectionFactory.AuthCache>();

	/// <summary>
	/// Determine URL of LFS server by looking into config parameters lfs.url,
	/// lfs.[remote].url or remote.[remote].url. The LFS server URL is computed
	/// from remote.[remote].url by appending "/info/lfs". In case there is no
	/// URL configured, a SSH remote URI can be used to auto-detect the LFS URI
	/// by using the remote "git-lfs-authenticate" command.
	/// </summary>
	/// <param name="db">the repository to work with</param>
	/// <param name="method">
	/// the method (GET,PUT,...) of the request this connection will
	///            be used for
	/// </param>
	/// <param name="purpose">the action, e.g. Protocol.OPERATION_DOWNLOAD</param>
	/// <returns>
	/// the connection for the lfs server. e.g.
	///         "https://github.com/github/git-lfs.git/info/lfs"
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public static IHttpConnection GetLfsConnection(Repository db, string method, string purpose) {
		StoredConfig config = db.GetConfig();
		Map<string, string> additionalHeaders = new TreeMap<string, string>();
		string lfsUrl = GetLfsUrl(db, purpose, additionalHeaders);
		URL url = new URL(lfsUrl + IProtocol.ObjectsLfsEndpoint);
		IHttpConnection connection = HttpTransport.GetConnectionFactory().Create(url, HttpSupport.ProxyFor(ProxySelector.GetDefault(), url));
		connection.SetDoOutput(true);
		if (url.GetProtocol().Equals(SchemeHttps) && !config.GetBoolean(HttpConfig.Http, HttpConfig.SslVerifyKey, true)) {
			HttpSupport.DisableSslVerify(connection);
		}
		connection.RequestMethod = method;
		connection.SetRequestProperty(HttpSupport.HdrAccept, IProtocol.ContenttypeVndGitLfsJson);
		connection.SetRequestProperty(HttpSupport.HdrContentType, IProtocol.ContenttypeVndGitLfsJson);
		additionalHeaders.ForEach(new BiConsumerLambda<string, string>((k, v) => connection.SetRequestProperty(k, v)));
		return connection;
	}

	/// <summary>Get LFS Server URL.</summary>
	/// <param name="db">the repository to work with</param>
	/// <param name="purpose">the action, e.g. Protocol.OPERATION_DOWNLOAD</param>
	/// <param name="additionalHeaders">additional headers that can be used to connect to LFS server</param>
	/// <returns>
	/// the URL for the LFS server. e.g.
	///         "https://github.com/github/git-lfs.git/info/lfs"
	/// </returns>
	/// <exception cref="System.IO.IOException">if the LFS config is invalid or cannot be accessed</exception>
	/// <seealso href="https://github.com/git-lfs/git-lfs/blob/main/docs/api/server-discovery.md"/>
	private static string GetLfsUrl(Repository db, string purpose, Map<string, string> additionalHeaders) {
		LfsConfig config = new LfsConfig(db);
		string lfsUrl = config.GetString(ConfigConstants.ConfigSectionLfs, null, ConfigConstants.ConfigKeyUrl);
		System.Exception ex = null;
		if (lfsUrl == null) {
			string remoteUrl = null;
			foreach (string remote in db.GetRemoteNames()) {
				lfsUrl = config.GetString(ConfigConstants.ConfigSectionLfs, remote, ConfigConstants.ConfigKeyUrl);
				// This could be done better (more precise logic), but according
				// to https://github.com/git-lfs/git-lfs/issues/1759 git-lfs
				// generally only supports 'origin' in an integrated workflow.
				if (lfsUrl == null && remote.Equals(Constants.DefaultRemoteName)) {
					remoteUrl = config.GetString(ConfigConstants.ConfigKeyRemote, remote, ConfigConstants.ConfigKeyUrl);
					break;
				}
			}
			if (lfsUrl == null && remoteUrl != null) {
				try {
					lfsUrl = DiscoverLfsUrl(db, purpose, additionalHeaders, remoteUrl);
				}
				catch (URISyntaxException e) {
					ex = e;
				}
				catch (System.IO.IOException e) {
					ex = e;
				}
				catch (CommandFailedException e) {
					ex = e;
				}
			}
		}
		if (lfsUrl == null) {
			if (ex != null) {
				throw new LfsConfigInvalidException(LfsText.Get().lfsNoDownloadUrl, ex);
			}
			throw new LfsConfigInvalidException(LfsText.Get().lfsNoDownloadUrl);
		}
		return lfsUrl;
	}

	private static string DiscoverLfsUrl(Repository db, string purpose, Map<string, string> additionalHeaders, string remoteUrl) {
		URIish u = new URIish(remoteUrl);
		if (u.Scheme == null || SchemeSsh.Equals(u.Scheme)) {
			IProtocol.ExpiringAction action = GetSshAuthentication(db, purpose, remoteUrl, u);
			additionalHeaders.PutAll(action.header);
			return action.href;
		}
		return StringUtils.NameWithDotGit(remoteUrl) + IProtocol.InfoLfsEndpoint;
	}

	private static IProtocol.ExpiringAction GetSshAuthentication(Repository db, string purpose, string remoteUrl, URIish u) {
		LfsConnectionFactory.AuthCache cached = sshAuthCache.Get(remoteUrl);
		IProtocol.ExpiringAction action = null;
		if (cached != null && cached.validUntil > JavaSystem.CurrentTimeMillis()) {
			action = cached.cachedAction;
		}
		if (action == null) {
			// discover and authenticate; git-lfs does "ssh
			// -p <port> -- <host> git-lfs-authenticate
			// <project> <upload/download>"
			string json = SshSupport.RunSshCommand(u.SetPath(""), null, db.FS, "git-lfs-authenticate " + ExtractProjectName(u) + " " + purpose, SshAuthTimeoutSeconds);
			action = IProtocol.Gson().FromJson<IProtocol.ExpiringAction>(json, typeof(IProtocol.ExpiringAction));
			// cache the result as long as possible.
			LfsConnectionFactory.AuthCache c = new LfsConnectionFactory.AuthCache(action);
			sshAuthCache.Put(remoteUrl, c);
		}
		return action;
	}

	/// <summary>
	/// Create a connection for the specified
	/// <see cref="IProtocol.Action"/>.
	/// </summary>
	/// <param name="repo">the repo to fetch required configuration from</param>
	/// <param name="action">the action for which to create a connection</param>
	/// <param name="method">the target method (GET or PUT)</param>
	/// <returns>a connection. output mode is not set.</returns>
	/// <exception cref="System.IO.IOException">in case of any error.</exception>
	public static IHttpConnection GetLfsContentConnection(Repository repo, IProtocol.Action action, string method) {
		URL contentUrl = new URL(action.href);
		IHttpConnection contentServerConn = HttpTransport.GetConnectionFactory().Create(contentUrl, HttpSupport.ProxyFor(ProxySelector.GetDefault(), contentUrl));
		contentServerConn.RequestMethod = method;
		if (action.header != null) {
			action.header.ForEach(new BiConsumerLambda<string, string>((k, v) => contentServerConn.SetRequestProperty(k, v)));
		}
		if (contentUrl.GetProtocol().Equals(SchemeHttps) && !repo.GetConfig().GetBoolean(HttpConfig.Http, HttpConfig.SslVerifyKey, true)) {
			HttpSupport.DisableSslVerify(contentServerConn);
		}
		contentServerConn.SetRequestProperty(HttpSupport.HdrAcceptEncoding, HttpSupport.EncodingGzip);
		return contentServerConn;
	}

	private static string ExtractProjectName(URIish u) {
		string path = u.Path;
		// begins with a slash if the url contains a port (gerrit vs. github).
		if (path.StartsWithOrdinal("/")) {
			//$NON-NLS-1$
			path = path.Substring(1);
		}
		if (path.EndsWithOrdinal(Constants.DotGit)) {
			return path.SubstringTo(0, path.Length - 4);
		}
		return path;
	}

	/// <summary>Create request that can be serialized to JSON</summary>
	/// <param name="operation">the operation to perform, e.g. Protocol.OPERATION_DOWNLOAD</param>
	/// <param name="resources">the LFS resources affected</param>
	/// <returns>a request that can be serialized to JSON</returns>
	public static IProtocol.Request ToRequest(string operation, params LfsPointer[] resources) {
		IProtocol.Request req = new IProtocol.Request();
		req.operation = operation;
		if (resources != null) {
			req.objects = new ArrayList<IProtocol.ObjectSpec>();
			foreach (LfsPointer res in resources) {
				IProtocol.ObjectSpec o = new IProtocol.ObjectSpec();
				o.oid = res.Oid.GetName();
				o.size = res.Size;
				req.objects.Add(o);
			}
		}
		return req;
	}

	internal sealed class AuthCache {
		[Sharpen.JavaName("AUTH_CACHE_EAGER_TIMEOUT")] internal const long AuthCacheEagerTimeout = 500;

		[Sharpen.JavaName("ISO_FORMAT")] internal static readonly DateTimeFormatter IsoFormat = DateTimeFormatter.OfPattern("yyyy-MM-dd'T'HH:mm:ss.SSSX");

		//$NON-NLS-1$
		/// <summary>Creates a cache entry for an authentication response.</summary>
		/// <param name="action">action with an additional expiration timestamp</param>
		/// <remarks>
		/// The timeout of the cache token is extracted from the given action. If
		/// no timeout can be determined, the token will be used only once.
		/// </remarks>
		public AuthCache(IProtocol.ExpiringAction action) {
			this.cachedAction = action;
			try {
				if (action.expiresIn != null && !action.expiresIn.IsEmpty()) {
					this.validUntil = (JavaSystem.CurrentTimeMillis() + Long.ParseLong(action.expiresIn)) - AuthCacheEagerTimeout;
				}
				else if (action.expiresAt != null && !action.expiresAt.IsEmpty()) {
					this.validUntil = ((ChronoZonedDateTime<LocalDate>)LocalDateTime.Parse(Strings.Chars(action.expiresAt), IsoFormat).AtZone(ZoneOffset.UTC)).ToInstant().ToEpochMilli() - AuthCacheEagerTimeout;
				}
				else {
					this.validUntil = JavaSystem.CurrentTimeMillis();
				}
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				this.validUntil = JavaSystem.CurrentTimeMillis();
			}
		}

		internal long validUntil;

		internal IProtocol.ExpiringAction cachedAction;
	}
}
