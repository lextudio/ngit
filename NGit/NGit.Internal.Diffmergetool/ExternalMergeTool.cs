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

/*
 * The merge tool interface.
 */
public interface ExternalMergeTool : ExternalDiffTool {
	/*
	 * Get the tool "trust exit code" option
	 *
	 * @return the tool "trust exit code" option
	 */
	BooleanTriState TrustExitCode { get; }

	/*
	 * Get tool command
	 *
	 * @param withBase
	 *            get command with base present (true) or without base present
	 *            (false)
	 * @return the tool command
	 */
	string GetCommand(bool withBase);
}
