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
using ReceivePack = NGit.Transport.ReceivePack;
using Repository = NGit.Repository;

/*
 * Create and configure {@link org.eclipse.jgit.transport.ReceivePack} service
 * instance.
 *
 * @param <C>
 *            type of connection
 */
public interface ReceivePackFactory<C> {
	/*
	 * Create and configure a new ReceivePack instance for a repository.
	 *
	 * @param req
	 *            current request, in case information from the request may help
	 *            configure the ReceivePack instance.
	 * @param db
	 *            the repository the receive would write into.
	 * @return the newly configured ReceivePack instance, must not be null.
	 * @throws ServiceNotEnabledException
	 *             this factory refuses to create the instance because it is not
	 *             allowed on the target repository, by any user.
	 * @throws ServiceNotAuthorizedException
	 *             this factory refuses to create the instance for this HTTP
	 *             request and repository, such as due to a permission error.
	 */
	ReceivePack Create(C req, Repository db);
}

public static class ReceivePackFactory {
	/*
	 * A factory disabling the ReceivePack service for all repositories
	 */
	public static readonly ReceivePackFactory<object> DISABLED = new ReceivePackFactoryLambda<object>((req, db) => {
		throw new ServiceNotEnabledException();
	});
}

public sealed class ReceivePackFactoryLambda<C>(System.Func<C, Repository, ReceivePack> body) : ReceivePackFactory<C> {
	public ReceivePack Create(C a0, Repository a1) {
		return body(a0, a1);
	}
}
