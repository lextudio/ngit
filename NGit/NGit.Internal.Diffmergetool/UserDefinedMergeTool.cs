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

/// <summary>The user-defined merge tool.</summary>
public class UserDefinedMergeTool : UserDefinedDiffTool, IExternalMergeTool {
	/// <summary>the merge tool "trust exit code" option</summary>
	private BooleanTriState trustExitCode;

	/// <summary>Creates the merge tool</summary>
	/// <param name="name">the name</param>
	/// <param name="path">the path</param>
	/// <param name="cmd">the command</param>
	/// <param name="trustExitCode">the "trust exit code" option</param>
	public UserDefinedMergeTool(string name, string path, string cmd, BooleanTriState trustExitCode) : base(name, path, cmd) {
		this.trustExitCode = trustExitCode;
	}

	/// <summary>The "trust exit code" flag</summary>
	/// <value>the "trust exit code" flag</value>
	public virtual BooleanTriState TrustExitCode => trustExitCode;

	/// <summary>Set "trust exit code" flag</summary>
	/// <param name="trustExitCode">the new "trust exit code" flag</param>
	public virtual void SetTrustExitCode(BooleanTriState trustExitCode) {
		this.trustExitCode = trustExitCode;
	}

	/// <summary>Get command</summary>
	/// <param name="withBase">
	/// not used, because user-defined merge tool can only define one
	///            cmd -&gt; it must handle with and without base present (empty)
	/// </param>
	/// <returns>the tool command</returns>
	public virtual string GetCommand(bool withBase) {
		return Command;
	}
}
