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

/// <summary>The external tool interface.</summary>
[Sharpen.JavaName("ExternalDiffTool")]
public interface IExternalDiffTool {
	/// <summary>Get tool name</summary>
	/// <value>the tool name</value>
	string Name { get; }

	/// <summary>Get tool path</summary>
	/// <value>the tool path</value>
	string Path { get; }

	/// <summary>Get tool command</summary>
	/// <value>the tool command</value>
	string Command { get; }

	/// <summary>Whether tool is available</summary>
	/// <value>
	/// availability of the tool: true if tool can be executed and false
	///         if not
	/// </value>
	bool IsAvailable { get; }
}
