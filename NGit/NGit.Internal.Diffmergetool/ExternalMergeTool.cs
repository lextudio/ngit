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

/// <summary>The merge tool interface.</summary>
[Sharpen.JavaName("ExternalMergeTool")]
public interface IExternalMergeTool : IExternalDiffTool {
	/// <summary>Get the tool "trust exit code" option</summary>
	/// <value>the tool "trust exit code" option</value>
	BooleanTriState TrustExitCode { get; }

	/// <summary>Get tool command</summary>
	/// <param name="withBase">
	/// get command with base present (true) or without base present
	///            (false)
	/// </param>
	/// <returns>the tool command</returns>
	string GetCommand(bool withBase);
}
