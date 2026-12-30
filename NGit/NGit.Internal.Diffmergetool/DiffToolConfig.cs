/*
 * Copyright (C) 2018-2021, Andre Bossert <andre.bossert@siemens.com>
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
 * Keeps track of difftool related configuration options.
 */
public class DiffToolConfig {
	/* Key for {@link Config#get(SectionParser)}. */
	public static readonly Config.SectionParser<DiffToolConfig> KEY = new Config.SectionParserLambda<DiffToolConfig>((a0_) => new DiffToolConfig(a0_));

	private readonly string toolName;

	private readonly string guiToolName;

	private readonly bool prompt;

	private readonly BooleanTriState trustExitCode;

	private readonly Map<string, ExternalDiffTool> tools;

	private DiffToolConfig(Config rc) {
		toolName = rc.GetString(ConfigConstants.CONFIG_DIFF_SECTION, null, ConfigConstants.CONFIG_KEY_TOOL);
		guiToolName = rc.GetString(ConfigConstants.CONFIG_DIFF_SECTION, null, ConfigConstants.CONFIG_KEY_GUITOOL);
		prompt = rc.GetBoolean(ConfigConstants.CONFIG_DIFFTOOL_SECTION, toolName, ConfigConstants.CONFIG_KEY_PROMPT, true);
		string trustStr = rc.GetString(ConfigConstants.CONFIG_DIFFTOOL_SECTION, toolName, ConfigConstants.CONFIG_KEY_TRUST_EXIT_CODE);
		if (trustStr != null) {
			trustExitCode = Boolean.ParseBoolean(trustStr) ? BooleanTriState.TRUE : BooleanTriState.FALSE;
		}
		else {
			trustExitCode = BooleanTriState.UNSET;
		}
		tools = new HashMap<string, ExternalDiffTool>();
		Set<string> subsections = rc.GetSubsections(ConfigConstants.CONFIG_DIFFTOOL_SECTION);
		foreach (string name in subsections) {
			string cmd = rc.GetString(ConfigConstants.CONFIG_DIFFTOOL_SECTION, name, ConfigConstants.CONFIG_KEY_CMD);
			string path = rc.GetString(ConfigConstants.CONFIG_DIFFTOOL_SECTION, name, ConfigConstants.CONFIG_KEY_PATH);
			if ((cmd != null) || (path != null)) {
				tools.Put(name, new UserDefinedDiffTool(name, path, cmd));
			}
		}
	}

	/*
	 * Get default tool name
	 *
	 * @return the default diff tool name (diff.tool)
	 */
	public virtual string GetDefaultToolName() {
		return toolName;
	}

	/*
	 * Get default GUI tool name
	 *
	 * @return the default GUI diff tool name (diff.guitool)
	 */
	public virtual string GetDefaultGuiToolName() {
		return guiToolName;
	}

	/*
	 * Get difftool.prompt option
	 *
	 * @return the diff tool "prompt" option (difftool.prompt)
	 */
	public virtual bool IsPrompt() {
		return prompt;
	}

	/*
	 * Get difftool.trustExitCode option
	 *
	 * @return the diff tool "trust exit code" option (difftool.trustExitCode)
	 */
	public virtual bool IsTrustExitCode() {
		return trustExitCode == BooleanTriState.TRUE;
	}

	/*
	 * Get tools map
	 *
	 * @return the tools map
	 */
	public virtual Map<string, ExternalDiffTool> GetTools() {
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
