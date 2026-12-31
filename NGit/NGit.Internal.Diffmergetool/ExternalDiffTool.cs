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

/*
 * The external tool interface.
 */
public interface ExternalDiffTool {
	/*
	 * Get tool name
	 *
	 * @return the tool name
	 */
	string Name { get; }

	/*
	 * Get tool path
	 *
	 * @return the tool path
	 */
	string Path { get; }

	/*
	 * Get tool command
	 *
	 * @return the tool command
	 */
	string Command { get; }

	/*
	 * Whether tool is available
	 *
	 * @return availability of the tool: true if tool can be executed and false
	 *         if not
	 */
	bool IsAvailable { get; }
}
