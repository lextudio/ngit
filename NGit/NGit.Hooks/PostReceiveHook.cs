/*
 * Copyright (C) 2026, NVIDIA Corporation and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Hooks;

using Sharpen;
using AbortedByHookException = NGit.Api.Errors.AbortedByHookException;
using ProcessResult = NGit.Util.ProcessResult;
using ReceiveCommand = NGit.Transport.ReceiveCommand;

/// <summary>
/// The <c>post-receive</c> hook implementation. This hook is run on the
/// receiving side after all ref updates of a push have been processed.
/// </summary>
/// <remarks>
/// The hook receives one line per successfully updated ref on stdin, in the
/// format <c>&lt;old-id&gt; &lt;new-id&gt; &lt;ref-name&gt;</c>, separated by single spaces and
/// terminated by a newline, as with C git.
/// </remarks>
public class PostReceiveHook : GitHook<object> {
	/// <summary>The post-receive hook name.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "post-receive";

	//$NON-NLS-1$
	private string commands;

	/// <summary>Constructor for PostReceiveHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal PostReceiveHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override object Call() {
		if (commands == null || commands.IsEmpty()) {
			return null;
		}
		DoRun();
		return null;
	}

	public override string HookName => Name;

	protected internal override string StdinArgs => commands;

	/// <summary>
	/// Set the ref updates to pass to the hook. The hook is not run if this is
	/// empty, as C git does not run it when no ref was updated.
	/// </summary>
	/// <param name="cmds">the successfully executed ref updates</param>
	public virtual void SetCommands(Collection<ReceiveCommand> cmds) {
		StringBuilder b = new StringBuilder();
		foreach (ReceiveCommand cmd in cmds) {
			b.Append(cmd.OldId.Name());
			b.Append(' ');
			b.Append(cmd.NewId.Name());
			b.Append(' ');
			b.Append(cmd.RefName);
			b.Append('\n');
		}
		commands = b.ToString();
	}

	/// <summary>
	/// Overwrites the default implementation to never throw an
	/// <see cref="AbortedByHookException"/>, as the refs have already been updated
	/// and the exit code of the post-receive hook has no effect.
	/// </summary>
	protected internal override void HandleError(string message, ProcessResult result) {
		// Do nothing as the exit code of the post-receive hook has no effect.
	}
}
