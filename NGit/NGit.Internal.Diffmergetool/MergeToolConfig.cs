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
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<MergeToolConfig> Key = new Config.SectionParserLambda<MergeToolConfig>((a0_) => new MergeToolConfig(a0_));

	private readonly string toolName;

	private readonly string guiToolName;

	private readonly bool prompt;

	private readonly bool keepBackup;

	private readonly bool keepTemporaries;

	private readonly bool writeToTemp;

	private readonly Map<string, IExternalMergeTool> tools;

	private MergeToolConfig(Config rc) {
		toolName = rc.GetString(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyTool);
		guiToolName = rc.GetString(ConfigConstants.ConfigMergeSection, null, ConfigConstants.ConfigKeyGuitool);
		prompt = rc.GetBoolean(ConfigConstants.ConfigMergetoolSection, toolName, ConfigConstants.ConfigKeyPrompt, true);
		keepBackup = rc.GetBoolean(ConfigConstants.ConfigMergetoolSection, ConfigConstants.ConfigKeyKeepBackup, true);
		keepTemporaries = rc.GetBoolean(ConfigConstants.ConfigMergetoolSection, ConfigConstants.ConfigKeyKeepTemporaries, false);
		writeToTemp = rc.GetBoolean(ConfigConstants.ConfigMergetoolSection, ConfigConstants.ConfigKeyWriteToTemp, false);
		tools = new HashMap<string, IExternalMergeTool>();
		Set<string> subsections = rc.GetSubsections(ConfigConstants.ConfigMergetoolSection);
		foreach (string name in subsections) {
			string cmd = rc.GetString(ConfigConstants.ConfigMergetoolSection, name, ConfigConstants.ConfigKeyCmd);
			string path = rc.GetString(ConfigConstants.ConfigMergetoolSection, name, ConfigConstants.ConfigKeyPath);
			BooleanTriState trustExitCode = BooleanTriState.False;
			string trustStr = rc.GetString(ConfigConstants.ConfigMergetoolSection, name, ConfigConstants.ConfigKeyTrustExitCode);
			if (trustStr != null) {
				trustExitCode = Boolean.ValueOf(trustStr).BooleanValue() ? BooleanTriState.True : BooleanTriState.False;
			}
			else {
				trustExitCode = BooleanTriState.Unset;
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
	public virtual Map<string, IExternalMergeTool> Tools => tools;

	/// <summary>Get tool names</summary>
	/// <value>the tool names</value>
	public virtual Set<string> ToolNames => tools.KeySet();
}
