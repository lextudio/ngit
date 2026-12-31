/*
 * Copyright (C) 2015 Obeo. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>
/// Exception thrown when a hook returns a process result with a value different
/// from 0. It is up to the caller to decide whether this should block execution
/// or not.
/// </summary>
public class AbortedByHookException : GitAPIException {
	/// <summary>The hook that caused this exception.</summary>
	private readonly string hookName;

	/// <summary>The process result.</summary>
	private readonly int returnCode;

	/// <summary>The stderr output of the hook.</summary>
	private readonly string hookStdErr;

	/// <summary>Constructor for AbortedByHookException</summary>
	/// <param name="hookStdErr">The error details from the stderr output of the hook</param>
	/// <param name="hookName">
	/// The name of the hook that interrupted the command, must not be
	///            null.
	/// </param>
	/// <param name="returnCode">The return code of the hook process that has been run.</param>
	public AbortedByHookException(string hookStdErr, string hookName, int returnCode) : base(MessageFormat.Format(JGitText.Get().commandRejectedByHook, hookName, hookStdErr)) {
		this.hookStdErr = hookStdErr;
		this.hookName = hookName;
		this.returnCode = returnCode;
	}

	/// <summary>Get hook name</summary>
	/// <value>the type of the hook that interrupted the git command.</value>
	public virtual string HookName => hookName;

	/// <summary>Get return code</summary>
	/// <value>the hook process result.</value>
	public virtual int ReturnCode => returnCode;

	/// <summary>Get the stderr output of the hook.</summary>
	/// <value>A string containing the complete stderr output of the hook.</value>
	public virtual string HookStdErr => hookStdErr;
}
