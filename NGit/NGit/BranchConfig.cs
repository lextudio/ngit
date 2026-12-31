/*
 * Copyright (C) 2011, Robin Stocker <robin@nibor.org>
 * Copyright (C) 2012, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;

/// <summary>Branch section of a Git configuration file.</summary>
public class BranchConfig {
	/// <summary>Config values for branch.[name].rebase (and pull.rebase).</summary>
	public class BranchRebaseMode : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>Value for rebasing</summary>
		[Sharpen.JavaName("REBASE")] public static readonly BranchRebaseMode Rebase = (BranchRebaseMode)new BranchRebaseMode("true").Init("REBASE", 0);

		internal sealed class BranchRebaseMode_1 : BranchConfig.BranchRebaseMode {
			internal BranchRebaseMode_1(string base0_) : base(base0_) {
			}

			//$NON-NLS-1$
			public override bool MatchConfigValue(string s) {
				return base.MatchConfigValue(s) || "preserve".Equals(s);
				//$NON-NLS-1$
			}
		}

		//$NON-NLS-1$
		/// <summary>Value for rebasing preserving local merge commits</summary>
		[Sharpen.JavaName("MERGES")] public static readonly BranchRebaseMode Merges = (BranchRebaseMode)new BranchRebaseMode_1("merges").Init("MERGES", 1);

		/// <summary>Value for rebasing interactively</summary>
		[Sharpen.JavaName("INTERACTIVE")] public static readonly BranchRebaseMode Interactive = (BranchRebaseMode)new BranchRebaseMode("interactive").Init("INTERACTIVE", 2);

		//$NON-NLS-1$
		/// <summary>Value for not rebasing at all but merging</summary>
		[Sharpen.JavaName("NONE")] public static readonly BranchRebaseMode None = (BranchRebaseMode)new BranchRebaseMode("false").Init("NONE", 3);

		private static readonly BranchRebaseMode[] values_ = { Rebase, Merges, Interactive, None };

		public static BranchRebaseMode[] Values() {
			return (BranchRebaseMode[])values_.Clone();
		}

		public static BranchRebaseMode ValueOf(string name) {
			return (BranchRebaseMode)Sharpen.Enum.ValueOf(typeof(BranchRebaseMode), name);
		}

		//$NON-NLS-1$
		internal readonly string configValue;

		internal BranchRebaseMode(string configValue) {
			this.configValue = configValue;
		}

		public virtual string ToConfigValue() {
			return configValue;
		}

		public virtual bool MatchConfigValue(string s) {
			return configValue.Equals(s);
		}
	}

	/// <summary>The value that means "local repository" for <see cref="BranchConfig.Remote"/>:</summary>
	[Sharpen.JavaName("LOCAL_REPOSITORY")] public const string LocalRepository = ".";

	//$NON-NLS-1$
	private readonly Config config;

	private readonly string branchName;

	/// <summary>
	/// Create a new branch config, which will read configuration from config
	/// about specified branch.
	/// </summary>
	/// <param name="config">the config to read from</param>
	/// <param name="branchName">the short branch name of the section to read</param>
	public BranchConfig(Config config, string branchName) {
		this.config = config;
		this.branchName = branchName;
	}

	/// <summary>Get the full tracking branch name</summary>
	/// <value>
	/// the full tracking branch name or <c>null</c> if it could
	///         not be determined
	/// </value>
	public virtual string TrackingBranch {
		get {
			string remote = RemoteOrDefault;
			string mergeRef = Merge;
			if (remote == null || mergeRef == null) {
				return null;
			}
			if (IsRemoteLocal) {
				return mergeRef;
			}
			return FindRemoteTrackingBranch(remote, mergeRef);
		}
	}

	/// <summary>Get the full remote-tracking branch name</summary>
	/// <value>
	/// the full remote-tracking branch name or <c>null</c> if it could
	///         not be determined. If you also want local tracked branches use
	///         <see cref="BranchConfig.TrackingBranch"/> instead.
	/// </value>
	public virtual string RemoteTrackingBranch {
		get {
			string remote = RemoteOrDefault;
			string mergeRef = Merge;
			if (remote == null || mergeRef == null) {
				return null;
			}
			return FindRemoteTrackingBranch(remote, mergeRef);
		}
	}

	/// <summary>
	/// Whether the "remote" setting points to the local repository (with
	/// <c>#LOCAL_REPOSITORY</c>)
	/// </summary>
	/// <value>
	/// <c>true</c> if the "remote" setting points to the local
	///         repository (with <c>#LOCAL_REPOSITORY</c>), false otherwise
	/// </value>
	public virtual bool IsRemoteLocal => LocalRepository.Equals(Remote);

	/// <summary>Get the remote this branch is configured to fetch from/push to</summary>
	/// <value>
	/// the remote this branch is configured to fetch from/push to, or
	///         <c>null</c> if not defined
	/// </value>
	public virtual string Remote => config.GetString(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyRemote);

	/// <summary>Get the remote this branch is configured to push to.</summary>
	/// <value>
	/// the remote this branch is configured to push to, or <c>null</c>
	///         if not defined
	/// </value>
	public virtual string PushRemote => config.GetString(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyPushRemote);

	/// <summary>Get the name of the upstream branch as it is called on the remote</summary>
	/// <value>
	/// the name of the upstream branch as it is called on the remote, or
	///         <c>null</c> if not defined
	/// </value>
	public virtual string Merge => config.GetString(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyMerge);

	/// <summary>Whether the branch is configured to be rebased</summary>
	/// <value><c>true</c> if the branch is configured to be rebased</value>
	public virtual bool IsRebase => RebaseMode != BranchConfig.BranchRebaseMode.None;

	/// <summary>Retrieves the config value of branch.[name].rebase.</summary>
	/// <value>the <see cref="BranchConfig.BranchRebaseMode"/></value>
	public virtual BranchConfig.BranchRebaseMode RebaseMode => config.GetEnum<BranchConfig.BranchRebaseMode>(ConfigConstants.ConfigBranchSection, branchName, ConfigConstants.ConfigKeyRebase, BranchConfig.BranchRebaseMode.None);

	/// <summary>Finds the tracked remote tracking branch</summary>
	/// <param name="remote">Remote name</param>
	/// <param name="mergeRef">
	/// merge Ref of the local branch tracking the remote tracking
	///            branch
	/// </param>
	/// <returns>full remote tracking branch name or null</returns>
	private string FindRemoteTrackingBranch(string remote, string mergeRef) {
		RemoteConfig remoteConfig;
		try {
			remoteConfig = new RemoteConfig(config, remote);
		}
		catch (URISyntaxException e) {
			return null;
		}
		foreach (RefSpec refSpec in remoteConfig.FetchRefSpecs) {
			if (refSpec.MatchSource(mergeRef)) {
				RefSpec expanded = refSpec.ExpandFromSource(mergeRef);
				return expanded.Destination;
			}
		}
		return null;
	}

	private string RemoteOrDefault {
		get {
			string remote = Remote;
			if (remote == null) {
				return Constants.DefaultRemoteName;
			}
			return remote;
		}
	}
}
