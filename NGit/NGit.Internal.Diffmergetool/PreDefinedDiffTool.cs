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

/// <summary>The pre-defined diff tool.</summary>
public class PreDefinedDiffTool : UserDefinedDiffTool {
	/// <summary>Create a pre-defined diff tool</summary>
	/// <param name="name">the name</param>
	/// <param name="path">the path</param>
	/// <param name="parameters">
	/// the tool parameters as one string that is used together with
	///            path as command
	/// </param>
	public PreDefinedDiffTool(string name, string path, string parameters) : base(name, path, parameters) {
	}

	/// <summary>Creates the pre-defined diff tool</summary>
	/// <param name="tool">the command line diff tool</param>
	public PreDefinedDiffTool(CommandLineDiffTool tool) : this(tool.Name(), tool.Path, tool.Parameters) {
	}

	/// <param name="path">path string</param>
	public override void SetPath(string path) {
		base.SetPath(path);
	}

	/// <summary>The concatenated path and command of the pre-defined diff tool</summary>
	/// <value>the concatenated path and command of the pre-defined diff tool</value>
	public override string Command {
		get {
			return ExternalToolUtils.QuotePath(Path) + " " + base.Command;
			//$NON-NLS-1$
		}
	}
}
