/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Reftable;

using Sharpen;
using IReflogEntry = NGit.IReflogEntry;

/// <summary>
/// Iterator over logs inside a
/// <see cref="Reftable"/>.
/// </summary>
public abstract class LogCursor : AutoCloseable {
	/// <summary>Check if another log record is available.</summary>
	/// <returns><c>true</c> if there is another result.</returns>
	/// <exception cref="System.IO.IOException">logs cannot be read.</exception>
	public abstract bool Next();

	/// <summary>Get name of the current reference.</summary>
	/// <value>name of the current reference.</value>
	public abstract string RefName { get; }

	/// <summary>Get identifier of the transaction that created the log record.</summary>
	/// <value>identifier of the transaction that created the log record.</value>
	public abstract long UpdateIndex { get; }

	/// <summary>Get current log entry.</summary>
	/// <value>current log entry. Maybe null if we are producing deletions.</value>
	public abstract IReflogEntry ReflogEntry { get; }

	public abstract void Close();
}
