/*
 * Copyright (C) 2010, 2022 Chris Aniszczyk <caniszczyk@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using BranchConfig = NGit.BranchConfig;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DetachedHeadException = NGit.Api.Errors.DetachedHeadException;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using InvalidRemoteException = NGit.Api.Errors.InvalidRemoteException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NotSupportedException = NGit.Errors.NotSupportedException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ProgressMonitor = NGit.ProgressMonitor;
using PushConfig = NGit.Transport.PushConfig;
using PushResult = NGit.Transport.PushResult;
using Ref = NGit.Ref;
using RefLeaseSpec = NGit.Transport.RefLeaseSpec;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;
using RemoteRefUpdate = NGit.Transport.RemoteRefUpdate;
using Repository = NGit.Repository;
using TooLargeObjectInPackException = NGit.Errors.TooLargeObjectInPackException;
using TooLargePackException = NGit.Errors.TooLargePackException;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Errors.TransportException;

/*
 * A class used to execute a {@code Push} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-push.html"
 *      >Git documentation about Push</a>
 */
public class PushCommand : TransportCommand<PushCommand, Iterable<PushResult>> {
	private string remote;

	private readonly List<RefSpec> refSpecs;

	private readonly Map<string, RefLeaseSpec> refLeaseSpecs;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	private string receivePack = RemoteConfig.DEFAULT_RECEIVE_PACK;

	private bool dryRun;

	private bool atomic;

	private bool force;

	private bool thin = Transport.DEFAULT_PUSH_THIN;

	private bool useBitmaps = Transport.DEFAULT_PUSH_USE_BITMAPS;

	private PrintStream hookOutRedirect;

	private PrintStream hookErrRedirect;

	private OutputStream @out;

	private List<string> pushOptions;

	// Legacy behavior as default. Use setPushDefault(null) to determine the
	// value from the git config.
	private PushConfig.PushDefault pushDefault = PushConfig.PushDefault.CURRENT;

