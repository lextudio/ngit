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

/*
 * Push section of a Git configuration file.
 *
 * @since 4.9
 */
public class PushConfig {
	/*
	 * Git config values for {@code push.recurseSubmodules}.
	 */
	public class PushRecurseSubmodulesMode : Sharpen.Enum, Config.ConfigEnum {
		/*
		 * Verify that all submodule commits that changed in the revisions to be
		 * pushed are available on at least one remote of the submodule.
		 */
		public static readonly PushRecurseSubmodulesMode CHECK = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("check").Init("CHECK", 0);

		//$NON-NLS-1$
		/*
		 * All submodules that changed in the revisions to be pushed will be
		 * pushed.
		 */
		public static readonly PushRecurseSubmodulesMode ON_DEMAND = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("on-demand").Init("ON_DEMAND", 1);

		//$NON-NLS-1$
		/* Default behavior of ignoring submodules when pushing is retained. */
		public static readonly PushRecurseSubmodulesMode NO = (PushRecurseSubmodulesMode)new PushRecurseSubmodulesMode("false").Init("NO", 2);

		private static readonly PushRecurseSubmodulesMode[] values_ = { CHECK, ON_DEMAND, NO };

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

	/*
	 * Git config values for {@code push.default}.
	 *
	 * @since 6.1
	 */
	public class PushDefault : Sharpen.Enum, Config.ConfigEnum {
		/*
		 * Do not push if there are no explicit refspecs.
		 */
		public static readonly PushDefault NOTHING = (PushDefault)new PushDefault().Init("NOTHING", 0);

		/*
		 * Push the current branch to an upstream branch of the same name.
		 */
		public static readonly PushDefault CURRENT = (PushDefault)new PushDefault().Init("CURRENT", 1);

		/*
		 * Push the current branch to an upstream branch determined by git
		 * config {@code branch.<currentBranch>.merge}.
		 */
		public static readonly PushDefault UPSTREAM = (PushDefault)new PushDefault("tracking").Init("UPSTREAM", 2);

		//$NON-NLS-1$
		/*
		 * Like {@link #UPSTREAM}, but only if the upstream name is the same as
		 * the name of the current local branch.
		 */
		public static readonly PushDefault SIMPLE = (PushDefault)new PushDefault().Init("SIMPLE", 3);

		/*
		 * Push all current local branches that match a configured push refspec
		 * of the remote configuration.
		 */
		public static readonly PushDefault MATCHING = (PushDefault)new PushDefault().Init("MATCHING", 4);

		private static readonly PushDefault[] values_ = { NOTHING, CURRENT, UPSTREAM, SIMPLE, MATCHING };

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

	/*
	 * Creates a new instance.
	 *
	 * @param config
	 *            {@link Config} to fill the {@link PushConfig} from
	 * @since 6.1
	 */
	public PushConfig(Config config) {
		recurseSubmodules = config.GetEnum<PushConfig.PushRecurseSubmodulesMode>(ConfigConstants.CONFIG_PUSH_SECTION, null, ConfigConstants.CONFIG_KEY_RECURSE_SUBMODULES, PushConfig.PushRecurseSubmodulesMode.NO);
		pushDefault = config.GetEnum<PushConfig.PushDefault>(ConfigConstants.CONFIG_PUSH_SECTION, null, ConfigConstants.CONFIG_KEY_DEFAULT, PushConfig.PushDefault.SIMPLE);
	}

	/*
	 * Retrieves the value of git config {@code push.recurseSubmodules}.
	 *
	 * @return the value
	 * @since 6.1
	 */
	public virtual PushConfig.PushRecurseSubmodulesMode GetRecurseSubmodules() {
		return recurseSubmodules;
	}

	/*
	 * Retrieves the value of git config {@code push.default}.
	 *
	 * @return the value
	 * @since 6.1
	 */
	public virtual PushConfig.PushDefault GetPushDefault() {
		return pushDefault;
	}
}
