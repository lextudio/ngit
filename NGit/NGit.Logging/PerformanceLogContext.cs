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

/// <summary>Singleton that collects performance logs.</summary>
public class PerformanceLogContext {
	/// <summary>Singleton instance that stores the statistics.</summary>
	[Sharpen.JavaName("INSTANCE")] private static readonly PerformanceLogContext Instance = new PerformanceLogContext();

	/// <summary>List that stores events as performance logs.</summary>
	private static readonly ThreadLocal<List<PerformanceLogRecord>> eventRecords = ThreadLocal.WithInitial<List<PerformanceLogRecord>>(new SupplierLambda<List<PerformanceLogRecord>>(() => new ArrayList<PerformanceLogRecord>()));

	private PerformanceLogContext() {
	}

	/// <summary>Get the instance of the context.</summary>
	/// <returns>instance of performance log context.</returns>
	public static PerformanceLogContext GetInstance() {
		return Instance;
	}

	/// <summary>Get the unmodifiable list of events as performance records.</summary>
	/// <value>unmodifiable list of events as performance logs.</value>
	public virtual List<PerformanceLogRecord> EventRecords => Collections.UnmodifiableList<PerformanceLogRecord>(eventRecords.Get());

	/// <summary>Adds a performance log record to the current list of events.</summary>
	/// <param name="record">performance log record that is going to be added.</param>
	public virtual void AddEvent(PerformanceLogRecord record) {
		eventRecords.Get().Add(record);
	}

	/// <summary>Removes all of the existing records from the current list of events.</summary>
	public virtual void CleanEvents() {
		eventRecords.Remove();
	}
}
