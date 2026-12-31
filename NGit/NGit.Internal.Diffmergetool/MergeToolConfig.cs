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

/// <summary>Keeps track of merge tool related configuration options.</summary>
public class MergeToolConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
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

	/// <summary>Get default tool name</summary>
	/// <value>the default merge tool name (merge.tool)</value>
	public virtual string DefaultToolName => toolName;

	/// <summary>Get default GUI tool name</summary>
	/// <value>the default GUI merge tool name (merge.guitool)</value>
	public virtual string DefaultGuiToolName => guiToolName;

	/// <summary>Get mergetool.prompt option</summary>
	/// <value>the merge tool "prompt" option (mergetool.prompt)</value>
	public virtual bool IsPrompt => prompt;

	/// <summary>Get tool "keep backup" option</summary>
	/// <value>the tool "keep backup" option</value>
	public virtual bool IsKeepBackup => keepBackup;

	/// <summary>Get tool "keep temporaries" option</summary>
	/// <value>the tool "keepTemporaries" option</value>
	public virtual bool IsKeepTemporaries => keepTemporaries;

	/// <summary>Get the tool "write to temp" option</summary>
	/// <value>the tool "write to temp" option</value>
	public virtual bool IsWriteToTemp => writeToTemp;

	/// <summary>Get the tools map</summary>
	/// <value>the tools map</value>
	public virtual Map<string, ExternalMergeTool> Tools => tools;

	/// <summary>Get tool names</summary>
	/// <value>the tool names</value>
	public virtual Set<string> ToolNames => tools.KeySet();
}
