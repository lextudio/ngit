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

/*
 * Exception thrown when a hook returns a process result with a value different
 * from 0. It is up to the caller to decide whether this should block execution
 * or not.
 *
 * @since 4.0
 */
public class AbortedByHookException : GitAPIException {
	/*
	 * The hook that caused this exception.
	 */
	private readonly string hookName;

	/*
	 * The process result.
	 */
	private readonly int returnCode;

	/*
	 * The stderr output of the hook.
	 */
	private readonly string hookStdErr;

	/*
	 * Constructor for AbortedByHookException
	 *
	 * @param hookStdErr
	 *            The error details from the stderr output of the hook
	 * @param hookName
	 *            The name of the hook that interrupted the command, must not be
	 *            null.
	 * @param returnCode
	 *            The return code of the hook process that has been run.
	 */
	public AbortedByHookException(string hookStdErr, string hookName, int returnCode) : base(MessageFormat.Format(JGitText.Get().commandRejectedByHook, hookName, hookStdErr)) {
		this.hookStdErr = hookStdErr;
		this.hookName = hookName;
		this.returnCode = returnCode;
	}

	/*
	 * Get hook name
	 *
	 * @return the type of the hook that interrupted the git command.
	 */
	public virtual string GetHookName() {
		return hookName;
	}

	/*
	 * Get return code
	 *
	 * @return the hook process result.
	 */
	public virtual int GetReturnCode() {
		return returnCode;
	}

	/*
	 * Get the stderr output of the hook.
	 *
	 * @return A string containing the complete stderr output of the hook.
	 * @since 5.6
	 */
	public virtual string GetHookStdErr() {
		return hookStdErr;
	}
}
