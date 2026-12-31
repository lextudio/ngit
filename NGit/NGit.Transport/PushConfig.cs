/*
 * Copyright (C) 2017, 2022 David Pursehouse <david.pursehouse@gmail.com> and others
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
using ConfigConstants = NGit.ConfigConstants;
using StringUtils = NGit.Util.StringUtils;

/// <summary>Push section of a Git configuration file.</summary>
public class PushConfig {
	/// <summary>Git config values for <c>push.recurseSubmodules</c>.</summary>
	public class PushRecurseSubmodulesMode : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>
		/// Verify that all submodule commits that changed in the revisions to be
		/// pushed are available on at least one remote of the submodule.
		/// </summary>
		[Sharpen.JavaName("CHECK")] public static readonly PushRecurseSubmodulesMode Check = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("check").Init("CHECK", 0);

		//$NON-NLS-1$
		/// <summary>
		/// All submodules that changed in the revisions to be pushed will be
		/// pushed.
		/// </summary>
		[Sharpen.JavaName("ON_DEMAND")] public static readonly PushRecurseSubmodulesMode OnDemand = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("on-demand").Init("ON_DEMAND", 1);

		//$NON-NLS-1$
		/// <summary>Default behavior of ignoring submodules when pushing is retained.</summary>
		[Sharpen.JavaName("NO")] public static readonly PushRecurseSubmodulesMode No = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("false").Init("NO", 2);

		private static readonly PushRecurseSubmodulesMode[] values_ = { Check, OnDemand, No };

		public static PushRecurseSubmodulesMode[] Values() {
			return (PushRecurseSubmodulesMode[])values_.Clone();
		}

		public static PushRecurseSubmodulesMode ValueOf(string name) {
			return (PushRecurseSubmodulesMode)Sharpen.Enum.ValueOf(typeof(PushRecurseSubmodulesMode), name);
		}

		//$NON-NLS-1$
		internal readonly string configValue;

		internal PushRecurseSubmodulesMode(string configValue) {
			this.configValue = configValue;
		}

		public virtual string ToConfigValue() {
			return configValue;
		}

		public virtual bool MatchConfigValue(string s) {
			if (StringUtils.IsEmptyOrNull(s)) {
				return false;
			}
			s = s.Replace('-', '_');
			return Name().EqualsIgnoreCase(s) || configValue.EqualsIgnoreCase(s);
		}
	}

	/// <summary>Git config values for <c>push.default</c>.</summary>
	public class PushDefault : Sharpen.Enum, Config.IConfigEnum {
		/// <summary>Do not push if there are no explicit refspecs.</summary>
		[Sharpen.JavaName("NOTHING")] public static readonly PushDefault Nothing = (PushDefault)new PushDefault().Init("NOTHING", 0);

		/// <summary>Push the current branch to an upstream branch of the same name.</summary>
		[Sharpen.JavaName("CURRENT")] public static readonly PushDefault Current = (PushDefault)new PushDefault().Init("CURRENT", 1);

		/// <summary>
		/// Push the current branch to an upstream branch determined by git
		/// config <c>branch.&lt;currentBranch&gt;.merge</c>.
		/// </summary>
		[Sharpen.JavaName("UPSTREAM")] public static readonly PushDefault Upstream = (PushDefault)new PushDefault("tracking").Init("UPSTREAM", 2);

		//$NON-NLS-1$
		/// <summary>
		/// Like <see cref="PushConfig.PushDefault.Upstream"/>, but only if the upstream name is the same as
		/// the name of the current local branch.
		/// </summary>
		[Sharpen.JavaName("SIMPLE")] public static readonly PushDefault Simple = (PushDefault)new PushDefault().Init("SIMPLE", 3);

		/// <summary>
		/// Push all current local branches that match a configured push refspec
		/// of the remote configuration.
		/// </summary>
		[Sharpen.JavaName("MATCHING")] public static readonly PushDefault Matching = (PushDefault)new PushDefault().Init("MATCHING", 4);

		private static readonly PushDefault[] values_ = { Nothing, Current, Upstream, Simple, Matching };

		public static PushDefault[] Values() {
			return (PushDefault[])values_.Clone();
		}

		public static PushDefault ValueOf(string name) {
			return (PushDefault)Sharpen.Enum.ValueOf(typeof(PushDefault), name);
		}

		internal readonly string alias;

		internal PushDefault() {
			alias = null;
		}

		internal PushDefault(string alias) {
			this.alias = alias;
		}

		public virtual string ToConfigValue() {
			return Name().ToLowerCase(Locale.ROOT);
		}

		public virtual bool MatchConfigValue(string @in) {
			return ToConfigValue().EqualsIgnoreCase(@in) || (alias != null && alias.EqualsIgnoreCase(@in));
		}
	}

	private readonly PushConfig.PushRecurseSubmodulesMode recurseSubmodules;

	private readonly PushConfig.PushDefault pushDefault;

	/// <summary>Creates a new instance.</summary>
	/// <param name="config"><see cref="Config"/> to fill the <see cref="PushConfig"/> from</param>
	public PushConfig(Config config) {
		recurseSubmodules = config.GetEnum<PushConfig.PushRecurseSubmodulesMode>(ConfigConstants.ConfigPushSection, null, ConfigConstants.ConfigKeyRecurseSubmodules, PushConfig.PushRecurseSubmodulesMode.No);
		pushDefault = config.GetEnum<PushConfig.PushDefault>(ConfigConstants.ConfigPushSection, null, ConfigConstants.ConfigKeyDefault, PushConfig.PushDefault.Simple);
	}

	/// <summary>Retrieves the value of git config <c>push.recurseSubmodules</c>.</summary>
	/// <value>the value</value>
	public virtual PushConfig.PushRecurseSubmodulesMode RecurseSubmodules => recurseSubmodules;

	/// <summary>Retrieves the value of git config <c>push.default</c>.</summary>
	/// <returns>the value</returns>
	public virtual PushConfig.PushDefault GetPushDefault() {
		return pushDefault;
	}
}
