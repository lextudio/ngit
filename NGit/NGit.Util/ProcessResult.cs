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

/*
 * Describes the result of running an external process.
 *
 * @since 3.7
 */
public class ProcessResult {
	/*
	 * Status of a process' execution.
	 */
	public class Status : Sharpen.Enum {
		/*
		 * The script was found and launched properly. It may still have exited
		 * with a non-zero {@link #exitCode}.
		 */
		public static readonly Status OK = (Status)new Status().Init("OK", 0);

		/* The script was not found on disk and thus could not be launched. */
		public static readonly Status NOT_PRESENT = (Status)new Status().Init("NOT_PRESENT", 1);

		/*
		 * The script was found but could not be launched since it was not
		 * supported by the current {@link FS}.
		 */
		public static readonly Status NOT_SUPPORTED = (Status)new Status().Init("NOT_SUPPORTED", 2);

		private static readonly Status[] values_ = { OK, NOT_PRESENT, NOT_SUPPORTED };

		public static Status[] Values() {
			return (Status[])values_.Clone();
		}

		public static Status ValueOf(string name) {
			return (Status)Sharpen.Enum.ValueOf(typeof(Status), name);
		}
	}

	/* The exit code of the process. */
	private readonly int exitCode;

	/* Status of the process' execution. */
	private readonly ProcessResult.Status status;

	/*
	 * Instantiates a process result with the given status and an exit code of
	 * <code>-1</code>.
	 *
	 * @param status
	 *            Status describing the execution of the external process.
	 */
	public ProcessResult(ProcessResult.Status status) : this(-1, status) {
	}

	/*
	 * <p>Constructor for ProcessResult.</p>
	 *
	 * @param exitCode
	 *            Exit code of the process.
	 * @param status
	 *            Status describing the execution of the external process.
	 */
	public ProcessResult(int exitCode, ProcessResult.Status status) {
		this.exitCode = exitCode;
		this.status = status;
	}

	/*
	 * Get exit code of the process.
	 *
	 * @return The exit code of the process.
	 */
	public virtual int GetExitCode() {
		return exitCode;
	}

	/*
	 * Get the status of the process' execution.
	 *
	 * @return The status of the process' execution.
	 */
	public virtual ProcessResult.Status GetStatus() {
		return status;
	}

	/*
	 * Whether the execution occurred and resulted in an error
	 *
	 * @return <code>true</code> if the execution occurred and resulted in a
	 *         return code different from 0, <code>false</code> otherwise.
	 * @since 4.0
	 */
	public virtual bool IsExecutedWithError() {
		return GetStatus() == ProcessResult.Status.OK && GetExitCode() != 0;
	}
}
