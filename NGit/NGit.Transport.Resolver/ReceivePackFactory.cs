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

/// <summary>
/// Create and configure <see cref="ReceivePack"/> service
/// instance.
/// </summary>
/// <typeparam name="C">type of connection</typeparam>
[Sharpen.JavaName("ReceivePackFactory")]
public interface IReceivePackFactory<C> {
	/// <summary>Create and configure a new ReceivePack instance for a repository.</summary>
	/// <param name="req">
	/// current request, in case information from the request may help
	///            configure the ReceivePack instance.
	/// </param>
	/// <param name="db">the repository the receive would write into.</param>
	/// <returns>the newly configured ReceivePack instance, must not be null.</returns>
	/// <exception cref="ServiceNotEnabledException">
	/// this factory refuses to create the instance because it is not
	///             allowed on the target repository, by any user.
	/// </exception>
	/// <exception cref="ServiceNotAuthorizedException">
	/// this factory refuses to create the instance for this HTTP
	///             request and repository, such as due to a permission error.
	/// </exception>
	ReceivePack Create(C req, Repository db);
}

public static class IReceivePackFactory {
	/// <summary>A factory disabling the ReceivePack service for all repositories</summary>
	[Sharpen.JavaName("DISABLED")] public static readonly IReceivePackFactory<object> Disabled = new ReceivePackFactoryLambda<object>((req, db) => {
		throw new ServiceNotEnabledException();
	});
}

public sealed class ReceivePackFactoryLambda<C>(System.Func<C, Repository, ReceivePack> body) : IReceivePackFactory<C> {
	public ReceivePack Create(C a0, Repository a1) {
		return body(a0, a1);
	}
}
