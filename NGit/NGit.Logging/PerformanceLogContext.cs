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

/*
 * Singleton that collects performance logs.
 *
 * @since 5.10
 */
public class PerformanceLogContext {
	/* Singleton instance that stores the statistics. */
	private static readonly PerformanceLogContext INSTANCE = new PerformanceLogContext();

	/* List that stores events as performance logs. */
	private static readonly ThreadLocal<List<PerformanceLogRecord>> eventRecords = ThreadLocal.WithInitial<List<PerformanceLogRecord>>(new SupplierLambda<List<PerformanceLogRecord>>(() => new ArrayList<PerformanceLogRecord>()));

	private PerformanceLogContext() {
	}

	/*
	 * Get the instance of the context.
	 *
	 * @return instance of performance log context.
	 */
	public static PerformanceLogContext GetInstance() {
		return INSTANCE;
	}

	/*
	 * Get the unmodifiable list of events as performance records.
	 *
	 * @return unmodifiable list of events as performance logs.
	 */
	public virtual List<PerformanceLogRecord> GetEventRecords() {
		return Collections.UnmodifiableList<PerformanceLogRecord>(eventRecords.Get());
	}

	/*
	 * Adds a performance log record to the current list of events.
	 *
	 * @param record
	 *            performance log record that is going to be added.
	 */
	public virtual void AddEvent(PerformanceLogRecord record) {
		eventRecords.Get().Add(record);
	}

	/*
	 * Removes all of the existing records from the current list of events.
	 */
	public virtual void CleanEvents() {
		eventRecords.Remove();
	}
}
