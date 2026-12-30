/*
 * Copyright (C) 2018-2022, Andre Bossert <andre.bossert@siemens.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;
using BooleanTriState = NGit.Internal.BooleanTriState;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;

/*
 * Keeps track of merge tool related configuration options.
 */
public class MergeToolConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<MergeToolConfig> KEY = new Config.SectionParserLambda<MergeToolConfig>((a0_) => new MergeToolConfig(a0_));

	private readonly string toolName;

	private readonly string guiToolName;

	private readonly bool prompt;

	private readonly bool keepBackup;

	private readonly bool keepTemporaries;

	private readonly bool writeToTemp;

	private readonly Map<string, ExternalMergeTool> tools;

	private MergeToolConfig(Config rc) {
		toolName = rc.GetString(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_TOOL);
		guiToolName = rc.GetString(ConfigConstants.CONFIG_MERGE_SECTION, null, ConfigConstants.CONFIG_KEY_GUITOOL);
		prompt = rc.GetBoolean(ConfigConstants.CONFIG_MERGETOOL_SECTION, toolName, ConfigConstants.CONFIG_KEY_PROMPT, true);
		keepBackup = rc.GetBoolean(ConfigConstants.CONFIG_MERGETOOL_SECTION, ConfigConstants.CONFIG_KEY_KEEP_BACKUP, true);
		keepTemporaries = rc.GetBoolean(ConfigConstants.CONFIG_MERGETOOL_SECTION, ConfigConstants.CONFIG_KEY_KEEP_TEMPORARIES, false);
		writeToTemp = rc.GetBoolean(ConfigConstants.CONFIG_MERGETOOL_SECTION, ConfigConstants.CONFIG_KEY_WRITE_TO_TEMP, false);
		tools = new HashMap<string, ExternalMergeTool>();
		Set<string> subsections = rc.GetSubsections(ConfigConstants.CONFIG_MERGETOOL_SECTION);
		foreach (string name in subsections) {
			string cmd = rc.GetString(ConfigConstants.CONFIG_MERGETOOL_SECTION, name, ConfigConstants.CONFIG_KEY_CMD);
			string path = rc.GetString(ConfigConstants.CONFIG_MERGETOOL_SECTION, name, ConfigConstants.CONFIG_KEY_PATH);
			BooleanTriState trustExitCode = BooleanTriState.FALSE;
			string trustStr = rc.GetString(ConfigConstants.CONFIG_MERGETOOL_SECTION, name, ConfigConstants.CONFIG_KEY_TRUST_EXIT_CODE);
			if (trustStr != null) {
				trustExitCode = Boolean.ValueOf(trustStr).BooleanValue() ? BooleanTriState.TRUE : BooleanTriState.FALSE;
			}
			else {
				trustExitCode = BooleanTriState.UNSET;
			}
			if ((cmd != null) || (path != null)) {
				tools.Put(name, new UserDefinedMergeTool(name, path, cmd, trustExitCode));
			}
		}
	}

	/*
	 * Get default tool name
	 *
	 * @return the default merge tool name (merge.tool)
	 */
	public virtual string GetDefaultToolName() {
		return toolName;
	}

	/*
	 * Get default GUI tool name
	 *
	 * @return the default GUI merge tool name (merge.guitool)
	 */
	public virtual string GetDefaultGuiToolName() {
		return guiToolName;
	}

	/*
	 * Get mergetool.prompt option
	 *
	 * @return the merge tool "prompt" option (mergetool.prompt)
	 */
	public virtual bool IsPrompt() {
		return prompt;
	}

	/*
	 * Get tool "keep backup" option
	 *
	 * @return the tool "keep backup" option
	 */
	public virtual bool IsKeepBackup() {
		return keepBackup;
	}

	/*
	 * Get tool "keep temporaries" option
	 *
	 * @return the tool "keepTemporaries" option
	 */
	public virtual bool IsKeepTemporaries() {
		return keepTemporaries;
	}

	/*
	 * Get the tool "write to temp" option
	 *
	 * @return the tool "write to temp" option
	 */
	public virtual bool IsWriteToTemp() {
		return writeToTemp;
	}

	/*
	 * Get the tools map
	 *
	 * @return the tools map
	 */
	public virtual Map<string, ExternalMergeTool> GetTools() {
		return tools;
	}

	/*
	 * Get tool names
	 *
	 * @return the tool names
	 */
	public virtual Set<string> GetToolNames() {
		return tools.KeySet();
	}
}
