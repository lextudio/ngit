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

/// <summary>The user-defined diff tool.</summary>
public class UserDefinedDiffTool : IExternalDiffTool {
	private bool available;

	/// <summary>the diff tool name</summary>
	private readonly string name;

	/// <summary>the diff tool path</summary>
	private string path;

	/// <summary>the diff tool command</summary>
	private readonly string cmd;

	/// <summary>Creates the diff tool</summary>
	/// <param name="name">the name</param>
	/// <param name="path">the path</param>
	/// <param name="cmd">the command</param>
	public UserDefinedDiffTool(string name, string path, string cmd) {
		this.name = name;
		this.path = path;
		this.cmd = cmd;
	}

	/// <summary>The diff tool name</summary>
	/// <value>the diff tool name</value>
	public virtual string Name => name;

	/// <summary>The path of the diff tool.</summary>
	/// <value>the diff tool path</value>
	/// <seealso href="https://git-scm.com/docs/git-difftool"/>
	/// <remarks>
	/// <para>
	/// The path to a pre-defined external diff tool can be overridden by
	/// specifying <c>difftool.&lt;tool&gt;.path</c> in a configuration file.
	/// </para>
	/// <para>
	/// For a user defined diff tool (that does not override a pre-defined diff
	/// tool), the path is ignored when invoking the tool.
	/// </para>
	/// </remarks>
	public virtual string Path => path;

	/// <summary>The command of the diff tool.</summary>
	/// <value>the diff tool command</value>
	/// <seealso href="https://git-scm.com/docs/git-difftool"/>
	/// <remarks>
	/// A pre-defined external diff tool can be overridden using the tools name
	/// in a configuration file. The overwritten tool is then a user defined tool
	/// and the command of the diff tool is specified with
	/// <c>difftool.&lt;tool&gt;.cmd</c>. This command must work without prepending
	/// the value of <see cref="UserDefinedDiffTool.Path"/> and can sometimes include tool
	/// parameters.
	/// </remarks>
	public virtual string Command => cmd;

	/// <summary>
	/// Availability of the tool: true if tool can be executed and false
	///         if not
	/// </summary>
	/// <value>
	/// availability of the tool: true if tool can be executed and false
	///         if not
	/// </value>
	public virtual bool IsAvailable => available;

	/// <summary>Set whether tool is available</summary>
	/// <param name="available">true if tool can be found and false if not</param>
	public virtual void SetAvailable(bool available) {
		this.available = available;
	}

	/// <summary>
	/// Overrides the path for the given tool. Equivalent to setting
	/// <c>difftool.&lt;tool&gt;.path</c>.
	/// </summary>
	/// <param name="path">the new diff tool path</param>
	/// <seealso href="https://git-scm.com/docs/git-difftool"/>
	public virtual void SetPath(string path) {
		this.path = path;
	}
}
