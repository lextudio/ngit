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

/*
 * Factory class for instantiating supported hooks.
 *
 * @since 4.0
 */
public class Hooks {
	/*
	 * Create pre-commit hook for the given repository with the default error
	 * stream
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @return The pre-commit hook for the given repository.
	 */
	public static PreCommitHook PreCommit(Repository repo, PrintStream outputStream) {
		return new PreCommitHook(repo, outputStream);
	}

	/*
	 * Create pre-commit hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The pre-commit hook for the given repository.
	 * @since 5.6
	 */
	public static PreCommitHook PreCommit(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PreCommitHook(repo, outputStream, errorStream);
	}

	/*
	 * Create post-commit hook for the given repository with the default error
	 * stream
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @return The post-commit hook for the given repository.
	 * @since 4.5
	 */
	public static PostCommitHook PostCommit(Repository repo, PrintStream outputStream) {
		return new PostCommitHook(repo, outputStream);
	}

	/*
	 * Create post-commit hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The pre-commit hook for the given repository.
	 * @since 5.6
	 */
	public static PostCommitHook PostCommit(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PostCommitHook(repo, outputStream, errorStream);
	}

	/*
	 * Create prepare-commit-msg hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The prepare-commit-msg hook for the given repository.
	 * @since 8.1
	 */
	public static PrepareCommitMsgHook PrepareCommitMsg(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PrepareCommitMsgHook(repo, outputStream, errorStream);
	}

	/*
	 * Create commit-msg hook for the given repository with the default error
	 * stream
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @return The commit-msg hook for the given repository.
	 */
	public static CommitMsgHook CommitMsg(Repository repo, PrintStream outputStream) {
		return new CommitMsgHook(repo, outputStream);
	}

	/*
	 * Create commit-msg hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The pre-commit hook for the given repository.
	 * @since 5.6
	 */
	public static CommitMsgHook CommitMsg(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new CommitMsgHook(repo, outputStream, errorStream);
	}

	/*
	 * Create pre-push hook for the given repository with the default error
	 * stream
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @return The pre-push hook for the given repository.
	 * @since 4.2
	 */
	public static PrePushHook PrePush(Repository repo, PrintStream outputStream) {
		if (LfsFactory.GetInstance().IsAvailable()) {
			PrePushHook hook = LfsFactory.GetInstance().GetPrePushHook(repo, outputStream);
			if (hook != null) {
				if (hook.IsNativeHookPresent()) {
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

	/*
	 * Create pre-push hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The pre-push hook for the given repository.
	 * @since 5.6
	 */
	public static PrePushHook PrePush(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		if (LfsFactory.GetInstance().IsAvailable()) {
			PrePushHook hook = LfsFactory.GetInstance().GetPrePushHook(repo, outputStream, errorStream);
			if (hook != null) {
				if (hook.IsNativeHookPresent()) {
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

	/*
	 * Create post-receive hook for the given repository
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 * @param outputStream
	 *            The output stream, or {@code null} to use {@code System.out}
	 * @param errorStream
	 *            The error stream, or {@code null} to use {@code System.err}
	 * @return The post-receive hook for the given repository.
	 * @since 8.0
	 */
	public static PostReceiveHook PostReceive(Repository repo, PrintStream outputStream, PrintStream errorStream) {
		return new PostReceiveHook(repo, outputStream, errorStream);
	}
}
