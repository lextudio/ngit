/*
 * Copyright (C) 2010, Marc Strapetz <marc.strapetz@syntevo.com>
 * Copyright (C) 2012-2013, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using CoreConfig = NGit.CoreConfig;

/// <summary>Options used by the <see cref="WorkingTreeIterator"/>.</summary>
public class WorkingTreeOptions {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	public static readonly Config.SectionParser<WorkingTreeOptions> KEY = new Config.SectionParserLambda<WorkingTreeOptions>((a0_) => new WorkingTreeOptions(a0_));

	private readonly bool fileMode;

	private readonly CoreConfig.AutoCRLF autoCRLF;

	private readonly CoreConfig.EOL eol;

	private readonly CoreConfig.CheckStat checkStat;

	private readonly CoreConfig.SymLinks symlinks;

	private readonly CoreConfig.HideDotFiles hideDotFiles;

	private readonly bool dirNoGitLinks;

	private WorkingTreeOptions(Config rc) {
		fileMode = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_FILEMODE, true);
		autoCRLF = rc.GetEnum<CoreConfig.AutoCRLF>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_AUTOCRLF, CoreConfig.AutoCRLF.FALSE);
		eol = rc.GetEnum<CoreConfig.EOL>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_EOL, CoreConfig.EOL.NATIVE);
		checkStat = rc.GetEnum<CoreConfig.CheckStat>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_CHECKSTAT, CoreConfig.CheckStat.DEFAULT);
		symlinks = rc.GetEnum<CoreConfig.SymLinks>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_SYMLINKS, CoreConfig.SymLinks.TRUE);
		hideDotFiles = rc.GetEnum<CoreConfig.HideDotFiles>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_HIDEDOTFILES, CoreConfig.HideDotFiles.DOTGITONLY);
		dirNoGitLinks = rc.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_DIRNOGITLINKS, false);
	}

	/* @return true if the execute bit on working files should be trusted. */
	/// <summary>Whether the execute bit on working files should be trusted.</summary>
	/// <value>
	/// <c>true</c> if the execute bit on working files should be
	///         trusted.
	/// </value>
	public virtual bool IsFileMode => fileMode;

	/// <summary>Get automatic CRLF conversion configuration.</summary>
	/// <value>how automatic CRLF conversion has been configured.</value>
	public virtual CoreConfig.AutoCRLF AutoCRLF => autoCRLF;

	/// <summary>Get how text line endings should be normalized.</summary>
	/// <value>how text line endings should be normalized.</value>
	public virtual CoreConfig.EOL EOL => eol;

	/// <summary>Get how stat data is compared.</summary>
	/// <value>how stat data is compared.</value>
	public virtual CoreConfig.CheckStat CheckStat => checkStat;

	/// <summary>Get how we handle symbolic links</summary>
	/// <value>how we handle symbolic links</value>
	public virtual CoreConfig.SymLinks SymLinks => symlinks;

	/// <summary>Get how we create '.'-files (on Windows)</summary>
	/// <value>how we create '.'-files (on Windows)</value>
	public virtual CoreConfig.HideDotFiles HideDotFiles => hideDotFiles;

	/// <summary>Whether or not we treat nested repos as directories.</summary>
	/// <value>
	/// whether or not we treat nested repos as directories. If true,
	///         folders containing .git entries will not be treated as gitlinks.
	/// </value>
	public virtual bool IsDirNoGitLinks => dirNoGitLinks;
}
