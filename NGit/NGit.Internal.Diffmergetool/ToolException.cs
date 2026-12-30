/*
 * Copyright (C) 2018-2021, Andre Bossert <andre.bossert@siemens.com>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Diffmergetool;

using Sharpen;
using FS = NGit.Util.FS;
using SystemReader = NGit.Util.SystemReader;

/*
 * Tool exception for differentiation.
 *
 */
public class ToolException : System.Exception {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(ToolException));

	private readonly FS.ExecutionResult result;

	private readonly bool commandExecutionError;

	/*
	 * Create tool exception
	 */
	public ToolException() : this(null, null, false) {
	}

	/*
	 * Create tool exception
	 *
	 * @param message
	 *            the exception message
	 */
	public ToolException(string message) : this(message, null, false) {
	}

	/*
	 * Create tool exception
	 *
	 * @param message
	 *            the exception message
	 * @param result
	 *            the execution result
	 * @param commandExecutionError
	 *            is command execution error happened ?
	 */
	public ToolException(string message, FS.ExecutionResult result, bool commandExecutionError) : base(message) {
		this.result = result;
		this.commandExecutionError = commandExecutionError;
	}

	/*
	 * Create tool exception
	 *
	 * @param message
	 *            the exception message
	 * @param cause
	 *            the cause for throw
	 */
	public ToolException(string message, System.Exception cause) : base(message, cause) {
		result = null;
		commandExecutionError = false;
	}

	/*
	 * Create tool exception
	 *
	 * @param cause
	 *            the cause for throw
	 */
	public ToolException(System.Exception cause) : base(Throwables.TextOf(cause), cause) {
		result = null;
		commandExecutionError = false;
	}

	/*
	 * Whether result is valid
	 *
	 * @return true if result is valid, false else
	 */
	public virtual bool IsResult() {
		return result != null;
	}

	/*
	 * Get execution result
	 *
	 * @return the execution result
	 */
	public virtual FS.ExecutionResult GetResult() {
		return result;
	}

	/*
	 * Whether execution failed with an error
	 *
	 * @return true if command execution error appears, false otherwise
	 */
	public virtual bool IsCommandExecutionError() {
		return commandExecutionError;
	}

	/*
	 * Get buffered stderr as a String
	 *
	 * @return the result Stderr
	 */
	public virtual string GetResultStderr() {
		if (result == null) {
			return "";
			//$NON-NLS-1$
		}
		try {
			return Strings.New(result.GetStderr().ToByteArray(), SystemReader.GetInstance().GetDefaultCharset());
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			LOG.Warn("Failed to retrieve standard error output", e);
			//$NON-NLS-1$
		}
		return "";
		//$NON-NLS-1$
	}

	/*
	 * Get buffered stdout as a String
	 *
	 * @return the result Stdout
	 */
	public virtual string GetResultStdout() {
		if (result == null) {
			return "";
			//$NON-NLS-1$
		}
		try {
			return Strings.New(result.GetStdout().ToByteArray(), SystemReader.GetInstance().GetDefaultCharset());
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			LOG.Warn("Failed to retrieve standard output", e);
			//$NON-NLS-1$
		}
		return "";
		//$NON-NLS-1$
	}
}
