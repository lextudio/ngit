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
using PushConfig = NGit.Transport.PushConfig;
using PushResult = NGit.Transport.PushResult;
using Ref = NGit.Ref;
using RefLeaseSpec = NGit.Transport.RefLeaseSpec;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;
using RemoteRefUpdate = NGit.Transport.RemoteRefUpdate;
using TooLargeObjectInPackException = NGit.Errors.TooLargeObjectInPackException;
using TooLargePackException = NGit.Errors.TooLargePackException;
using Transport = NGit.Transport.Transport;
using TransportException = NGit.Errors.TransportException;

/// <summary>
/// A class used to execute a <c>Push</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command.
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-push.html"/>
public class PushCommand : TransportCommand<PushCommand, Iterable<PushResult>> {
	private string remote;

	private readonly List<RefSpec> refSpecs;

	private readonly Map<string, RefLeaseSpec> refLeaseSpecs;

	private global::NGit.ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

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

	/// <summary>Constructor for PushCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal PushCommand(global::NGit.Repository repo) : base(repo) {
		refSpecs = new ArrayList<RefSpec>(3);
		refLeaseSpecs = new HashMap<string, RefLeaseSpec>();
	}

	/// <summary>
	/// Execute the <c>push</c> command with all the options and parameters
	/// collected by the setter methods of this class. Each instance of this
	/// class should only be used for one invocation of the command (means: one
	/// call to <c>call()</c>)
	/// </summary>
	public override Iterable<PushResult> Call() {
		CheckCallable();
		SetCallable(false);
		ArrayList<PushResult> pushResults = new ArrayList<PushResult>(3);
		try {
			Config config = repo.GetConfig();
			remote = DetermineRemote(config, remote);
			if (refSpecs.IsEmpty()) {
				RemoteConfig rc = new RemoteConfig(config, Remote);
				refSpecs.AddAll(rc.PushRefSpecs);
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
				transport.IsPushThin = thin;
				transport.IsPushAtomic = atomic;
				if (receivePack != null) {
					transport.OptionReceivePack = receivePack;
				}
				transport.IsDryRun = dryRun;
				transport.PushOptions = pushOptions;
				transport.IsPushUseBitmaps = useBitmaps;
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
		if (head != null && head.IsSymbolic) {
			string currentBranch = head.Leaf.Name;
			branchCfg = new BranchConfig(config, global::NGit.Repository.ShortenRefName(currentBranch));
			effectiveRemote = branchCfg.PushRemote;
		}
		if (effectiveRemote == null) {
			effectiveRemote = config.GetString(ConfigConstants.CONFIG_REMOTE_SECTION, null, ConfigConstants.CONFIG_KEY_PUSH_DEFAULT);
			if (effectiveRemote == null && branchCfg != null) {
				effectiveRemote = branchCfg.Remote;
			}
		}
		if (effectiveRemote == null) {
			effectiveRemote = Constants.DEFAULT_REMOTE_NAME;
		}
		return effectiveRemote;
	}

	private string CurrentBranch {
		get {
			Ref head = repo.ExactRef(Constants.HEAD);
			if (head != null && head.IsSymbolic) {
				return head.Leaf.Name;
			}
			throw new DetachedHeadException();
		}
	}

	private void DetermineDefaultRefSpecs(Config config) {
		if (pushDefault == null) {
			pushDefault = config.Get<PushConfig>(new Config.SectionParserLambda<PushConfig>((a0_) => new PushConfig(a0_))).GetPushDefault();
		}
		switch (pushDefault.Ordinal()) {
		case 1 /* CURRENT */:
			refSpecs.Add(new RefSpec(CurrentBranch));
			break;
		case 4 /* MATCHING */:
			refSpecs.Add(new RefSpec(":"));
			//$NON-NLS-1$
			break;
		case 0 /* NOTHING */:
			throw new InvalidRefNameException(JGitText.Get().pushDefaultNothing);
		case 3 /* SIMPLE */:
		case 2 /* UPSTREAM */:
			string currentBranch = CurrentBranch;
			BranchConfig branchCfg = new BranchConfig(config, global::NGit.Repository.ShortenRefName(currentBranch));
			string fetchRemote = branchCfg.Remote;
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
				string trackedBranch = branchCfg.Merge;
				if (branchCfg.IsRemoteLocal || trackedBranch == null || !trackedBranch.StartsWithOrdinal(Constants.R_HEADS)) {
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

	/// <summary>
	/// The remote (uri or name) used for the push operation. If no remote is
	/// set, the default value of <c>Constants.DEFAULT_REMOTE_NAME</c> will
	/// be used.
	/// </summary>
	/// <seealso cref="Constants.DEFAULT_REMOTE_NAME"/>
	/// <param name="remote">the remote name</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetRemote(string remote) {
		CheckCallable();
		this.remote = remote;
		return this;
	}

	/// <summary>Get remote name</summary>
	/// <value>the remote used for the remote operation</value>
	public virtual string Remote => remote;

	/// <summary>
	/// Sets a <c>PrintStream</c> a "pre-push" hook may write its stdout to. If
	/// not set, <c>System.out</c> will be used.
	/// </summary>
	/// <param name="redirect">
	/// <c>PrintStream</c> to use; if <c>null</c>,
	///            <c>System.out</c> will be used
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// When pushing to several remote repositories the stream is shared for all
	/// pushes.
	/// </remarks>
	public virtual PushCommand SetHookOutputStream(PrintStream redirect) {
		CheckCallable();
		hookOutRedirect = redirect;
		return this;
	}

	/// <summary>
	/// Sets a <c>PrintStream</c> a "pre-push" hook may write its stderr to. If
	/// not set, <c>System.err</c> will be used.
	/// </summary>
	/// <param name="redirect">
	/// <c>PrintStream</c> to use; if <c>null</c>,
	///            <c>System.err</c> will be used
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// When pushing to several remote repositories the stream is shared for all
	/// pushes.
	/// </remarks>
	public virtual PushCommand SetHookErrorStream(PrintStream redirect) {
		CheckCallable();
		hookErrRedirect = redirect;
		return this;
	}

	/// <summary>
	/// The remote executable providing receive-pack service for pack transports.
	/// If no receive-pack is set, the default value of
	/// <c>RemoteConfig.DEFAULT_RECEIVE_PACK</c> will be used.
	/// </summary>
	/// <seealso cref="RemoteConfig.DEFAULT_RECEIVE_PACK"/>
	/// <param name="receivePack">
	/// name of the remote executable providing the receive-pack
	///            service
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetReceivePack(string receivePack) {
		CheckCallable();
		this.receivePack = receivePack;
		return this;
	}

	/// <summary>Get the name of the remote executable providing the receive-pack service</summary>
	/// <value>the receive-pack used for the remote operation</value>
	public virtual string ReceivePack => receivePack;

	/// <summary>Get timeout used for push operation</summary>
	/// <value>the timeout used for the push operation</value>
	public virtual int Timeout => timeout;

	/// <summary>Get the progress monitor</summary>
	/// <value>the progress monitor for the push operation</value>
	public virtual global::NGit.ProgressMonitor ProgressMonitor => monitor;

	/// <summary>
	/// The progress monitor associated with the push operation. By default, this
	/// is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="global::NGit.ProgressMonitor"/></param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetProgressMonitor(global::NGit.ProgressMonitor monitor) {
		CheckCallable();
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}

	/// <summary>Get the <c>RefLeaseSpec</c>s.</summary>
	/// <value>the <c>RefLeaseSpec</c>s</value>
	public virtual List<RefLeaseSpec> RefLeaseSpecs => new ArrayList<RefLeaseSpec>(refLeaseSpecs.Values());

	/// <summary>
	/// The ref lease specs to be used in the push operation, for a
	/// force-with-lease push operation.
	/// </summary>
	/// <param name="specs">a <see cref="RefLeaseSpec"/> object.</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetRefLeaseSpecs(params RefLeaseSpec[] specs) {
		return SetRefLeaseSpecs(Arrays.AsList<RefLeaseSpec>(specs));
	}

	/// <summary>
	/// The ref lease specs to be used in the push operation, for a
	/// force-with-lease push operation.
	/// </summary>
	/// <param name="specs">list of <c>RefLeaseSpec</c>s</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetRefLeaseSpecs(List<RefLeaseSpec> specs) {
		CheckCallable();
		this.refLeaseSpecs.Clear();
		foreach (RefLeaseSpec spec in specs) {
			refLeaseSpecs.Put(spec.Ref, spec);
		}
		return this;
	}

	/// <summary>Get <c>RefSpec</c>s.</summary>
	/// <value>the ref specs</value>
	public virtual List<RefSpec> RefSpecs => refSpecs;

	/// <summary>The ref specs to be used in the push operation</summary>
	/// <param name="specs">a <see cref="RefSpec"/> object.</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetRefSpecs(params RefSpec[] specs) {
		CheckCallable();
		this.refSpecs.Clear();
		Collections.AddAll<RefSpec>(refSpecs, specs);
		return this;
	}

	/// <summary>The ref specs to be used in the push operation</summary>
	/// <param name="specs">list of <see cref="RefSpec"/>s</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetRefSpecs(List<RefSpec> specs) {
		CheckCallable();
		this.refSpecs.Clear();
		this.refSpecs.AddAll(specs);
		return this;
	}

	/// <summary>Retrieves the <see cref="PushConfig.PushDefault"/> currently set.</summary>
	/// <value>the <see cref="PushConfig.PushDefault"/>, or <c>null</c> if not set</value>
	public virtual PushConfig.PushDefault PushDefault => pushDefault;

	/// <summary>
	/// Sets an explicit <see cref="PushConfig.PushDefault"/>. The default used if this is not
	/// called is <see cref="PushConfig.PushDefault.CURRENT"/> for compatibility reasons with
	/// earlier JGit versions.
	/// </summary>
	/// <param name="pushDefault">
	/// <see cref="PushConfig.PushDefault"/> to set; if <c>null</c> the value defined
	///            in the git config will be used.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetPushDefault(PushConfig.PushDefault pushDefault) {
		CheckCallable();
		this.pushDefault = pushDefault;
		return this;
	}

	/// <summary>Push all branches under refs/heads/*.</summary>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetPushAll() {
		refSpecs.Add(Transport.REFSPEC_PUSH_ALL);
		return this;
	}

	/// <summary>Push all tags under refs/tags/*.</summary>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetPushTags() {
		refSpecs.Add(Transport.REFSPEC_TAGS);
		return this;
	}

	/// <summary>Add a reference to push.</summary>
	/// <param name="ref">the source reference. The remote name will match.</param>
	/// <returns><c>this</c>.</returns>
	public virtual PushCommand Add(Ref @ref) {
		refSpecs.Add(new RefSpec(@ref.Leaf.Name));
		return this;
	}

	/// <summary>Add a reference to push.</summary>
	/// <param name="nameOrSpec">any reference name, or a reference specification.</param>
	/// <returns><c>this</c>.</returns>
	/// <exception cref="JGitInternalException">the reference name cannot be resolved.</exception>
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

	/// <summary>Whether to run the push operation as a dry run</summary>
	/// <value>the dry run preference for the push operation</value>
	public virtual bool IsDryRun => dryRun;

	/// <summary>Sets whether the push operation should be a dry run</summary>
	/// <param name="dryRun">a boolean.</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetDryRun(bool dryRun) {
		CheckCallable();
		this.dryRun = dryRun;
		return this;
	}

	/// <summary>Get the thin-pack preference</summary>
	/// <value>the thin-pack preference for push operation</value>
	public virtual bool IsThin => thin;

	/// <summary>
	/// Set the thin-pack preference for push operation.
	///
	/// Default setting is Transport.DEFAULT_PUSH_THIN
	/// </summary>
	/// <param name="thinPack">the thin-pack preference value</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetThin(bool thinPack) {
		CheckCallable();
		this.thin = thinPack;
		return this;
	}

	/// <summary>Whether to use bitmaps for push.</summary>
	/// <value>true if push use bitmaps.</value>
	public virtual bool IsUseBitmaps => useBitmaps;

	/// <summary>
	/// Set whether to use bitmaps for push.
	///
	/// Default setting is <c>Transport#DEFAULT_PUSH_USE_BITMAPS</c>
	/// </summary>
	/// <param name="useBitmaps">false to disable use of bitmaps for push, true otherwise.</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetUseBitmaps(bool useBitmaps) {
		CheckCallable();
		this.useBitmaps = useBitmaps;
		return this;
	}

	/// <summary>
	/// Whether this push should be executed atomically (all references updated,
	/// or none)
	/// </summary>
	/// <value>true if all-or-nothing behavior is requested.</value>
	public virtual bool IsAtomic => atomic;

	/// <summary>
	/// Requests atomic push (all references updated, or no updates).
	///
	/// Default setting is false.
	/// </summary>
	/// <param name="atomic">whether to run the push atomically</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetAtomic(bool atomic) {
		CheckCallable();
		this.atomic = atomic;
		return this;
	}

	/// <summary>Whether to push forcefully</summary>
	/// <value>the force preference for push operation</value>
	public virtual bool IsForce => force;

	/// <summary>Sets the force preference for push operation.</summary>
	/// <param name="force">whether to push forcefully</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetForce(bool force) {
		CheckCallable();
		this.force = force;
		return this;
	}

	/// <summary>Sets the output stream to write sideband messages to</summary>
	/// <param name="out">an <c>java.io.OutputStream</c></param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/// <summary>Get push options</summary>
	/// <value>the option strings associated with the push operation</value>
	public virtual List<string> PushOptions => pushOptions;

	/// <summary>Set the option strings associated with the push operation.</summary>
	/// <param name="pushOptions">a <c>java.util.List</c> of push option strings</param>
	/// <returns><c>this</c></returns>
	public virtual PushCommand SetPushOptions(List<string> pushOptions) {
		this.pushOptions = pushOptions;
		return this;
	}
}
