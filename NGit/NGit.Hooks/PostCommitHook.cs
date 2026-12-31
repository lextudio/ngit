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
using AbortedByHookException = NGit.Api.Errors.AbortedByHookException;
using ProcessResult = NGit.Util.ProcessResult;

/// <summary>
/// The <c>post-commit</c> hook implementation. This hook is run after the
/// commit was successfully executed.
/// </summary>
public class PostCommitHook : GitHook<object> {
	/// <summary>The post-commit hook name.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "post-commit";

	//$NON-NLS-1$
	/// <summary>Constructor for PostCommitHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <remarks>This constructor will use the default error stream.</remarks>
	protected internal PostCommitHook(global::NGit.Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/// <summary>Constructor for PostCommitHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal PostCommitHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override object Call() {
		DoRun();
		return null;
	}

	public override string HookName => Name;

	/// <summary>
	/// Overwrites the default implementation to never throw an
	/// <see cref="AbortedByHookException"/>, as the commit has already been done and
	/// the exit code of the post-commit hook has no effect.
	/// </summary>
	protected internal override void HandleError(string message, ProcessResult result) {
		// Do nothing as the exit code of the post-commit hook has no effect.
	}
}
