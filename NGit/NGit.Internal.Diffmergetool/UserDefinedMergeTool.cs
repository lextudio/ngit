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
 * The user-defined merge tool.
 */
public class UserDefinedMergeTool : UserDefinedDiffTool, ExternalMergeTool {
	/*
	 * the merge tool "trust exit code" option
	 */
	private BooleanTriState trustExitCode;

	/*
	 * Creates the merge tool
	 *
	 * @param name
	 *            the name
	 * @param path
	 *            the path
	 * @param cmd
	 *            the command
	 * @param trustExitCode
	 *            the "trust exit code" option
	 */
	public UserDefinedMergeTool(string name, string path, string cmd, BooleanTriState trustExitCode) : base(name, path, cmd) {
		this.trustExitCode = trustExitCode;
	}

	/*
	 * @return the "trust exit code" flag
	 */
	public virtual BooleanTriState GetTrustExitCode() {
		return trustExitCode;
	}

	/*
	 * Set "trust exit code" flag
	 *
	 * @param trustExitCode
	 *            the new "trust exit code" flag
	 */
	public virtual void SetTrustExitCode(BooleanTriState trustExitCode) {
		this.trustExitCode = trustExitCode;
	}

	/*
	 * Get command
	 *
	 * @param withBase
	 *            not used, because user-defined merge tool can only define one
	 *            cmd -&gt; it must handle with and without base present (empty)
	 * @return the tool command
	 */
	public virtual string GetCommand(bool withBase) {
		return GetCommand();
	}
}
