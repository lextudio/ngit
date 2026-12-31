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
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using Repository = NGit.Repository;

/// <summary>Factory class for instantiating supported hooks.</summary>
public class Hooks {
	/// <summary>
	/// Create pre-commit hook for the given repository with the default error
	/// stream
	/// </summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <returns>The pre-commit hook for the given repository.</returns>
	public static PreCommitHook PreCommit(Repository repo, PrintStream outputStream) {
		return new PreCommitHook(repo, outputStream);
	}

	/// <summary>Create pre-commit hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The pre-commit hook for the given repository.</returns>
	public static PreCommitHook PreCommit(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PreCommitHook(repo, outputStream, errorStream);
	}

	/// <summary>
	/// Create post-commit hook for the given repository with the default error
	/// stream
	/// </summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <returns>The post-commit hook for the given repository.</returns>
	public static PostCommitHook PostCommit(Repository repo, PrintStream outputStream) {
		return new PostCommitHook(repo, outputStream);
	}

	/// <summary>Create post-commit hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The pre-commit hook for the given repository.</returns>
	public static PostCommitHook PostCommit(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PostCommitHook(repo, outputStream, errorStream);
	}

	/// <summary>Create prepare-commit-msg hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The prepare-commit-msg hook for the given repository.</returns>
	public static PrepareCommitMsgHook PrepareCommitMsg(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PrepareCommitMsgHook(repo, outputStream, errorStream);
	}

	/// <summary>
	/// Create commit-msg hook for the given repository with the default error
	/// stream
	/// </summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <returns>The commit-msg hook for the given repository.</returns>
	public static CommitMsgHook CommitMsg(Repository repo, PrintStream outputStream) {
		return new CommitMsgHook(repo, outputStream);
	}

	/// <summary>Create commit-msg hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The pre-commit hook for the given repository.</returns>
	public static CommitMsgHook CommitMsg(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new CommitMsgHook(repo, outputStream, errorStream);
	}

	/// <summary>
	/// Create pre-push hook for the given repository with the default error
	/// stream
	/// </summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <returns>The pre-push hook for the given repository.</returns>
	public static PrePushHook PrePush(Repository repo, PrintStream outputStream) {
		if (LfsFactory.GetInstance().IsAvailable) {
			PrePushHook hook = LfsFactory.GetInstance().GetPrePushHook(repo, outputStream);
			if (hook != null) {
				if (hook.IsNativeHookPresent) {
					PrintStream ps = outputStream;
					if (ps == null) {
						ps = JavaSystem.@out;
					}
					ps.Println(MessageFormat.Format(JGitText.Get().lfsHookConflict, repo));
				}
				return hook;
			}
		}
		return new PrePushHook(repo, outputStream);
	}

	/// <summary>Create pre-push hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The pre-push hook for the given repository.</returns>
	public static PrePushHook PrePush(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		if (LfsFactory.GetInstance().IsAvailable) {
			PrePushHook hook = LfsFactory.GetInstance().GetPrePushHook(repo, outputStream, errorStream);
			if (hook != null) {
				if (hook.IsNativeHookPresent) {
					PrintStream ps = outputStream;
					if (ps == null) {
						ps = JavaSystem.@out;
					}
					ps.Println(MessageFormat.Format(JGitText.Get().lfsHookConflict, repo));
				}
				return hook;
			}
		}
		return new PrePushHook(repo, outputStream, errorStream);
	}

	/// <summary>Create post-receive hook for the given repository</summary>
	/// <param name="repo">a <see cref="Repository"/> object.</param>
	/// <param name="outputStream">The output stream, or <c>null</c> to use <c>System.out</c></param>
	/// <param name="errorStream">The error stream, or <c>null</c> to use <c>System.err</c></param>
	/// <returns>The post-receive hook for the given repository.</returns>
	public static PostReceiveHook PostReceive(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PostReceiveHook(repo, outputStream, errorStream);
	}
}
