/*
 * Copyright (c) 2020, Google LLC  and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Logging;

using Sharpen;

/// <summary>Class to register a performance log record.</summary>
public class PerformanceLogRecord {
	/// <summary>Name of the recorded event.</summary>
	private string name;

	/// <summary>Duration of the recorded event in milliseconds.</summary>
	private long durationMs;

	/// <summary>Create a new performance log record for an event.</summary>
	/// <param name="name">name of the event.</param>
	/// <param name="durationMs">duration in milliseconds of the event.</param>
	public PerformanceLogRecord(string name, long durationMs) {
		this.name = name;
		this.durationMs = durationMs;
	}

	/// <summary>Get the name of the recorded event.</summary>
	/// <value>name of the recorded event.</value>
	public virtual string Name => name;

	/// <summary>Get the duration in milliseconds of the recorded event.</summary>
	/// <value>duration in milliseconds of the recorded event.</value>
	public virtual long DurationMs => durationMs;
}
