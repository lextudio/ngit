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

/*
 * Options used by the {@link org.eclipse.jgit.treewalk.WorkingTreeIterator}.
 */
public class WorkingTreeOptions {
	/* Key for {@link Config#get(SectionParser)}. */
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
	/*
	 * Whether the execute bit on working files should be trusted.
	 *
	 * @return {@code true} if the execute bit on working files should be
	 *         trusted.
	 */
	public virtual bool IsFileMode() {
		return fileMode;
	}

	/*
	 * Get automatic CRLF conversion configuration.
	 *
	 * @return how automatic CRLF conversion has been configured.
	 */
	public virtual CoreConfig.AutoCRLF GetAutoCRLF() {
		return autoCRLF;
	}

	/*
	 * Get how text line endings should be normalized.
	 *
	 * @return how text line endings should be normalized.
	 * @since 4.3
	 */
	public virtual CoreConfig.EOL GetEOL() {
		return eol;
	}

	/*
	 * Get how stat data is compared.
	 *
	 * @return how stat data is compared.
	 * @since 3.0
	 */
	public virtual CoreConfig.CheckStat GetCheckStat() {
		return checkStat;
	}

	/*
	 * Get how we handle symbolic links
	 *
	 * @return how we handle symbolic links
	 * @since 3.3
	 */
	public virtual CoreConfig.SymLinks GetSymLinks() {
		return symlinks;
	}

	/*
	 * Get how we create '.'-files (on Windows)
	 *
	 * @return how we create '.'-files (on Windows)
	 * @since 3.5
	 */
	public virtual CoreConfig.HideDotFiles GetHideDotFiles() {
		return hideDotFiles;
	}

	/*
	 * Whether or not we treat nested repos as directories.
	 *
	 * @return whether or not we treat nested repos as directories. If true,
	 *         folders containing .git entries will not be treated as gitlinks.
	 * @since 4.3
	 */
	public virtual bool IsDirNoGitLinks() {
		return dirNoGitLinks;
	}
}
