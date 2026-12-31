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

/// <summary>
/// The <c>commit-msg</c> hook implementation. This hook is run before the
/// commit and can reject the commit. It passes one argument to the hook script,
/// which is the path to the COMMIT_MSG file, relative to the repository
/// workTree, or absolute if the file is outside the workTree.
/// </summary>
public class CommitMsgHook : GitHook<string> {
	/// <summary>Constant indicating the name of the commit-smg hook.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "commit-msg";

	//$NON-NLS-1$
	/// <summary>The commit message.</summary>
	private string commitMessage;

	/// <summary>Constructor for CommitMsgHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <remarks>This constructor will use the default error stream.</remarks>
	protected internal CommitMsgHook(global::NGit.Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/// <summary>Constructor for CommitMsgHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal CommitMsgHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override string Call() {
		if (commitMessage == null) {
			throw new System.InvalidOperationException();
		}
		if (CanRun()) {
			Repository.WriteCommitEditMsg(commitMessage);
			DoRun();
			commitMessage = Repository.ReadCommitEditMsg();
		}
		return commitMessage;
	}

	/// <returns>
	/// <c>true</c> if and only if the path to the message commit file
	///         is not null (which would happen in a bare repository) and the
	///         commit message is also not null.
	/// </returns>
	private bool CanRun() {
		return CommitEditMessageFilePath != null && commitMessage != null;
	}

	public override string HookName => Name;

	/// <summary>
	/// This hook receives one parameter, which is the path to the file holding
	/// the current commit-msg, relative to the repository's work tree, or
	/// absolute if the file is outside the work tree.
	/// </summary>
	protected internal override string[] Parameters => new string[] { CommitEditMessageFilePath };

	/// <summary>
	/// The path to the commit edit message file relative to the
	///         repository's work tree (absolute if outside of it), or null if
	///         the repository is bare.
	/// </summary>
	/// <value>
	/// The path to the commit edit message file relative to the
	///         repository's work tree (absolute if outside of it), or null if
	///         the repository is bare.
	/// </value>
	private string CommitEditMessageFilePath => GitHook.GetCommitEditMessageFilePath(Repository);

	/// <summary>
	/// It is mandatory to call this method with a non-null value before actually
	/// calling the hook.
	/// </summary>
	/// <param name="commitMessage">The commit message before the hook has run.</param>
	/// <returns><c>this</c> for convenience.</returns>
	public virtual CommitMsgHook SetCommitMessage(string commitMessage) {
		this.commitMessage = commitMessage;
		return this;
	}
}
