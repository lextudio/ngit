/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using JGitText = NGit.Internal.JGitText;
using StringUtils = NGit.Util.StringUtils;

/*
 * Keeps track of diff related configuration options.
 */
public class DiffConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<DiffConfig> KEY = new Config.SectionParserLambda<DiffConfig>((a0_) => new DiffConfig(a0_));

	/* Permissible values for {@code diff.renames}. */
	public class RenameDetectionType : Sharpen.Enum {
		/* Rename detection is disabled. */
		public static readonly RenameDetectionType FALSE = (RenameDetectionType)new RenameDetectionType().Init("FALSE", 0);

		/* Rename detection is enabled. */
		public static readonly RenameDetectionType TRUE = (RenameDetectionType)new RenameDetectionType().Init("TRUE", 1);

		/* Copies should be detected too. */
		public static readonly RenameDetectionType COPY = (RenameDetectionType)new RenameDetectionType().Init("COPY", 2);

		private static readonly RenameDetectionType[] values_ = { FALSE, TRUE, COPY };

		public static RenameDetectionType[] Values() {
			return (RenameDetectionType[])values_.Clone();
		}

		public static RenameDetectionType ValueOf(string name) {
			return (RenameDetectionType)Sharpen.Enum.ValueOf(typeof(RenameDetectionType), name);
		}
	}

	private readonly bool noPrefix;

	private readonly DiffConfig.RenameDetectionType renameDetectionType;

	private readonly int renameLimit;

	private DiffConfig(Config rc) {
		noPrefix = rc.GetBoolean(ConfigConstants.CONFIG_DIFF_SECTION, ConfigConstants.CONFIG_KEY_NOPREFIX, false);
		renameDetectionType = ParseRenameDetectionType(rc.GetString(ConfigConstants.CONFIG_DIFF_SECTION, null, ConfigConstants.CONFIG_KEY_RENAMES));
		renameLimit = rc.GetInt(ConfigConstants.CONFIG_DIFF_SECTION, ConfigConstants.CONFIG_KEY_RENAMELIMIT, 400);
	}

	/*
	 * If prefix should be suppressed
	 *
	 * @return true if the prefix "a/" and "b/" should be suppressed
	 */
	public virtual bool IsNoPrefix() {
		return noPrefix;
	}

	/*
	 * If rename detection is enabled
	 *
	 * @return true if rename detection is enabled by default
	 */
	public virtual bool IsRenameDetectionEnabled() {
		return renameDetectionType != DiffConfig.RenameDetectionType.FALSE;
	}

	/*
	 * Get the rename detection type
	 *
	 * @return type of rename detection to perform
	 */
	public virtual DiffConfig.RenameDetectionType GetRenameDetectionType() {
		return renameDetectionType;
	}

	/*
	 * Get the rename limit
	 *
	 * @return limit on number of paths to perform inexact rename detection
	 */
	public virtual int GetRenameLimit() {
		return renameLimit;
	}

	private static DiffConfig.RenameDetectionType ParseRenameDetectionType(string renameString) {
		if (renameString == null) {
			return DiffConfig.RenameDetectionType.FALSE;
		}
		else if (StringUtils.EqualsIgnoreCase(ConfigConstants.CONFIG_RENAMELIMIT_COPY, renameString) || StringUtils.EqualsIgnoreCase(ConfigConstants.CONFIG_RENAMELIMIT_COPIES, renameString)) {
			return DiffConfig.RenameDetectionType.COPY;
		}
		else {
			bool? renameBoolean = StringUtils.ToBooleanOrNull(renameString);
			if (renameBoolean == null) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported2, ConfigConstants.CONFIG_DIFF_SECTION, ConfigConstants.CONFIG_KEY_RENAMES, renameString));
			}
			else if (renameBoolean.BooleanValue()) {
				return DiffConfig.RenameDetectionType.TRUE;
			}
			else {
				return DiffConfig.RenameDetectionType.FALSE;
			}
		}
	}
}
