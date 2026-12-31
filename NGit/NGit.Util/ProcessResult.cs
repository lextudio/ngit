/*
 * Copyright (C) 2014 Obeo. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>Describes the result of running an external process.</summary>
public class ProcessResult {
	/// <summary>Status of a process' execution.</summary>
	public class Status : Sharpen.Enum {
		/// <summary>
		/// The script was found and launched properly. It may still have exited
		/// with a non-zero <c>exitCode</c>.
		/// </summary>
		[Sharpen.JavaName("OK")] public static readonly Status Ok = (Status)new Status().Init("OK", 0);

		/// <summary>The script was not found on disk and thus could not be launched.</summary>
		[Sharpen.JavaName("NOT_PRESENT")] public static readonly Status NotPresent = (Status)new Status().Init("NOT_PRESENT", 1);

		/// <summary>
		/// The script was found but could not be launched since it was not
		/// supported by the current <see cref="FS"/>.
		/// </summary>
		[Sharpen.JavaName("NOT_SUPPORTED")] public static readonly Status NotSupported = (Status)new Status().Init("NOT_SUPPORTED", 2);

		private static readonly Status[] values_ = { Ok, NotPresent, NotSupported };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}
	}

	/// <summary>The exit code of the process.</summary>
	private readonly int exitCode;

	/// <summary>Status of the process' execution.</summary>
	private readonly ProcessResult.Status status;

	/// <summary>
	/// Instantiates a process result with the given status and an exit code of
	/// <c>-1</c>.
	/// </summary>
	/// <param name="status">Status describing the execution of the external process.</param>
	public ProcessResult(ProcessResult.Status status) : this(-1, status) {
	}

	/// <summary>Constructor for ProcessResult.</summary>
	/// <param name="exitCode">Exit code of the process.</param>
	/// <param name="status">Status describing the execution of the external process.</param>
	public ProcessResult(int exitCode, ProcessResult.Status status) {
		this.exitCode = exitCode;
		this.status = status;
	}

	/// <summary>Get exit code of the process.</summary>
	/// <value>The exit code of the process.</value>
	public virtual int ExitCode => exitCode;

	/// <summary>Get the status of the process' execution.</summary>
	/// <returns>The status of the process' execution.</returns>
	public virtual ProcessResult.Status GetStatus() {
		return status;
	}

	/// <summary>Whether the execution occurred and resulted in an error</summary>
	/// <value>
	/// <c>true</c> if the execution occurred and resulted in a
	///         return code different from 0, <c>false</c> otherwise.
	/// </value>
	public virtual bool IsExecutedWithError => GetStatus() == ProcessResult.Status.Ok && ExitCode != 0;
}
