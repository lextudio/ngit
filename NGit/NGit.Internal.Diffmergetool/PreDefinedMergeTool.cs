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

/// <summary>The pre-defined merge tool.</summary>
public class PreDefinedMergeTool : UserDefinedMergeTool {
	/// <summary>the tool parameters without base</summary>
	private readonly string parametersWithoutBase;

	/// <summary>Creates the pre-defined merge tool</summary>
	/// <param name="name">the name</param>
	/// <param name="path">the path</param>
	/// <param name="parametersWithBase">
	/// the tool parameters that are used together with path as
	///            command and "base is present" ($BASE)
	/// </param>
	/// <param name="parametersWithoutBase">
	/// the tool parameters that are used together with path as
	///            command and "base is present" ($BASE)
	/// </param>
	/// <param name="trustExitCode">the "trust exit code" option</param>
	public PreDefinedMergeTool(string name, string path, string parametersWithBase, string parametersWithoutBase, BooleanTriState trustExitCode) : base(name, path, parametersWithBase, trustExitCode) {
		this.parametersWithoutBase = parametersWithoutBase;
	}

	/// <summary>Creates the pre-defined merge tool</summary>
	/// <param name="tool">the command line merge tool</param>
	public PreDefinedMergeTool(CommandLineMergeTool tool) : this(tool.Name(), tool.Path, tool.GetParameters(true), tool.GetParameters(false), tool.IsExitCodeTrustable ? BooleanTriState.TRUE : BooleanTriState.FALSE) {
	}

	/// <param name="trustExitCode">the "trust exit code" option</param>
	public override void SetTrustExitCode(BooleanTriState trustExitCode) {
		base.SetTrustExitCode(trustExitCode);
	}

	/// <summary>The tool command (with base present)</summary>
	/// <value>the tool command (with base present)</value>
	public override string Command => GetCommand(true);

	/// <param name="withBase">
	/// get command with base present (true) or without base present
	///            (false)
	/// </param>
	/// <returns>the tool command</returns>
	public override string GetCommand(bool withBase) {
		return ExternalToolUtils.QuotePath(Path) + " " + (withBase ? base.Command : parametersWithoutBase);
	}
}