	/*
	 * <p>
	 * Constructor for PushCommand.
	 * </p>
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal PushCommand(Repository repo) : base(repo) {
		refSpecs = new ArrayList<RefSpec>(3);
		refLeaseSpecs = new HashMap<string, RefLeaseSpec>();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Execute the {@code push} command with all the options and parameters
	 * collected by the setter methods of this class. Each instance of this
	 * class should only be used for one invocation of the command (means: one
	 * call to {@link #call()})
	 */
	public override Iterable<PushResult> Call() {
		CheckCallable();
		SetCallable(false);
		ArrayList<PushResult> pushResults = new ArrayList<PushResult>(3);
		try {
			Config config = repo.GetConfig();
			remote = DetermineRemote(config, remote);
			if (refSpecs.IsEmpty()) {
				RemoteConfig rc = new RemoteConfig(config, GetRemote());
				refSpecs.AddAll(rc.GetPushRefSpecs());
				if (refSpecs.IsEmpty()) {
					DetermineDefaultRefSpecs(config);
				}
			}
			if (force) {
				for (int i = 0; i < refSpecs.Size(); i++) {
					refSpecs.Set(i, refSpecs.Get(i).SetForceUpdate(true));
				}
			}
			List<Transport> transports = Transport.OpenAll(repo, remote, Transport.Operation.PUSH);
			foreach (Transport transport in transports) {
				transport.SetPushThin(thin);
				transport.SetPushAtomic(atomic);
				if (receivePack != null) {
					transport.SetOptionReceivePack(receivePack);
				}
				transport.SetDryRun(dryRun);
				transport.SetPushOptions(pushOptions);
				transport.SetPushUseBitmaps(useBitmaps);
				transport.SetHookOutputStream(hookOutRedirect);
				transport.SetHookErrorStream(hookErrRedirect);
				Configure(transport);
				Collection<RemoteRefUpdate> toPush = transport.FindRemoteRefUpdatesFor(refSpecs, refLeaseSpecs);
				try {
					PushResult result = transport.Push(monitor, toPush, @out);
					pushResults.Add(result);
				}
				catch (TooLargePackException e) {
					throw new global::NGit.Api.Errors.TooLargePackException(e.Message, e);
				}
				catch (TooLargeObjectInPackException e) {
					throw new global::NGit.Api.Errors.TooLargeObjectInPackException(e.Message, e);
				}
				catch (TransportException e) {
					throw new global::NGit.Api.Errors.TransportException(e.Message, e);
				}
				finally {
					transport.Close();
				}
			}
		}
		catch (URISyntaxException e) {
			throw new InvalidRemoteException(MessageFormat.Format(JGitText.Get().invalidRemote, remote), e);
		}
		catch (TransportException e) {
			throw new global::NGit.Api.Errors.TransportException(e.Message, e);
		}
		catch (NotSupportedException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPushCommand, e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPushCommand, e);
		}
		return pushResults;
	}

	private string DetermineRemote(Config config, string remoteName) {
		if (remoteName != null) {
			return remoteName;
		}
		Ref head = repo.ExactRef(Constants.HEAD);
		string effectiveRemote = null;
		BranchConfig branchCfg = null;
		if (head != null && head.IsSymbolic()) {
			string currentBranch = head.GetLeaf().GetName();
			branchCfg = new BranchConfig(config, Repository.ShortenRefName(currentBranch));
			effectiveRemote = branchCfg.GetPushRemote();
		}
		if (effectiveRemote == null) {
			effectiveRemote = config.GetString(ConfigConstants.CONFIG_REMOTE_SECTION, null, ConfigConstants.CONFIG_KEY_PUSH_DEFAULT);
			if (effectiveRemote == null && branchCfg != null) {
				effectiveRemote = branchCfg.GetRemote();
			}
		}
		if (effectiveRemote == null) {
			effectiveRemote = Constants.DEFAULT_REMOTE_NAME;
		}
		return effectiveRemote;
	}

	private string GetCurrentBranch() {
		Ref head = repo.ExactRef(Constants.HEAD);
		if (head != null && head.IsSymbolic()) {
			return head.GetLeaf().GetName();
		}
		throw new DetachedHeadException();
	}

	private void DetermineDefaultRefSpecs(Config config) {
		if (pushDefault == null) {
			pushDefault = config.Get<PushConfig>(new Config.SectionParserLambda<PushConfig>((a0_) => new PushConfig(a0_))).GetPushDefault();
		}
		switch (pushDefault.Ordinal()) {
		case 1 /* CURRENT */:
			refSpecs.Add(new RefSpec(GetCurrentBranch()));
			break;
		case 4 /* MATCHING */:
			refSpecs.Add(new RefSpec(":"));
			//$NON-NLS-1$
			break;
		case 0 /* NOTHING */:
			throw new InvalidRefNameException(JGitText.Get().pushDefaultNothing);
		case 3 /* SIMPLE */:
		case 2 /* UPSTREAM */:
			string currentBranch = GetCurrentBranch();
			BranchConfig branchCfg = new BranchConfig(config, Repository.ShortenRefName(currentBranch));
			string fetchRemote = branchCfg.GetRemote();
			if (fetchRemote == null) {
				fetchRemote = Constants.DEFAULT_REMOTE_NAME;
			}
			bool isTriangular = !fetchRemote.Equals(remote);
			if (isTriangular) {
				if (PushConfig.PushDefault.UPSTREAM.Equals(pushDefault)) {
					throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().pushDefaultTriangularUpstream, remote, fetchRemote));
				}
				// Strange, but consistent with C git: "simple" doesn't even
				// check whether there is a configured upstream, and if so, that
				// it is equal to the local branch name. It just becomes
				// "current".
				refSpecs.Add(new RefSpec(currentBranch));
			}
			else {
				string trackedBranch = branchCfg.GetMerge();
				if (branchCfg.IsRemoteLocal() || trackedBranch == null || !trackedBranch.StartsWithOrdinal(Constants.R_HEADS)) {
					throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().pushDefaultNoUpstream, currentBranch));
				}
				if (PushConfig.PushDefault.SIMPLE.Equals(pushDefault) && !trackedBranch.Equals(currentBranch)) {
					throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().pushDefaultSimple, currentBranch, trackedBranch));
				}
				refSpecs.Add(new RefSpec(currentBranch + ':' + trackedBranch));
			}
			break;
		default:
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().pushDefaultUnknown, pushDefault));
		}
	}

	/*
	 * The remote (uri or name) used for the push operation. If no remote is
	 * set, the default value of <code>Constants.DEFAULT_REMOTE_NAME</code> will
	 * be used.
	 *
	 * @see Constants#DEFAULT_REMOTE_NAME
	 * @param remote
	 *            the remote name
	 * @return {@code this}
	 */
	public virtual PushCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/*
	 * Get remote name
	 *
	 * @return the remote used for the remote operation
	 */
	public virtual string GetRemote() {
		return remote;
	}

	/*
	 * Sets a {@link PrintStream} a "pre-push" hook may write its stdout to. If
	 * not set, {@link System#out} will be used.
	 * <p>
	 * When pushing to several remote repositories the stream is shared for all
	 * pushes.
	 * </p>
	 *
	 * @param redirect
	 *            {@link PrintStream} to use; if {@code null},
	 *            {@link System#out} will be used
	 * @return {@code this}
	 * @since 6.4
	 */
	public virtual PushCommand SetHookOutputStream(PrintStream redirect) {
		CheckCallable();
		hookOutRedirect = redirect;
		return this;
	}

	/*
	 * Sets a {@link PrintStream} a "pre-push" hook may write its stderr to. If
	 * not set, {@link System#err} will be used.
	 * <p>
	 * When pushing to several remote repositories the stream is shared for all
	 * pushes.
	 * </p>
	 *
	 * @param redirect
	 *            {@link PrintStream} to use; if {@code null},
	 *            {@link System#err} will be used
	 * @return {@code this}
	 * @since 6.4
	 */
	public virtual PushCommand SetHookErrorStream(PrintStream redirect) {
		CheckCallable();
		hookErrRedirect = redirect;
		return this;
	}

	/*
	 * The remote executable providing receive-pack service for pack transports.
	 * If no receive-pack is set, the default value of
	 * <code>RemoteConfig.DEFAULT_RECEIVE_PACK</code> will be used.
	 *
	 * @see RemoteConfig#DEFAULT_RECEIVE_PACK
	 * @param receivePack
	 *            name of the remote executable providing the receive-pack
	 *            service
	 * @return {@code this}
	 */
	public virtual PushCommand SetReceivePack(string receivePack) {
		CheckCallable();
		this.receivePack = receivePack;
		return this;
	}

	/*
	 * Get the name of the remote executable providing the receive-pack service
	 *
	 * @return the receive-pack used for the remote operation
	 */
	public virtual string GetReceivePack() {
		return receivePack;
	}

	/*
	 * Get timeout used for push operation
	 *
	 * @return the timeout used for the push operation
	 */
	public virtual int GetTimeout() {
		return timeout;
	}

	/*
	 * Get the progress monitor
	 *
	 * @return the progress monitor for the push operation
	 */
	public virtual ProgressMonitor GetProgressMonitor() {
		return monitor;
	}

	/*
	 * The progress monitor associated with the push operation. By default, this
	 * is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return {@code this}
	 */
	public virtual PushCommand SetProgressMonitor(ProgressMonitor monitor) {
		CheckCallable();
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/*
	 * Get the <code>RefLeaseSpec</code>s.
	 *
	 * @return the <code>RefLeaseSpec</code>s
	 * @since 4.7
	 */
	public virtual List<RefLeaseSpec> GetRefLeaseSpecs() {
		return new ArrayList<RefLeaseSpec>(refLeaseSpecs.Values());
	}

	/*
	 * The ref lease specs to be used in the push operation, for a
	 * force-with-lease push operation.
	 *
	 * @param specs
	 *            a {@link org.eclipse.jgit.transport.RefLeaseSpec} object.
	 * @return {@code this}
	 * @since 4.7
	 */
	public virtual PushCommand SetRefLeaseSpecs(params RefLeaseSpec[] specs) {
		return SetRefLeaseSpecs(Arrays.AsList<RefLeaseSpec>(specs));
	}

	/*
	 * The ref lease specs to be used in the push operation, for a
	 * force-with-lease push operation.
	 *
	 * @param specs
	 *            list of {@code RefLeaseSpec}s
	 * @return {@code this}
	 * @since 4.7
	 */
	public virtual PushCommand SetRefLeaseSpecs(List<RefLeaseSpec> specs) {
		CheckCallable();
		this.refLeaseSpecs.Clear();
		foreach (RefLeaseSpec spec in specs) {
			refLeaseSpecs.Put(spec.GetRef(), spec);
		}
		return this;
	}

	/*
	 * Get {@code RefSpec}s.
	 *
	 * @return the ref specs
	 */
	public virtual List<RefSpec> GetRefSpecs() {
		return refSpecs;
	}

	/*
	 * The ref specs to be used in the push operation
	 *
	 * @param specs a {@link org.eclipse.jgit.transport.RefSpec} object.
	 * @return {@code this}
	 */
	public virtual PushCommand SetRefSpecs(params RefSpec[] specs) {
		CheckCallable();
		this.refSpecs.Clear();
		Collections.AddAll<RefSpec>(refSpecs, specs);
		return this;
	}

	/*
	 * The ref specs to be used in the push operation
	 *
	 * @param specs
	 *            list of {@link org.eclipse.jgit.transport.RefSpec}s
	 * @return {@code this}
	 */
	public virtual PushCommand SetRefSpecs(List<RefSpec> specs) {
		CheckCallable();
		this.refSpecs.Clear();
		this.refSpecs.AddAll(specs);
		return this;
	}

	/*
	 * Retrieves the {@link PushDefault} currently set.
	 *
	 * @return the {@link PushDefault}, or {@code null} if not set
	 * @since 6.1
	 */
	public virtual PushConfig.PushDefault GetPushDefault() {
		return pushDefault;
	}

	/*
	 * Sets an explicit {@link PushDefault}. The default used if this is not
	 * called is {@link PushDefault#CURRENT} for compatibility reasons with
	 * earlier JGit versions.
	 *
	 * @param pushDefault
	 *            {@link PushDefault} to set; if {@code null} the value defined
	 *            in the git config will be used.
	 *
	 * @return {@code this}
	 * @since 6.1
	 */
	public virtual PushCommand SetPushDefault(PushConfig.PushDefault pushDefault) {
		CheckCallable();
		this.pushDefault = pushDefault;
		return this;
	}

	/*
	 * Push all branches under refs/heads/*.
	 *
	 * @return {@code this}
	 */
	public virtual PushCommand SetPushAll() {
		refSpecs.Add(Transport.REFSPEC_PUSH_ALL);
		return this;
	}

	/*
	 * Push all tags under refs/tags/*.
	 *
	 * @return {@code this}
	 */
	public virtual PushCommand SetPushTags() {
		refSpecs.Add(Transport.REFSPEC_TAGS);
		return this;
	}

	/*
	 * Add a reference to push.
	 *
	 * @param ref
	 *            the source reference. The remote name will match.
	 * @return {@code this}.
	 */
	public virtual PushCommand Add(Ref @ref) {
		refSpecs.Add(new RefSpec(@ref.GetLeaf().GetName()));
		return this;
	}

	/*
	 * Add a reference to push.
	 *
	 * @param nameOrSpec
	 *            any reference name, or a reference specification.
	 * @return {@code this}.
	 * @throws JGitInternalException
	 *             the reference name cannot be resolved.
	 */
	public virtual PushCommand Add(string nameOrSpec) {
		if (0 <= nameOrSpec.IndexOfOrdinal(':')) {
			refSpecs.Add(new RefSpec(nameOrSpec));
		}
		else {
			Ref src;
			try {
				src = repo.FindRef(nameOrSpec);
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfPushCommand, e);
			}
			if (src != null) {
				Add(src);
			}
		}
		return this;
	}

	/*
	 * Whether to run the push operation as a dry run
	 *
	 * @return the dry run preference for the push operation
	 */
	public virtual bool IsDryRun() {
		return dryRun;
	}

	/*
	 * Sets whether the push operation should be a dry run
	 *
	 * @param dryRun a boolean.
	 * @return {@code this}
	 */
	public virtual PushCommand SetDryRun(bool dryRun) {
		CheckCallable();
		this.dryRun = dryRun;
		return this;
	}

	/*
	 * Get the thin-pack preference
	 *
	 * @return the thin-pack preference for push operation
	 */
	public virtual bool IsThin() {
		return thin;
	}

	/*
	 * Set the thin-pack preference for push operation.
	 *
	 * Default setting is Transport.DEFAULT_PUSH_THIN
	 *
	 * @param thinPack
	 *            the thin-pack preference value
	 * @return {@code this}
	 */
	public virtual PushCommand SetThin(bool thinPack) {
		CheckCallable();
		this.thin = thinPack;
		return this;
	}

	/*
	 * Whether to use bitmaps for push.
	 *
	 * @return true if push use bitmaps.
	 * @since 6.4
	 */
	public virtual bool IsUseBitmaps() {
		return useBitmaps;
	}

	/*
	 * Set whether to use bitmaps for push.
	 *
	 * Default setting is {@value Transport#DEFAULT_PUSH_USE_BITMAPS}
	 *
	 * @param useBitmaps
	 *            false to disable use of bitmaps for push, true otherwise.
	 * @return {@code this}
	 * @since 6.4
	 */
	public virtual PushCommand SetUseBitmaps(bool useBitmaps) {
		CheckCallable();
		this.useBitmaps = useBitmaps;
		return this;
	}

	/*
	 * Whether this push should be executed atomically (all references updated,
	 * or none)
	 *
	 * @return true if all-or-nothing behavior is requested.
	 * @since 4.2
	 */
	public virtual bool IsAtomic() {
		return atomic;
	}

	/*
	 * Requests atomic push (all references updated, or no updates).
	 *
	 * Default setting is false.
	 *
	 * @param atomic
	 *            whether to run the push atomically
	 * @return {@code this}
	 * @since 4.2
	 */
	public virtual PushCommand SetAtomic(bool atomic) {
		CheckCallable();
		this.atomic = atomic;
		return this;
	}

	/*
	 * Whether to push forcefully
	 *
	 * @return the force preference for push operation
	 */
	public virtual bool IsForce() {
		return force;
	}

	/*
	 * Sets the force preference for push operation.
	 *
	 * @param force
	 *            whether to push forcefully
	 * @return {@code this}
	 */
	public virtual PushCommand SetForce(bool force) {
		CheckCallable();
		this.force = force;
		return this;
	}

	/*
	 * Sets the output stream to write sideband messages to
	 *
	 * @param out
	 *            an {@link java.io.OutputStream}
	 * @return {@code this}
	 * @since 3.0
	 */
	public virtual PushCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/*
	 * Get push options
	 *
	 * @return the option strings associated with the push operation
	 * @since 4.5
	 */
	public virtual List<string> GetPushOptions() {
		return pushOptions;
	}

	/*
	 * Set the option strings associated with the push operation.
	 *
	 * @param pushOptions
	 *            a {@link java.util.List} of push option strings
	 * @return {@code this}
	 * @since 4.5
	 */
	public virtual PushCommand SetPushOptions(List<string> pushOptions) {
		this.pushOptions = pushOptions;
		return this;
	}
}
