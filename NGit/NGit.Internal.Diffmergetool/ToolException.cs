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

/// <summary>Tool exception for differentiation.</summary>
public class ToolException : System.Exception {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(ToolException));

	private readonly FS.ExecutionResult result;

	private readonly bool commandExecutionError;

	/// <summary>Create tool exception</summary>
	public ToolException() : this(null, null, false) {
	}

	/// <summary>Create tool exception</summary>
	/// <param name="message">the exception message</param>
	public ToolException(string message) : this(message, null, false) {
	}

	/// <summary>Create tool exception</summary>
	/// <param name="message">the exception message</param>
	/// <param name="result">the execution result</param>
	/// <param name="commandExecutionError">is command execution error happened ?</param>
	public ToolException(string message, FS.ExecutionResult result, bool commandExecutionError) : base(message) {
		this.result = result;
		this.commandExecutionError = commandExecutionError;
	}

	/// <summary>Create tool exception</summary>
	/// <param name="message">the exception message</param>
	/// <param name="cause">the cause for throw</param>
	public ToolException(string message, System.Exception cause) : base(message, cause) {
		result = null;
		commandExecutionError = false;
	}

	/// <summary>Create tool exception</summary>
	/// <param name="cause">the cause for throw</param>
	public ToolException(System.Exception cause) : base(Throwables.TextOf(cause), cause) {
		result = null;
		commandExecutionError = false;
	}

	/// <summary>Whether result is valid</summary>
	/// <value>true if result is valid, false else</value>
	public virtual bool IsResult => result != null;

	/// <summary>Get execution result</summary>
	/// <value>the execution result</value>
	public virtual FS.ExecutionResult Result => result;

	/// <summary>Whether execution failed with an error</summary>
	/// <value>true if command execution error appears, false otherwise</value>
	public virtual bool IsCommandExecutionError => commandExecutionError;

	/// <summary>Get buffered stderr as a String</summary>
	/// <value>the result Stderr</value>
	public virtual string ResultStderr {
		get {
			if (result == null) {
				return "";
				//$NON-NLS-1$
			}
			try {
				return Strings.New(result.Stderr.ToByteArray(), SystemReader.GetInstance().DefaultCharset);
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				Log.Warn("Failed to retrieve standard error output", e);
				//$NON-NLS-1$
			}
			return "";
			//$NON-NLS-1$
		}
	}

	/// <summary>Get buffered stdout as a String</summary>
	/// <value>the result Stdout</value>
	public virtual string ResultStdout {
		get {
			if (result == null) {
				return "";
				//$NON-NLS-1$
			}
			try {
				return Strings.New(result.Stdout.ToByteArray(), SystemReader.GetInstance().DefaultCharset);
			}
			catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
				Log.Warn("Failed to retrieve standard output", e);
				//$NON-NLS-1$
			}
			return "";
			//$NON-NLS-1$
		}
	}
}
