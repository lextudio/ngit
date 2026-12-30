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
using FetchConnection = NGit.Transport.FetchConnection;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using Ref = NGit.Ref;
using RefSpec = NGit.Transport.RefSpec;
using Repository = NGit.Repository;
using SystemReader = NGit.Util.SystemReader;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Api.Errors.TransportException;
using URIish = NGit.Transport.URIish;
using UrlConfig = NGit.Transport.UrlConfig;

/*
 * The ls-remote command
 *
 * @see <a
 *      href="http://www.kernel.org/pub/software/scm/git/docs/git-ls-remote.html"
 *      >Git documentation about ls-remote</a>
 */
public class LsRemoteCommand : TransportCommand<LsRemoteCommand, Collection<Ref>> {
	private string remote = Constants.DEFAULT_REMOTE_NAME;

	private bool heads;

	private bool tags;

	private string uploadPack;

	/*
	 * Constructor for LsRemoteCommand
	 *
	 * @param repo
	 *            local repository or null for operation without local
	 *            repository
	 */
	public LsRemoteCommand(Repository repo) : base(repo) {
	}

	/*
	 * The remote (uri or name) used for the fetch operation. If no remote is
	 * set, the default value of <code>Constants.DEFAULT_REMOTE_NAME</code> will
	 * be used.
	 *
	 * @see Constants#DEFAULT_REMOTE_NAME
	 * @param remote
	 *            a {@link java.lang.String} object.
	 * @return {@code this}
	 */
	public virtual LsRemoteCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/*
	 * Include refs/heads in references results
	 *
	 * @param heads
	 *            whether to include refs/heads
	 * @return {@code this}
	 */
	public virtual LsRemoteCommand SetHeads(bool heads) {
		this.heads = heads;
		return this;
	}

	/*
	 * Include refs/tags in references results
	 *
	 * @param tags
	 *            whether to include tags
	 * @return {@code this}
	 */
	public virtual LsRemoteCommand SetTags(bool tags) {
		this.tags = tags;
		return this;
	}

	/*
	 * The full path of git-upload-pack on the remote host
	 *
	 * @param uploadPack
	 *            the full path of executable providing the git-upload-pack
	 *            service on remote host
	 * @return {@code this}
	 */
	public virtual LsRemoteCommand SetUploadPack(string uploadPack) {
		this.uploadPack = uploadPack;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Execute the {@code LsRemote} command with all the options and parameters
	 * collected by the setter methods (e.g. {@link #setHeads(boolean)}) of this
	 * class. Each instance of this class should only be used for one invocation
	 * of the command. Don't call this method twice on an instance.
	 */
	public override Collection<Ref> Call() {
		return Execute().Values();
	}

	/*
	 * Same as {@link #call()}, but return Map instead of Collection.
	 *
	 * @return a map from names to references in the remote repository
	 * @throws org.eclipse.jgit.api.errors.GitAPIException
	 *             or subclass thereof when an error occurs
	 * @throws org.eclipse.jgit.api.errors.InvalidRemoteException
	 *             when called with an invalid remote uri
	 * @throws org.eclipse.jgit.api.errors.TransportException
	 *             for errors that occurs during transport
	 * @since 3.5
	 */
	public virtual Map<string, Ref> CallAsMap() {
		return Collections.UnmodifiableMap<string, Ref>(Execute());
	}

	private Map<string, Ref> Execute() {
		CheckCallable();
		try {
			using (Transport transport = repo != null ? Transport.Open(repo, remote) : Transport.Open(new URIish(Translate(remote))))
			{
				transport.SetOptionUploadPack(uploadPack);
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
				Collection<Ref> refs;
				Map<string, Ref> refmap = new HashMap<string, Ref>();
				using (FetchConnection fc = transport.OpenFetch(refSpecs))
				{
					refs = fc.GetRefs();
					if (refSpecs.IsEmpty()) {
						foreach (Ref r in refs) {
							refmap.Put(r.GetName(), r);
						}
					}
					else {
						foreach (Ref r in refs) {
							foreach (RefSpec rs in refSpecs) {
								if (rs.MatchSource(r)) {
									refmap.Put(r.GetName(), r);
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
		UrlConfig urls = new UrlConfig(SystemReader.GetInstance().GetUserConfig());
		return urls.Replace(uri);
	}
}
