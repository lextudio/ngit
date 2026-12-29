/*
 * Copyright (C) 2009-2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport.Resolver;

using Sharpen;
using Repository = NGit.Repository;
using UploadPack = NGit.Transport.UploadPack;

/*
 * Create and configure {@link org.eclipse.jgit.transport.UploadPack} service
 * instance.
 *
 * @param <C>
 *            the connection type
 */
public interface UploadPackFactory<C> {
	/*
	 * Create and configure a new UploadPack instance for a repository.
	 *
	 * @param req
	 *            current request, in case information from the request may help
	 *            configure the UploadPack instance.
	 * @param db
	 *            the repository the upload would read from.
	 * @return the newly configured UploadPack instance, must not be null.
	 * @throws ServiceNotEnabledException
	 *             this factory refuses to create the instance because it is not
	 *             allowed on the target repository, by any user.
	 * @throws ServiceNotAuthorizedException
	 *             this factory refuses to create the instance for this HTTP
	 *             request and repository, such as due to a permission error.
	 */
	UploadPack Create(C req, Repository db);
}

public static class UploadPackFactory {
	/*
	 * A factory disabling the UploadPack service for all repositories.
	 */
	public static readonly UploadPackFactory<object> DISABLED = new UploadPackFactoryLambda<object>((req, db) => {
		throw new ServiceNotEnabledException();
	});
}

public sealed class UploadPackFactoryLambda<C>(System.Func<C, Repository, UploadPack> body) : UploadPackFactory<C> {
	public UploadPack Create(C a0, Repository a1) {
		return body(a0, a1);
	}
}
