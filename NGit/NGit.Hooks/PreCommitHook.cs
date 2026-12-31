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
/// The <c>pre-commit</c> hook implementation. This hook is run before the
/// commit and can reject the commit.
/// </summary>
public class PreCommitHook : GitHook<object> {
	/// <summary>The pre-commit hook name.</summary>
	[Sharpen.JavaName("NAME")] public const string Name = "pre-commit";

	//$NON-NLS-1$
	/// <summary>Constructor for PreCommitHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <remarks>This constructor will use the default error stream.</remarks>
	protected internal PreCommitHook(global::NGit.Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/// <summary>Constructor for PreCommitHook</summary>
	/// <param name="repo">The repository</param>
	/// <param name="outputStream">
	/// The output stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.out</c>.
	/// </param>
	/// <param name="errorStream">
	/// The error stream the hook must use. <c>null</c> is allowed,
	///            in which case the hook will use <c>System.err</c>.
	/// </param>
	protected internal PreCommitHook(global::NGit.Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override object Call() {
		DoRun();
		return null;
	}

	public override string HookName => Name;
}
