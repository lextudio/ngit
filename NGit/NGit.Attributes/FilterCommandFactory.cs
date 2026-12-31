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
using Repository = NGit.Repository;

/// <summary>
/// The factory responsible for creating instances of
/// <see cref="FilterCommand"/>.
/// </summary>
[Sharpen.JavaName("FilterCommandFactory")]
public interface IFilterCommandFactory {
	/// <summary>Create a new <see cref="FilterCommand"/>.</summary>
	/// <param name="db">the repository this command should work on</param>
	/// <param name="in">the <c>java.io.InputStream</c> this command should read from</param>
	/// <param name="out">the <c>java.io.OutputStream</c> this command should write to</param>
	/// <returns>the created <see cref="FilterCommand"/></returns>
	/// <exception cref="System.IO.IOException">
	/// thrown when the command constructor throws an
	///             java.io.IOException
	/// </exception>
	FilterCommand Create(Repository db, InputStream @in, OutputStream @out);
}

public sealed class FilterCommandFactoryLambda(System.Func<Repository, InputStream, OutputStream, FilterCommand> body) : IFilterCommandFactory {
	public FilterCommand Create(Repository a0, InputStream a1, OutputStream a2) {
		return body(a0, a1, a2);
	}
}
