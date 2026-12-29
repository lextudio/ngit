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
using ProcessResult = NGit.Util.ProcessResult;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Repository = NGit.Repository;

/*
 * The <code>post-receive</code> hook implementation. This hook is run on the
 * receiving side after all ref updates of a push have been processed.
 * <p>
 * The hook receives one line per successfully updated ref on stdin, in the
 * format {@code <old-id> <new-id> <ref-name>}, separated by single spaces and
 * terminated by a newline, as with C git.
 *
 * @since 8.0
 */
public class PostReceiveHook : GitHook<object> {
	/* The post-receive hook name. */
	public const string NAME = "post-receive";

	//$NON-NLS-1$
	private string commands;

	/*
	 * Constructor for PostReceiveHook
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 * @param errorStream
	 *            The error stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.err}.
	 */
	protected internal PostReceiveHook(Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override object Call() {
		if (commands == null || commands.IsEmpty()) {
			return null;
		}
		DoRun();
		return null;
	}

	public override string GetHookName() {
		return NAME;
	}

	protected internal override string GetStdinArgs() {
		return commands;
	}

	/*
	 * Set the ref updates to pass to the hook. The hook is not run if this is
	 * empty, as C git does not run it when no ref was updated.
	 *
	 * @param cmds
	 *            the successfully executed ref updates
	 */
	public virtual void SetCommands(Collection<ReceiveCommand> cmds) {
		StringBuilder b = new StringBuilder();
		foreach (ReceiveCommand cmd in cmds) {
			b.Append(cmd.GetOldId().Name());
			b.Append(' ');
			b.Append(cmd.GetNewId().Name());
			b.Append(' ');
			b.Append(cmd.GetRefName());
			b.Append('\n');
		}
		commands = b.ToString();
	}

	/*
	 * Overwrites the default implementation to never throw an
	 * {@link AbortedByHookException}, as the refs have already been updated
	 * and the exit code of the post-receive hook has no effect.
	 */
	protected internal override void HandleError(string message, ProcessResult result) {
		// Do nothing as the exit code of the post-receive hook has no effect.
	}
}
