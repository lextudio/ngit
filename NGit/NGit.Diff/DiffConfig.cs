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

/// <summary>Keeps track of diff related configuration options.</summary>
public class DiffConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<DiffConfig> Key = new Config.SectionParserLambda<DiffConfig>((a0_) => new DiffConfig(a0_));

	/// <summary>Permissible values for <c>diff.renames</c>.</summary>
	public class RenameDetectionType : Sharpen.Enum {
		/// <summary>Rename detection is disabled.</summary>
		[Sharpen.JavaName("FALSE")] public static readonly RenameDetectionType False = (RenameDetectionType)new RenameDetectionType().Init("FALSE", 0);

		/// <summary>Rename detection is enabled.</summary>
		[Sharpen.JavaName("TRUE")] public static readonly RenameDetectionType True = (RenameDetectionType)new RenameDetectionType().Init("TRUE", 1);

		/// <summary>Copies should be detected too.</summary>
		[Sharpen.JavaName("COPY")] public static readonly RenameDetectionType Copy = (RenameDetectionType)new RenameDetectionType().Init("COPY", 2);

		private static readonly RenameDetectionType[] values_ = { False, True, Copy };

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
		noPrefix = rc.GetBoolean(ConfigConstants.ConfigDiffSection, ConfigConstants.ConfigKeyNoprefix, false);
		renameDetectionType = ParseRenameDetectionType(rc.GetString(ConfigConstants.ConfigDiffSection, null, ConfigConstants.ConfigKeyRenames));
		renameLimit = rc.GetInt(ConfigConstants.ConfigDiffSection, ConfigConstants.ConfigKeyRenamelimit, 400);
	}

	/// <summary>If prefix should be suppressed</summary>
	/// <value>true if the prefix "a/" and "b/" should be suppressed</value>
	public virtual bool IsNoPrefix => noPrefix;

	/// <summary>If rename detection is enabled</summary>
	/// <value>true if rename detection is enabled by default</value>
	public virtual bool IsRenameDetectionEnabled => renameDetectionType != DiffConfig.RenameDetectionType.False;

	/// <summary>Get the rename detection type</summary>
	/// <returns>type of rename detection to perform</returns>
	public virtual DiffConfig.RenameDetectionType GetRenameDetectionType() {
		return renameDetectionType;
	}

	/// <summary>Get the rename limit</summary>
	/// <value>limit on number of paths to perform inexact rename detection</value>
	public virtual int RenameLimit => renameLimit;

	private static DiffConfig.RenameDetectionType ParseRenameDetectionType(string renameString) {
		if (renameString == null) {
			return DiffConfig.RenameDetectionType.False;
		}
		else if (StringUtils.EqualsIgnoreCase(ConfigConstants.ConfigRenamelimitCopy, renameString) || StringUtils.EqualsIgnoreCase(ConfigConstants.ConfigRenamelimitCopies, renameString)) {
			return DiffConfig.RenameDetectionType.Copy;
		}
		else {
			bool? renameBoolean = StringUtils.ToBooleanOrNull(renameString);
			if (renameBoolean == null) {
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().enumValueNotSupported2, ConfigConstants.ConfigDiffSection, ConfigConstants.ConfigKeyRenames, renameString));
			}
			else if (renameBoolean.BooleanValue()) {
				return DiffConfig.RenameDetectionType.True;
			}
			else {
				return DiffConfig.RenameDetectionType.False;
			}
		}
	}
}
