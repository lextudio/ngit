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

/*
 * The factory responsible for creating instances of
 * {@link org.eclipse.jgit.attributes.FilterCommand}.
 *
 * @since 4.6
 */
public interface FilterCommandFactory {
	/*
	 * Create a new {@link org.eclipse.jgit.attributes.FilterCommand}.
	 *
	 * @param db
	 *            the repository this command should work on
	 * @param in
	 *            the {@link java.io.InputStream} this command should read from
	 * @param out
	 *            the {@link java.io.OutputStream} this command should write to
	 * @return the created {@link org.eclipse.jgit.attributes.FilterCommand}
	 * @throws java.io.IOException
	 *             thrown when the command constructor throws an
	 *             java.io.IOException
	 */
	FilterCommand Create(Repository db, InputStream @in, OutputStream @out);
}

public sealed class FilterCommandFactoryLambda(System.Func<Repository, InputStream, OutputStream, FilterCommand> body) : FilterCommandFactory {
	public FilterCommand Create(Repository a0, InputStream a1, OutputStream a2) {
		return body(a0, a1, a2);
	}
}
