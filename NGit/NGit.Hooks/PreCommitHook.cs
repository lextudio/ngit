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
 * The <code>pre-commit</code> hook implementation. This hook is run before the
 * commit and can reject the commit.
 *
 * @since 4.0
 */
public class PreCommitHook : GitHook<object> {
	/* The pre-commit hook name. */
	public const string NAME = "pre-commit";

	//$NON-NLS-1$
	/*
	 * Constructor for PreCommitHook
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
	protected internal PreCommitHook(Repository repo, PrintStream outputStream) : base(repo, outputStream) {
	}

	/*
	 * Constructor for PreCommitHook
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
	protected internal PreCommitHook(Repository repo, PrintStream outputStream, PrintStream errorStream) : base(repo, outputStream, errorStream) {
	}

	public override object Call() {
		DoRun();
		return null;
	}

	public override string GetHookName() {
		return NAME;
	}
}
