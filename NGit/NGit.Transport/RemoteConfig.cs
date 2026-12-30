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

/*
 * A remembered remote repository, including URLs and RefSpecs.
 * <p>
 * A remote configuration remembers one or more URLs for a frequently accessed
 * remote repository as well as zero or more fetch and push specifications
 * describing how refs should be transferred between this repository and the
 * remote repository.
 */
public class RemoteConfig {
	private const string SECTION = "remote";

	//$NON-NLS-1$
	private const string KEY_URL = "url";

	//$NON-NLS-1$
	private const string KEY_PUSHURL = "pushurl";

	//$NON-NLS-1$
	private const string KEY_FETCH = "fetch";

	//$NON-NLS-1$
	private const string KEY_PUSH = "push";

	//$NON-NLS-1$
	private const string KEY_UPLOADPACK = "uploadpack";

	//$NON-NLS-1$
	private const string KEY_RECEIVEPACK = "receivepack";

	//$NON-NLS-1$
	private const string KEY_TAGOPT = "tagopt";

	//$NON-NLS-1$
	private const string KEY_MIRROR = "mirror";

	//$NON-NLS-1$
	private const string KEY_TIMEOUT = "timeout";

	//$NON-NLS-1$
	private const bool DEFAULT_MIRROR = false;

	/* Default value for {@link #getUploadPack()} if not specified. */
	public const string DEFAULT_UPLOAD_PACK = "git-upload-pack";

	//$NON-NLS-1$
	/* Default value for {@link #getReceivePack()} if not specified. */
	public const string DEFAULT_RECEIVE_PACK = "git-receive-pack";

