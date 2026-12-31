namespace NGit.Merge;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using MergeCommand = NGit.Api.MergeCommand;
using Repository = NGit.Repository;

/// <summary>Holds configuration for merging into a given branch</summary>
public class MergeConfig {
	/// <summary>Get merge configuration for the current branch of the repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <returns>merge configuration for the current branch of the repository</returns>
	public static MergeConfig GetConfigForCurrentBranch(Repository repo) {
		try {
			string branch = repo.Branch;
			if (branch != null) {
				return repo.GetConfig().Get<MergeConfig>(GetParser(branch));
			}
		}
		catch (System.IO.IOException e) {
			// ignore
		}
		// use defaults if branch can't be determined
		return new MergeConfig();
	}

	/// <summary>
	/// Get a parser for use with
	/// <see cref="Config.Get"/>
	/// </summary>
	/// <param name="branch">
	/// short branch name to get the configuration for, as returned
	///            e.g. by <see cref="Repository.Branch"/>
	/// </param>
	/// <returns>
	/// a parser for use with
	///         <see cref="Config.Get"/>
	/// </returns>
	public static Config.SectionParser<MergeConfig> GetParser(string branch) {
		return new MergeConfig.MergeConfigSectionParser(branch);
	}

	private readonly MergeCommand.FastForwardMode fastForwardMode;

	private readonly MergeCommand.ConflictStyle conflictStyle;

	private readonly bool squash;

	private readonly bool commit;

	private MergeConfig(string branch, Config config) {
		string[] mergeOptions = GetMergeOptions(branch, config);
		fastForwardMode = GetFastForwardMode(config, mergeOptions);
		conflictStyle = GetConflictStyle(config);
		squash = IsMergeConfigOptionSet("--squash", mergeOptions);
		//$NON-NLS-1$
		commit = !IsMergeConfigOptionSet("--no-commit", mergeOptions);
		//$NON-NLS-1$
	}

	private MergeConfig() {
		fastForwardMode = MergeCommand.FastForwardMode.FF;
		conflictStyle = MergeCommand.ConflictStyle.MERGE;
		squash = false;
		commit = true;
	}

	/// <summary>Get the fast forward mode configured for this branch</summary>
	/// <value>the fast forward mode configured for this branch</value>
	public virtual MergeCommand.FastForwardMode FastForwardMode => fastForwardMode;

	/// <summary>Get the configured conflict style</summary>
	/// <value>the configured conflict style</value>
	public virtual MergeCommand.ConflictStyle ConflictStyle => conflictStyle;

	/// <summary>
	/// Whether merges into this branch are configured to be squash merges, false
	/// otherwise
	/// </summary>
	/// <value>
	/// true if merges into this branch are configured to be squash
	///         merges, false otherwise
	/// </value>
	public virtual bool IsSquash => squash;

	/// <summary>Whether <c>--no-commit</c> option is not set.</summary>
	/// <value>
	/// <c>false</c> if --no-commit is configured for this branch,
	///         <c>true</c> otherwise (even if --squash is configured)
	/// </value>
	public virtual bool IsCommit => commit;

	private static MergeCommand.FastForwardMode GetFastForwardMode(Config config, string[] mergeOptions) {
		foreach (string option in mergeOptions) {
			foreach (MergeCommand.FastForwardMode mode in MergeCommand.FastForwardMode.Values()) {
				if (mode.MatchConfigValue(option)) {
					return mode;
				}
			}
		}
		MergeCommand.FastForwardMode ffmode = MergeCommand.FastForwardMode.ValueOf(config.GetEnum<MergeCommand.FastForwardMode.Merge>(ConfigConstants.CONFIG_KEY_MERGE, null, ConfigConstants.CONFIG_KEY_FF, MergeCommand.FastForwardMode.Merge.TRUE));
		return ffmode;
	}

	private MergeCommand.ConflictStyle GetConflictStyle(Config config) {
		return config.GetEnum<MergeCommand.ConflictStyle>(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_CONFLICTSTYLE, MergeCommand.ConflictStyle.MERGE);
	}

	private static bool IsMergeConfigOptionSet(string optionToLookFor, string[] mergeOptions) {
		foreach (string option in mergeOptions) {
			if (optionToLookFor.Equals(option)) {
				return true;
			}
		}
		return false;
	}

	private static string[] GetMergeOptions(string branch, Config config) {
		string mergeOptions = config.GetString(ConfigConstants.CONFIG_BRANCH_SECTION, branch, ConfigConstants.CONFIG_KEY_MERGEOPTIONS);
		if (mergeOptions != null) {
			return mergeOptions.SplitRegex("\\s");
			//$NON-NLS-1$
		}
		return new string[0];
	}

	internal class MergeConfigSectionParser : Config.SectionParser<MergeConfig> {
		internal readonly string branch;

		public MergeConfigSectionParser(string branch) {
			this.branch = branch;
		}

		public virtual MergeConfig Parse(Config cfg) {
			return new MergeConfig(branch, cfg);
		}

		public override bool Equals(object obj) {
			if (obj is MergeConfig.MergeConfigSectionParser) {
				return branch.Equals(((MergeConfig.MergeConfigSectionParser)obj).branch);
			}
			return false;
		}

		public override int GetHashCode() {
			return branch.GetHashCode();
		}
	}
}
