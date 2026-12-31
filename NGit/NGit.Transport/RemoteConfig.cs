/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using Config = NGit.Config;

/// <summary>A remembered remote repository, including URLs and RefSpecs.</summary>
/// <remarks>
/// A remote configuration remembers one or more URLs for a frequently accessed
/// remote repository as well as zero or more fetch and push specifications
/// describing how refs should be transferred between this repository and the
/// remote repository.
/// </remarks>
public class RemoteConfig {
	[Sharpen.JavaName("SECTION")] private const string Section = "remote";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_URL")] private const string KeyUrl = "url";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_PUSHURL")] private const string KeyPushurl = "pushurl";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_FETCH")] private const string KeyFetch = "fetch";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_PUSH")] private const string KeyPush = "push";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_UPLOADPACK")] private const string KeyUploadpack = "uploadpack";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_RECEIVEPACK")] private const string KeyReceivepack = "receivepack";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_TAGOPT")] private const string KeyTagopt = "tagopt";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_MIRROR")] private const string KeyMirror = "mirror";

	//$NON-NLS-1$
	[Sharpen.JavaName("KEY_TIMEOUT")] private const string KeyTimeout = "timeout";

	//$NON-NLS-1$
	[Sharpen.JavaName("DEFAULT_MIRROR")] private const bool DefaultMirror = false;

	/// <summary>Default value for <see cref="RemoteConfig.UploadPack"/> if not specified.</summary>
	[Sharpen.JavaName("DEFAULT_UPLOAD_PACK")] public const string DefaultUploadPack = "git-upload-pack";

	//$NON-NLS-1$
	/// <summary>Default value for <see cref="RemoteConfig.ReceivePack"/> if not specified.</summary>
	[Sharpen.JavaName("DEFAULT_RECEIVE_PACK")] public const string DefaultReceivePack = "git-receive-pack";

	//$NON-NLS-1$
	/// <summary>
	/// Parse all remote blocks in an existing configuration file, looking for
	/// remotes configuration.
	/// </summary>
	/// <param name="rc">
	/// the existing configuration to get the remote settings from.
	///            The configuration must already be loaded into memory.
	/// </param>
	/// <returns>
	/// all remotes configurations existing in provided repository
	///         configuration. Returned configurations are ordered
	///         lexicographically by names.
	/// </returns>
	/// <remarks>
	/// Throws <c>java.net.URISyntaxException</c> one of the URIs within the remote's configuration is invalid.
	/// </remarks>
	public static List<RemoteConfig> GetAllRemoteConfigs(Config rc) {
		List<string> names = new ArrayList<string>(rc.GetSubsections(Section));
		Collections.Sort<string>(names);
		List<RemoteConfig> result = new ArrayList<RemoteConfig>(names.Size());
		foreach (string name in names) {
			result.Add(new RemoteConfig(rc, name));
		}
		return result;
	}

	private string name;

	private List<URIish> uris;

	private List<URIish> pushURIs;

	private List<RefSpec> fetch;

	private List<RefSpec> push;

	private string uploadpack;

	private string receivepack;

	private global::NGit.Transport.TagOpt tagopt;

	private bool mirror;

	private int timeout;

	/// <summary>Parse a remote block from an existing configuration file.</summary>
	/// <param name="rc">
	/// the existing configuration to get the remote settings from.
	///            The configuration must already be loaded into memory.
	/// </param>
	/// <param name="remoteName">subsection key indicating the name of this remote.</param>
	/// <remarks>
	/// <para>
	/// This constructor succeeds even if the requested remote is not defined
	/// within the supplied configuration file. If that occurs then there will be
	/// no URIs and no ref specifications known to the new instance.</para><para>Throws <c>java.net.URISyntaxException</c> one of the URIs within the remote's configuration is invalid.</para>
	/// </remarks>
	public RemoteConfig(Config rc, string remoteName) {
		name = remoteName;
		string[] vlst;
		string val;
		vlst = rc.GetStringList(Section, name, KeyUrl);
		UrlConfig urls = new UrlConfig(rc);
		uris = new ArrayList<URIish>(vlst.Length);
		foreach (string s in vlst) {
			uris.Add(new URIish(urls.Replace(s)));
		}
		string[] plst = rc.GetStringList(Section, name, KeyPushurl);
		pushURIs = new ArrayList<URIish>(plst.Length);
		foreach (string s in plst) {
			pushURIs.Add(new URIish(s));
		}
		if (pushURIs.IsEmpty()) {
			// Would default to the uris. If we have pushinsteadof, we must
			// supply rewritten push uris.
			if (urls.HasPushReplacements()) {
				foreach (string s in vlst) {
					string replaced = urls.ReplacePush(s);
					if (!s.Equals(replaced)) {
						pushURIs.Add(new URIish(replaced));
					}
				}
			}
		}
		fetch = rc.GetRefSpecs(Section, name, KeyFetch);
		push = rc.GetRefSpecs(Section, name, KeyPush);
		val = rc.GetString(Section, name, KeyUploadpack);
		if (val == null) {
			val = DefaultUploadPack;
		}
		uploadpack = val;
		val = rc.GetString(Section, name, KeyReceivepack);
		if (val == null) {
			val = DefaultReceivePack;
		}
		receivepack = val;
		try {
			val = rc.GetString(Section, name, KeyTagopt);
			tagopt = global::NGit.Transport.TagOpt.FromOption(val);
		}
		catch (System.ArgumentException e) {
			// C git silently ignores invalid tagopt values.
			tagopt = global::NGit.Transport.TagOpt.AutoFollow;
		}
		mirror = rc.GetBoolean(Section, name, KeyMirror, DefaultMirror);
		timeout = rc.GetInt(Section, name, KeyTimeout, 0);
	}

	/// <summary>Update this remote's definition within the configuration.</summary>
	/// <param name="rc">the configuration file to store ourselves into.</param>
	public virtual void Update(Config rc) {
		List<string> vlst = new ArrayList<string>();
		vlst.Clear();
		foreach (URIish u in URIs) {
			vlst.Add(u.ToPrivateString());
		}
		rc.SetStringList(Section, Name, KeyUrl, vlst);
		vlst.Clear();
		foreach (URIish u in PushURIs) {
			vlst.Add(u.ToPrivateString());
		}
		rc.SetStringList(Section, Name, KeyPushurl, vlst);
		vlst.Clear();
		foreach (RefSpec u in FetchRefSpecs) {
			vlst.Add(u.ToString());
		}
		rc.SetStringList(Section, Name, KeyFetch, vlst);
		vlst.Clear();
		foreach (RefSpec u in PushRefSpecs) {
			vlst.Add(u.ToString());
		}
		rc.SetStringList(Section, Name, KeyPush, vlst);
		Set(rc, KeyUploadpack, UploadPack, DefaultUploadPack);
		Set(rc, KeyReceivepack, ReceivePack, DefaultReceivePack);
		Set(rc, KeyTagopt, TagOpt.Option(), global::NGit.Transport.TagOpt.AutoFollow.Option());
		Set(rc, KeyMirror, mirror, DefaultMirror);
		Set(rc, KeyTimeout, timeout, 0);
	}

	private void Set(Config rc, string key, string currentValue, string defaultValue) {
		if (defaultValue.Equals(currentValue)) {
			Unset(rc, key);
		}
		else {
			rc.SetString(Section, Name, key, currentValue);
		}
	}

	private void Set(Config rc, string key, bool currentValue, bool defaultValue) {
		if (defaultValue == currentValue) {
			Unset(rc, key);
		}
		else {
			rc.SetBoolean(Section, Name, key, currentValue);
		}
	}

	private void Set(Config rc, string key, int currentValue, int defaultValue) {
		if (defaultValue == currentValue) {
			Unset(rc, key);
		}
		else {
			rc.SetInt(Section, Name, key, currentValue);
		}
	}

	private void Unset(Config rc, string key) {
		rc.Unset(Section, Name, key);
	}

	/// <summary>Get the local name this remote configuration is recognized as.</summary>
	/// <value>name assigned by the user to this configuration block.</value>
	public virtual string Name => name;

	/// <summary>Get all configured URIs under this remote.</summary>
	/// <value>the set of URIs known to this remote.</value>
	public virtual List<URIish> URIs => Collections.UnmodifiableList<URIish>(uris);

	/// <summary>Add a new URI to the end of the list of URIs.</summary>
	/// <param name="toAdd">the new URI to add to this remote.</param>
	/// <returns>true if the URI was added; false if it already exists.</returns>
	public virtual bool AddURI(URIish toAdd) {
		if (uris.Contains(toAdd)) {
			return false;
		}
		return uris.Add(toAdd);
	}

	/// <summary>Remove a URI from the list of URIs.</summary>
	/// <param name="toRemove">the URI to remove from this remote.</param>
	/// <returns>true if the URI was added; false if it already exists.</returns>
	public virtual bool RemoveURI(URIish toRemove) {
		return uris.Remove(toRemove);
	}

	/// <summary>Get all configured push-only URIs under this remote.</summary>
	/// <value>the set of URIs known to this remote.</value>
	public virtual List<URIish> PushURIs => Collections.UnmodifiableList<URIish>(pushURIs);

	/// <summary>Add a new push-only URI to the end of the list of URIs.</summary>
	/// <param name="toAdd">the new URI to add to this remote.</param>
	/// <returns>true if the URI was added; false if it already exists.</returns>
	public virtual bool AddPushURI(URIish toAdd) {
		if (pushURIs.Contains(toAdd)) {
			return false;
		}
		return pushURIs.Add(toAdd);
	}

	/// <summary>Remove a push-only URI from the list of URIs.</summary>
	/// <param name="toRemove">the URI to remove from this remote.</param>
	/// <returns>true if the URI was added; false if it already exists.</returns>
	public virtual bool RemovePushURI(URIish toRemove) {
		return pushURIs.Remove(toRemove);
	}

	/// <summary>Remembered specifications for fetching from a repository.</summary>
	/// <value>set of specs used by default when fetching.</value>
	public virtual List<RefSpec> FetchRefSpecs {
		get {
			return Collections.UnmodifiableList<RefSpec>(fetch);
		}
		set {
			fetch.Clear();
			fetch.AddAll(value);
		}
	}

	/// <summary>Add a new fetch RefSpec to this remote.</summary>
	/// <param name="s">the new specification to add.</param>
	/// <returns>true if the specification was added; false if it already exists.</returns>
	public virtual bool AddFetchRefSpec(RefSpec s) {
		if (fetch.Contains(s)) {
			return false;
		}
		return fetch.Add(s);
	}

	/// <summary>Remembered specifications for pushing to a repository.</summary>
	/// <value>set of specs used by default when pushing.</value>
	public virtual List<RefSpec> PushRefSpecs {
		get {
			return Collections.UnmodifiableList<RefSpec>(push);
		}
		set {
			push.Clear();
			push.AddAll(value);
		}
	}

	/// <summary>Remove a fetch RefSpec from this remote.</summary>
	/// <param name="s">the specification to remove.</param>
	/// <returns>true if the specification existed and was removed.</returns>
	public virtual bool RemoveFetchRefSpec(RefSpec s) {
		return fetch.Remove(s);
	}

	/// <summary>Add a new push RefSpec to this remote.</summary>
	/// <param name="s">the new specification to add.</param>
	/// <returns>true if the specification was added; false if it already exists.</returns>
	public virtual bool AddPushRefSpec(RefSpec s) {
		if (push.Contains(s)) {
			return false;
		}
		return push.Add(s);
	}

	/// <summary>Remove a push RefSpec from this remote.</summary>
	/// <param name="s">the specification to remove.</param>
	/// <returns>true if the specification existed and was removed.</returns>
	public virtual bool RemovePushRefSpec(RefSpec s) {
		return push.Remove(s);
	}

	/// <summary>Override for the location of 'git-upload-pack' on the remote system.</summary>
	/// <value>
	/// location of 'git-upload-pack' on the remote system. If no
	///         location has been configured the default of 'git-upload-pack' is
	///         returned instead.
	/// </value>
	/// <remarks>
	/// This value is only useful for an SSH style connection, where Git is
	/// asking the remote system to execute a program that provides the necessary
	/// network protocol.
	/// </remarks>
	public virtual string UploadPack => uploadpack;

	/// <summary>Override for the location of 'git-receive-pack' on the remote system.</summary>
	/// <value>
	/// location of 'git-receive-pack' on the remote system. If no
	///         location has been configured the default of 'git-receive-pack' is
	///         returned instead.
	/// </value>
	/// <remarks>
	/// This value is only useful for an SSH style connection, where Git is
	/// asking the remote system to execute a program that provides the necessary
	/// network protocol.
	/// </remarks>
	public virtual string ReceivePack => receivepack;

	/// <summary>Get the description of how annotated tags should be treated during fetch.</summary>
	/// <value>option indicating the behavior of annotated tags in fetch.</value>
	public virtual global::NGit.Transport.TagOpt TagOpt {
		get {
			return tagopt;
		}
		set {
			tagopt = value != null ? value : global::NGit.Transport.TagOpt.AutoFollow;
		}
	}

	/// <summary>
	/// Whether pushing to the remote automatically deletes remote refs which
	/// don't exist on the source side.
	/// </summary>
	/// <value>
	/// true if pushing to the remote automatically deletes remote refs
	///         which don't exist on the source side.
	/// </value>
	public virtual bool IsMirror {
		get {
			return mirror;
		}
		set {
			mirror = value;
		}
	}

	/// <summary>Get timeout (in seconds) before aborting an IO operation.</summary>
	/// <value>timeout (in seconds) before aborting an IO operation.</value>
	public virtual int Timeout {
		get {
			return timeout;
		}
		set {
			timeout = value;
		}
	}
}
