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

/*
 * Branch section of a Git configuration file.
 */
public class BranchConfig {
	/*
	 * Config values for branch.[name].rebase (and pull.rebase).
	 *
	 * @since 4.5
	 */
	public class BranchRebaseMode : Sharpen.Enum, Config.ConfigEnum {
		/* Value for rebasing */
		public static readonly BranchRebaseMode REBASE = (BranchRebaseMode)new BranchRebaseMode("true").Init("REBASE", 0);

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
		/*
		 * Value for rebasing preserving local merge commits
		 *
		 * @since 6.5 used instead of deprecated "preserve" option
		 */
		public static readonly BranchRebaseMode MERGES = (BranchRebaseMode)new BranchRebaseMode_1("merges").Init("MERGES", 1);

		/* Value for rebasing interactively */
		public static readonly BranchRebaseMode INTERACTIVE = (BranchRebaseMode)new BranchRebaseMode("interactive").Init("INTERACTIVE", 2);

		//$NON-NLS-1$
		/* Value for not rebasing at all but merging */
		public static readonly BranchRebaseMode NONE = (BranchRebaseMode)new BranchRebaseMode("false").Init("NONE", 3);

		private static readonly BranchRebaseMode[] values_ = { REBASE, MERGES, INTERACTIVE, NONE };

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

	/*
	 * The value that means "local repository" for {@link #getRemote()}:
	 * {@value}
	 *
	 * @since 3.5
	 */
	public const string LOCAL_REPOSITORY = ".";

	//$NON-NLS-1$
	private readonly Config config;

	private readonly string branchName;

	/*
	 * Create a new branch config, which will read configuration from config
	 * about specified branch.
	 *
	 * @param config
	 *            the config to read from
	 * @param branchName
	 *            the short branch name of the section to read
	 */
	public BranchConfig(Config config, string branchName) {
		this.config = config;
		this.branchName = branchName;
	}

	/*
	 * Get the full tracking branch name
	 *
	 * @return the full tracking branch name or <code>null</code> if it could
	 *         not be determined
	 */
	public virtual string GetTrackingBranch() {
		string remote = GetRemoteOrDefault();
		string mergeRef = GetMerge();
		if (remote == null || mergeRef == null) {
			return null;
		}
		if (IsRemoteLocal()) {
			return mergeRef;
		}
		return FindRemoteTrackingBranch(remote, mergeRef);
	}

	/*
	 * Get the full remote-tracking branch name
	 *
	 * @return the full remote-tracking branch name or {@code null} if it could
	 *         not be determined. If you also want local tracked branches use
	 *         {@link #getTrackingBranch()} instead.
	 */
	public virtual string GetRemoteTrackingBranch() {
		string remote = GetRemoteOrDefault();
		string mergeRef = GetMerge();
		if (remote == null || mergeRef == null) {
			return null;
		}
		return FindRemoteTrackingBranch(remote, mergeRef);
	}

	/*
	 * Whether the "remote" setting points to the local repository (with
	 * {@value #LOCAL_REPOSITORY})
	 *
	 * @return {@code true} if the "remote" setting points to the local
	 *         repository (with {@value #LOCAL_REPOSITORY}), false otherwise
	 * @since 3.5
	 */
	public virtual bool IsRemoteLocal() {
		return LOCAL_REPOSITORY.Equals(GetRemote());
	}

	/*
	 * Get the remote this branch is configured to fetch from/push to
	 *
	 * @return the remote this branch is configured to fetch from/push to, or
	 *         {@code null} if not defined
	 * @since 3.5
	 */
	public virtual string GetRemote() {
		return config.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REMOTE);
	}

	/*
	 * Get the remote this branch is configured to push to.
	 *
	 * @return the remote this branch is configured to push to, or {@code null}
	 *         if not defined
	 * @since 6.1
	 */
	public virtual string GetPushRemote() {
		return config.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_PUSH_REMOTE);
	}

	/*
	 * Get the name of the upstream branch as it is called on the remote
	 *
	 * @return the name of the upstream branch as it is called on the remote, or
	 *         {@code null} if not defined
	 * @since 3.5
	 */
	public virtual string GetMerge() {
		return config.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_MERGE);
	}

	/*
	 * Whether the branch is configured to be rebased
	 *
	 * @return {@code true} if the branch is configured to be rebased
	 * @since 3.5
	 */
	public virtual bool IsRebase() {
		return GetRebaseMode() != BranchConfig.BranchRebaseMode.NONE;
	}

	/*
	 * Retrieves the config value of branch.[name].rebase.
	 *
	 * @return the {@link org.eclipse.jgit.lib.BranchConfig.BranchRebaseMode}
	 * @since 4.5
	 */
	public virtual BranchConfig.BranchRebaseMode GetRebaseMode() {
		return config.GetEnum<BranchConfig.BranchRebaseMode>(ConfigConstants.CONFIG_BRANCH_SECTION, branchName, ConfigConstants.CONFIG_KEY_REBASE, BranchConfig.BranchRebaseMode.NONE);
	}

	/*
	 * Finds the tracked remote tracking branch
	 *
	 * @param remote
	 *            Remote name
	 * @param mergeRef
	 *            merge Ref of the local branch tracking the remote tracking
	 *            branch
	 * @return full remote tracking branch name or null
	 */
	private string FindRemoteTrackingBranch(string remote, string mergeRef) {
		RemoteConfig remoteConfig;
		try {
			remoteConfig = new RemoteConfig(config, remote);
		}
		catch (URISyntaxException e) {
			return null;
		}
		foreach (RefSpec refSpec in remoteConfig.GetFetchRefSpecs()) {
			if (refSpec.MatchSource(mergeRef)) {
				RefSpec expanded = refSpec.ExpandFromSource(mergeRef);
				return expanded.GetDestination();
			}
		}
		return null;
	}

	private string GetRemoteOrDefault() {
		string remote = GetRemote();
		if (remote == null) {
			return Constants.DEFAULT_REMOTE_NAME;
		}
		return remote;
	}
}