	//$NON-NLS-1$
	/*
	 * Parse all remote blocks in an existing configuration file, looking for
	 * remotes configuration.
	 *
	 * @param rc
	 *            the existing configuration to get the remote settings from.
	 *            The configuration must already be loaded into memory.
	 * @return all remotes configurations existing in provided repository
	 *         configuration. Returned configurations are ordered
	 *         lexicographically by names.
	 * @throws java.net.URISyntaxException
	 *             one of the URIs within the remote's configuration is invalid.
	 */
	public static List<RemoteConfig> GetAllRemoteConfigs(Config rc) {
		List<string> names = new ArrayList<string>(rc.GetSubsections(SECTION));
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

	private TagOpt tagopt;

	private bool mirror;

	private int timeout;

	/*
	 * Parse a remote block from an existing configuration file.
	 * <p>
	 * This constructor succeeds even if the requested remote is not defined
	 * within the supplied configuration file. If that occurs then there will be
	 * no URIs and no ref specifications known to the new instance.
	 *
	 * @param rc
	 *            the existing configuration to get the remote settings from.
	 *            The configuration must already be loaded into memory.
	 * @param remoteName
	 *            subsection key indicating the name of this remote.
	 * @throws java.net.URISyntaxException
	 *             one of the URIs within the remote's configuration is invalid.
	 */
	public RemoteConfig(Config rc, string remoteName) {
		name = remoteName;
		string[] vlst;
		string val;
		vlst = rc.GetStringList(SECTION, name, KEY_URL);
		UrlConfig urls = new UrlConfig(rc);
		uris = new ArrayList<URIish>(vlst.Length);
		foreach (string s in vlst) {
			uris.Add(new URIish(urls.Replace(s)));
		}
		string[] plst = rc.GetStringList(SECTION, name, KEY_PUSHURL);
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
		fetch = rc.GetRefSpecs(SECTION, name, KEY_FETCH);
		push = rc.GetRefSpecs(SECTION, name, KEY_PUSH);
		val = rc.GetString(SECTION, name, KEY_UPLOADPACK);
		if (val == null) {
			val = DEFAULT_UPLOAD_PACK;
		}
		uploadpack = val;
		val = rc.GetString(SECTION, name, KEY_RECEIVEPACK);
		if (val == null) {
			val = DEFAULT_RECEIVE_PACK;
		}
		receivepack = val;
		try {
			val = rc.GetString(SECTION, name, KEY_TAGOPT);
			tagopt = TagOpt.FromOption(val);
		}
		catch (System.ArgumentException e) {
			// C git silently ignores invalid tagopt values.
			tagopt = TagOpt.AUTO_FOLLOW;
		}
		mirror = rc.GetBoolean(SECTION, name, KEY_MIRROR, DEFAULT_MIRROR);
		timeout = rc.GetInt(SECTION, name, KEY_TIMEOUT, 0);
	}

	/*
	 * Update this remote's definition within the configuration.
	 *
	 * @param rc
	 *            the configuration file to store ourselves into.
	 */
	public virtual void Update(Config rc) {
		List<string> vlst = new ArrayList<string>();
		vlst.Clear();
		foreach (URIish u in GetURIs()) {
			vlst.Add(u.ToPrivateString());
		}
		rc.SetStringList(SECTION, GetName(), KEY_URL, vlst);
		vlst.Clear();
		foreach (URIish u in GetPushURIs()) {
			vlst.Add(u.ToPrivateString());
		}
		rc.SetStringList(SECTION, GetName(), KEY_PUSHURL, vlst);
		vlst.Clear();
		foreach (RefSpec u in GetFetchRefSpecs()) {
			vlst.Add(u.ToString());
		}
		rc.SetStringList(SECTION, GetName(), KEY_FETCH, vlst);
		vlst.Clear();
		foreach (RefSpec u in GetPushRefSpecs()) {
			vlst.Add(u.ToString());
		}
		rc.SetStringList(SECTION, GetName(), KEY_PUSH, vlst);
		Set(rc, KEY_UPLOADPACK, GetUploadPack(), DEFAULT_UPLOAD_PACK);
		Set(rc, KEY_RECEIVEPACK, GetReceivePack(), DEFAULT_RECEIVE_PACK);
		Set(rc, KEY_TAGOPT, GetTagOpt().Option(), TagOpt.AUTO_FOLLOW.Option());
		Set(rc, KEY_MIRROR, mirror, DEFAULT_MIRROR);
		Set(rc, KEY_TIMEOUT, timeout, 0);
	}

	private void Set(Config rc, string key, string currentValue, string defaultValue) {
		if (defaultValue.Equals(currentValue)) {
			Unset(rc, key);
		}
		else {
			rc.SetString(SECTION, GetName(), key, currentValue);
		}
	}

	private void Set(Config rc, string key, bool currentValue, bool defaultValue) {
		if (defaultValue == currentValue) {
			Unset(rc, key);
		}
		else {
			rc.SetBoolean(SECTION, GetName(), key, currentValue);
		}
	}

	private void Set(Config rc, string key, int currentValue, int defaultValue) {
		if (defaultValue == currentValue) {
			Unset(rc, key);
		}
		else {
			rc.SetInt(SECTION, GetName(), key, currentValue);
		}
	}

	private void Unset(Config rc, string key) {
		rc.Unset(SECTION, GetName(), key);
	}

	/*
	 * Get the local name this remote configuration is recognized as.
	 *
	 * @return name assigned by the user to this configuration block.
	 */
	public virtual string GetName() {
		return name;
	}

	/*
	 * Get all configured URIs under this remote.
	 *
	 * @return the set of URIs known to this remote.
	 */
	public virtual List<URIish> GetURIs() {
		return Collections.UnmodifiableList<URIish>(uris);
	}

	/*
	 * Add a new URI to the end of the list of URIs.
	 *
	 * @param toAdd
	 *            the new URI to add to this remote.
	 * @return true if the URI was added; false if it already exists.
	 */
	public virtual bool AddURI(URIish toAdd) {
		if (uris.Contains(toAdd)) {
			return false;
		}
		return uris.Add(toAdd);
	}

	/*
	 * Remove a URI from the list of URIs.
	 *
	 * @param toRemove
	 *            the URI to remove from this remote.
	 * @return true if the URI was added; false if it already exists.
	 */
	public virtual bool RemoveURI(URIish toRemove) {
		return uris.Remove(toRemove);
	}

	/*
	 * Get all configured push-only URIs under this remote.
	 *
	 * @return the set of URIs known to this remote.
	 */
	public virtual List<URIish> GetPushURIs() {
		return Collections.UnmodifiableList<URIish>(pushURIs);
	}

	/*
	 * Add a new push-only URI to the end of the list of URIs.
	 *
	 * @param toAdd
	 *            the new URI to add to this remote.
	 * @return true if the URI was added; false if it already exists.
	 */
	public virtual bool AddPushURI(URIish toAdd) {
		if (pushURIs.Contains(toAdd)) {
			return false;
		}
		return pushURIs.Add(toAdd);
	}

	/*
	 * Remove a push-only URI from the list of URIs.
	 *
	 * @param toRemove
	 *            the URI to remove from this remote.
	 * @return true if the URI was added; false if it already exists.
	 */
	public virtual bool RemovePushURI(URIish toRemove) {
		return pushURIs.Remove(toRemove);
	}

	/*
	 * Remembered specifications for fetching from a repository.
	 *
	 * @return set of specs used by default when fetching.
	 */
	public virtual List<RefSpec> GetFetchRefSpecs() {
		return Collections.UnmodifiableList<RefSpec>(fetch);
	}

	/*
	 * Add a new fetch RefSpec to this remote.
	 *
	 * @param s
	 *            the new specification to add.
	 * @return true if the specification was added; false if it already exists.
	 */
	public virtual bool AddFetchRefSpec(RefSpec s) {
		if (fetch.Contains(s)) {
			return false;
		}
		return fetch.Add(s);
	}

	/*
	 * Override existing fetch specifications with new ones.
	 *
	 * @param specs
	 *            list of fetch specifications to set. List is copied, it can be
	 *            modified after this call.
	 */
	public virtual void SetFetchRefSpecs(List<RefSpec> specs) {
		fetch.Clear();
		fetch.AddAll(specs);
	}

	/*
	 * Override existing push specifications with new ones.
	 *
	 * @param specs
	 *            list of push specifications to set. List is copied, it can be
	 *            modified after this call.
	 */
	public virtual void SetPushRefSpecs(List<RefSpec> specs) {
		push.Clear();
		push.AddAll(specs);
	}

	/*
	 * Remove a fetch RefSpec from this remote.
	 *
	 * @param s
	 *            the specification to remove.
	 * @return true if the specification existed and was removed.
	 */
	public virtual bool RemoveFetchRefSpec(RefSpec s) {
		return fetch.Remove(s);
	}

	/*
	 * Remembered specifications for pushing to a repository.
	 *
	 * @return set of specs used by default when pushing.
	 */
	public virtual List<RefSpec> GetPushRefSpecs() {
		return Collections.UnmodifiableList<RefSpec>(push);
	}

	/*
	 * Add a new push RefSpec to this remote.
	 *
	 * @param s
	 *            the new specification to add.
	 * @return true if the specification was added; false if it already exists.
	 */
	public virtual bool AddPushRefSpec(RefSpec s) {
		if (push.Contains(s)) {
			return false;
		}
		return push.Add(s);
	}

	/*
	 * Remove a push RefSpec from this remote.
	 *
	 * @param s
	 *            the specification to remove.
	 * @return true if the specification existed and was removed.
	 */
	public virtual bool RemovePushRefSpec(RefSpec s) {
		return push.Remove(s);
	}

	/*
	 * Override for the location of 'git-upload-pack' on the remote system.
	 * <p>
	 * This value is only useful for an SSH style connection, where Git is
	 * asking the remote system to execute a program that provides the necessary
	 * network protocol.
	 *
	 * @return location of 'git-upload-pack' on the remote system. If no
	 *         location has been configured the default of 'git-upload-pack' is
	 *         returned instead.
	 */
	public virtual string GetUploadPack() {
		return uploadpack;
	}

	/*
	 * Override for the location of 'git-receive-pack' on the remote system.
	 * <p>
	 * This value is only useful for an SSH style connection, where Git is
	 * asking the remote system to execute a program that provides the necessary
	 * network protocol.
	 *
	 * @return location of 'git-receive-pack' on the remote system. If no
	 *         location has been configured the default of 'git-receive-pack' is
	 *         returned instead.
	 */
	public virtual string GetReceivePack() {
		return receivepack;
	}

	/*
	 * Get the description of how annotated tags should be treated during fetch.
	 *
	 * @return option indicating the behavior of annotated tags in fetch.
	 */
	public virtual TagOpt GetTagOpt() {
		return tagopt;
	}

	/*
	 * Set the description of how annotated tags should be treated on fetch.
	 *
	 * @param option
	 *            method to use when handling annotated tags.
	 */
	public virtual void SetTagOpt(TagOpt option) {
		tagopt = option != null ? option : TagOpt.AUTO_FOLLOW;
	}

	/*
	 * Whether pushing to the remote automatically deletes remote refs which
	 * don't exist on the source side.
	 *
	 * @return true if pushing to the remote automatically deletes remote refs
	 *         which don't exist on the source side.
	 */
	public virtual bool IsMirror() {
		return mirror;
	}

	/*
	 * Set the mirror flag to automatically delete remote refs.
	 *
	 * @param m
	 *            true to automatically delete remote refs during push.
	 */
	public virtual void SetMirror(bool m) {
		mirror = m;
	}

	/*
	 * Get timeout (in seconds) before aborting an IO operation.
	 *
	 * @return timeout (in seconds) before aborting an IO operation.
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Set the timeout before willing to abort an IO call.
	 *
	 * @param seconds
	 *            number of seconds to wait (with no data transfer occurring)
	 *            before aborting an IO read or write operation with this
	 *            remote.  A timeout of 0 will block indefinitely.
	 */
	public virtual void SetTimeout(int seconds) {
		timeout = seconds;
	}
}
