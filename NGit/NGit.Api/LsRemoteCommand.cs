/*
 * Copyright (C) 2011, 2022 Christoph Brill <egore911@egore911.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IFetchConnection = NGit.Transport.IFetchConnection;
using IRef = NGit.IRef;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using RefSpec = NGit.Transport.RefSpec;
using SystemReader = NGit.Util.SystemReader;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Api.Errors.TransportException;
using URIish = NGit.Transport.URIish;
using UrlConfig = NGit.Transport.UrlConfig;

/// <summary>The ls-remote command</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-ls-remote.html"/>
public class LsRemoteCommand : TransportCommand<LsRemoteCommand, Collection<IRef>> {
	private string remote = Constants.DefaultRemoteName;

	private bool heads;

	private bool tags;

	private string uploadPack;

	/// <summary>Constructor for LsRemoteCommand</summary>
	/// <param name="repo">
	/// local repository or null for operation without local
	///            repository
	/// </param>
	public LsRemoteCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>
	/// The remote (uri or name) used for the fetch operation. If no remote is
	/// set, the default value of <c>Constants.DEFAULT_REMOTE_NAME</c> will
	/// be used.
	/// </summary>
	/// <seealso cref="Constants.DefaultRemoteName"/>
	/// <param name="remote">a <c>java.lang.String</c> object.</param>
	/// <returns><c>this</c></returns>
	public virtual LsRemoteCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/// <summary>Include refs/heads in references results</summary>
	/// <param name="heads">whether to include refs/heads</param>
	/// <returns><c>this</c></returns>
	public virtual LsRemoteCommand SetHeads(bool heads) {
		this.heads = heads;
		return this;
	}

	/// <summary>Include refs/tags in references results</summary>
	/// <param name="tags">whether to include tags</param>
	/// <returns><c>this</c></returns>
	public virtual LsRemoteCommand SetTags(bool tags) {
		this.tags = tags;
		return this;
	}

	/// <summary>The full path of git-upload-pack on the remote host</summary>
	/// <param name="uploadPack">
	/// the full path of executable providing the git-upload-pack
	///            service on remote host
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual LsRemoteCommand SetUploadPack(string uploadPack) {
		this.uploadPack = uploadPack;
		return this;
	}

	/// <summary>
	/// Execute the <c>LsRemote</c> command with all the options and parameters
	/// collected by the setter methods (e.g. <see cref="LsRemoteCommand.SetHeads"/>) of this
	/// class. Each instance of this class should only be used for one invocation
	/// of the command. Don't call this method twice on an instance.
	/// </summary>
	public override Collection<IRef> Call() {
		return Execute().Values();
	}

	/// <summary>Same as <c>call()</c>, but return Map instead of Collection.</summary>
	/// <returns>a map from names to references in the remote repository</returns>
	/// <exception cref="GitAPIException">or subclass thereof when an error occurs</exception>
	/// <exception cref="InvalidRemoteException">when called with an invalid remote uri</exception>
	/// <exception cref="TransportException">for errors that occurs during transport</exception>
	public virtual Map<string, IRef> CallAsMap() {
		return Collections.UnmodifiableMap<string, IRef>(Execute());
	}

	private Map<string, IRef> Execute() {
		CheckCallable();
		try {
			using (Transport transport = repo != null ? Transport.Open(repo, remote) : Transport.Open(new URIish(Translate(remote))))
			{
				transport.OptionUploadPack = uploadPack;
				Configure(transport);
				Collection<RefSpec> refSpecs = new ArrayList<RefSpec>(1);
				if (tags) {
					refSpecs.Add(new RefSpec("refs/tags/*:refs/remotes/origin/tags/*"));
				}
				//$NON-NLS-1$
				if (heads) {
					refSpecs.Add(new RefSpec("refs/heads/*:refs/remotes/origin/*"));
				}
				//$NON-NLS-1$
				Collection<IRef> refs;
				Map<string, IRef> refmap = new HashMap<string, IRef>();
				using (IFetchConnection fc = transport.OpenFetch(refSpecs))
				{
					refs = fc.Refs;
					if (refSpecs.IsEmpty()) {
						foreach (IRef r in refs) {
							refmap.Put(r.Name, r);
						}
					}
					else {
						foreach (IRef r in refs) {
							foreach (RefSpec rs in refSpecs) {
								if (rs.MatchSource(r)) {
									refmap.Put(r.Name, r);
									break;
								}
							}
						}
					}
					return refmap;
				}
			}
		}
		catch (URISyntaxException e) {
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidRemote, remote), e);
		}
		catch (NotSupportedException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfLsRemoteCommand, e);
		}
		catch (System.IO.IOException e) {
			throw new TransportException(e.Message, e);
		}
		catch (ConfigInvalidException e) {
			throw new TransportException(e.Message, e);
		}
	}

	private string Translate(string uri) {
		UrlConfig urls = new UrlConfig(SystemReader.GetInstance().UserConfig);
		return urls.Replace(uri);
	}
}
