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

/// <summary>Keeps track of difftool related configuration options.</summary>
public class DiffToolConfig {
	/// <summary>Key for <see cref="Config.Get"/>.</summary>
	[Sharpen.JavaName("KEY")] public static readonly Config.ISectionParser<DiffToolConfig> Key = new Config.SectionParserLambda<DiffToolConfig>((a0_) => new DiffToolConfig(a0_));

	private readonly string toolName;

	private readonly string guiToolName;

	private readonly bool prompt;

	private readonly BooleanTriState trustExitCode;

	private readonly Map<string, IExternalDiffTool> tools;

	private DiffToolConfig(Config rc) {
		toolName = rc.GetString(ConfigConstants.ConfigDiffSection, null, ConfigConstants.ConfigKeyTool);
		guiToolName = rc.GetString(ConfigConstants.ConfigDiffSection, null, ConfigConstants.ConfigKeyGuitool);
		prompt = rc.GetBoolean(ConfigConstants.ConfigDifftoolSection, toolName, ConfigConstants.ConfigKeyPrompt, true);
		string trustStr = rc.GetString(ConfigConstants.ConfigDifftoolSection, toolName, ConfigConstants.ConfigKeyTrustExitCode);
		if (trustStr != null) {
			trustExitCode = Boolean.ParseBoolean(trustStr) ? BooleanTriState.True : BooleanTriState.False;
		}
		else {
			trustExitCode = BooleanTriState.Unset;
		}
		tools = new HashMap<string, IExternalDiffTool>();
		Set<string> subsections = rc.GetSubsections(ConfigConstants.ConfigDifftoolSection);
		foreach (string name in subsections) {
			string cmd = rc.GetString(ConfigConstants.ConfigDifftoolSection, name, ConfigConstants.ConfigKeyCmd);
			string path = rc.GetString(ConfigConstants.ConfigDifftoolSection, name, ConfigConstants.ConfigKeyPath);
			if ((cmd != null) || (path != null)) {
				tools.Put(name, new UserDefinedDiffTool(name, path, cmd));
			}
		}
	}

	/// <summary>Get default tool name</summary>
	/// <value>the default diff tool name (diff.tool)</value>
	public virtual string DefaultToolName => toolName;

	/// <summary>Get default GUI tool name</summary>
	/// <value>the default GUI diff tool name (diff.guitool)</value>
	public virtual string DefaultGuiToolName => guiToolName;

	/// <summary>Get difftool.prompt option</summary>
	/// <value>the diff tool "prompt" option (difftool.prompt)</value>
	public virtual bool IsPrompt => prompt;

	/// <summary>Get difftool.trustExitCode option</summary>
	/// <value>the diff tool "trust exit code" option (difftool.trustExitCode)</value>
	public virtual bool IsTrustExitCode => trustExitCode == BooleanTriState.True;

	/// <summary>Get tools map</summary>
	/// <value>the tools map</value>
	public virtual Map<string, IExternalDiffTool> Tools => tools;

	/// <summary>Get tool names</summary>
	/// <value>the tool names</value>
	public virtual Set<string> ToolNames => tools.KeySet();
}
