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
 * The pre-defined diff tool.
 */
public class PreDefinedDiffTool : UserDefinedDiffTool {
	/*
	 * Create a pre-defined diff tool
	 *
	 * @param name
	 *            the name
	 * @param path
	 *            the path
	 * @param parameters
	 *            the tool parameters as one string that is used together with
	 *            path as command
	 */
	public PreDefinedDiffTool(string name, string path, string parameters) : base(name, path, parameters) {
	}

	/*
	 * Creates the pre-defined diff tool
	 *
	 * @param tool
	 *            the command line diff tool
	 *
	 */
	public PreDefinedDiffTool(CommandLineDiffTool tool) : this(tool.Name(), tool.GetPath(), tool.GetParameters()) {
	}

	/*
	 * @param path
	 *            path string
	 */
	public override void SetPath(string path) {
		base.SetPath(path);
	}

	/*
	 * {@inheritDoc}
	 *
	 * @return the concatenated path and command of the pre-defined diff tool
	 */
	public override string GetCommand() {
		return ExternalToolUtils.QuotePath(GetPath()) + " " + base.GetCommand();
		//$NON-NLS-1$
	}
}
