/*
 * Copyright (C) 2016, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;

/// <summary>
/// An abstraction for JGit's builtin implementations for hooks and filters.
/// Instead of spawning an external processes to start a filter/hook and to pump
/// data from/to stdin/stdout these builtin commmands may be used. They are
/// constructed by <see cref="IFilterCommandFactory"/>.
/// </summary>
public abstract class FilterCommand {
	/// <summary>The <c>InputStream</c> this command should read from</summary>
	protected internal InputStream @in;

	/// <summary>The <c>OutputStream</c> this command should write to</summary>
	protected internal OutputStream @out;

	/// <summary>Constructor for FilterCommand</summary>
	/// <param name="in">The <c>java.io.InputStream</c> this command should read from</param>
	/// <param name="out">The <c>java.io.OutputStream</c> this command should write to</param>
	/// <remarks>
	/// FilterCommand implementors are required to manage the in and out streams
	/// (close on success and/or exception).
	/// </remarks>
	public FilterCommand(InputStream @in, OutputStream @out) {
		this.@in = @in;
		this.@out = @out;
	}

	/// <summary>
	/// Execute the command. The command is supposed to read data from
	/// <see cref="FilterCommand.@in"/> and to write the result to <see cref="FilterCommand.@out"/>. It returns the
	/// number of bytes it read from <see cref="FilterCommand.@in"/>. It should be called in a loop
	/// until it returns -1 signaling that the <c>java.io.InputStream</c> is
	/// completely processed.
	/// </summary>
	/// <returns>
	/// the number of bytes read from the <c>java.io.InputStream</c> or
	///         -1. -1 means that the <c>java.io.InputStream</c> is completely
	///         processed.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// when <see cref="System.IO.IOException"/> occurred while reading from
	///             <see cref="FilterCommand.@in"/> or writing to <see cref="FilterCommand.@out"/>
	/// </exception>
	/// <remarks>
	/// On successful completion (return -1) or on Exception, the streams
	/// <see cref="FilterCommand.@in"/> and <see cref="FilterCommand.@out"/> are closed by the implementation.
	/// </remarks>
	public abstract int Run();
}
