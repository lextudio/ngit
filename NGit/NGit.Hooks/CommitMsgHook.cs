/*
 * Copyright (C) 2015 Obeo. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Hooks;

using Sharpen;
using Repository = NGit.Repository;

/*
 * The <code>commit-msg</code> hook implementation. This hook is run before the
 * commit and can reject the commit. It passes one argument to the hook script,
 * which is the path to the COMMIT_MSG file, relative to the repository
 * workTree, or absolute if the file is outside the workTree.
 *
 * @since 4.0
 */
public class CommitMsgHook : GitHook<string> {
	/*
	 * Constant indicating the name of the commit-smg hook.
	 */
	public const string NAME = "commit-msg";

	//$NON-NLS-1$
	/*
	 * The commit message.
	 */
	private string commitMessage;

	/*
	 * Constructor for CommitMsgHook
	 * <p>
	 * This constructor will use the default error stream.
	 * </p>
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 */
	protected internal CommitMsgHook(Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/*
	 * Constructor for CommitMsgHook
	 *
	 * @param repo
	 *            The repository
	 * @param outputStream
	 *            The output stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.out}.
	 * @param errorStream
	 *            The error stream the hook must use. {@code null} is allowed,
	 *            in which case the hook will use {@code System.err}.
	 * @since 5.6
	 */
	protected internal CommitMsgHook(Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override string Call() {
		if (commitMessage == null) {
			throw new System.InvalidOperationException();
		}
		if (CanRun()) {
			GetRepository().WriteCommitEditMsg(commitMessage);
			DoRun();
			commitMessage = GetRepository().ReadCommitEditMsg();
		}
		return commitMessage;
	}

	/*
	 * @return {@code true} if and only if the path to the message commit file
	 *         is not null (which would happen in a bare repository) and the
	 *         commit message is also not null.
	 */
	private bool CanRun() {
		return GetCommitEditMessageFilePath() != null && commitMessage != null;
	}

	public override string GetHookName() {
		return NAME;
	}

	/*
	 * {@inheritDoc}
	 *
	 * This hook receives one parameter, which is the path to the file holding
	 * the current commit-msg, relative to the repository's work tree, or
	 * absolute if the file is outside the work tree.
	 */
	protected internal override string[] GetParameters() {
		return new string[] { GetCommitEditMessageFilePath() };
	}

	/*
	 * @return The path to the commit edit message file relative to the
	 *         repository's work tree (absolute if outside of it), or null if
	 *         the repository is bare.
	 */
	private string GetCommitEditMessageFilePath() {
		return GitHook.GetCommitEditMessageFilePath(GetRepository());
	}

	/*
	 * It is mandatory to call this method with a non-null value before actually
	 * calling the hook.
	 *
	 * @param commitMessage
	 *            The commit message before the hook has run.
	 * @return {@code this} for convenience.
	 */
	public virtual CommitMsgHook SetCommitMessage(string commitMessage) {
		this.commitMessage = commitMessage;
		return this;
	}
}
