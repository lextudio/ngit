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
 * The pre-defined merge tool.
 */
public class PreDefinedMergeTool : UserDefinedMergeTool {
	/*
	 * the tool parameters without base
	 */
	private readonly string parametersWithoutBase;

	/*
	 * Creates the pre-defined merge tool
	 *
	 * @param name
	 *            the name
	 * @param path
	 *            the path
	 * @param parametersWithBase
	 *            the tool parameters that are used together with path as
	 *            command and "base is present" ($BASE)
	 * @param parametersWithoutBase
	 *            the tool parameters that are used together with path as
	 *            command and "base is present" ($BASE)
	 * @param trustExitCode
	 *            the "trust exit code" option
	 */
	public PreDefinedMergeTool(string name, string path, string parametersWithBase, string parametersWithoutBase, BooleanTriState trustExitCode) : base(name, path, parametersWithBase, trustExitCode) {
		this.parametersWithoutBase = parametersWithoutBase;
	}

	/*
	 * Creates the pre-defined merge tool
	 *
	 * @param tool
	 *            the command line merge tool
	 *
	 */
	public PreDefinedMergeTool(CommandLineMergeTool tool) : this(tool.Name(), tool.GetPath(), tool.GetParameters(true), tool.GetParameters(false), tool.IsExitCodeTrustable() ? BooleanTriState.TRUE : BooleanTriState.FALSE) {
	}

	/*
	 * @param trustExitCode
	 *            the "trust exit code" option
	 */
	public override void SetTrustExitCode(BooleanTriState trustExitCode) {
		base.SetTrustExitCode(trustExitCode);
	}

	/*
	 * @return the tool command (with base present)
	 */
	public override string GetCommand() {
		return GetCommand(true);
	}

	/*
	 * @param withBase
	 *            get command with base present (true) or without base present
	 *            (false)
	 * @return the tool command
	 */
	public override string GetCommand(bool withBase) {
		return ExternalToolUtils.QuotePath(GetPath()) + " " + (withBase ? base.GetCommand() : parametersWithoutBase);
	}
}
