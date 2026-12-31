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
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;
using ServiceMayNotContinueException = NGit.Transport.ServiceMayNotContinueException;

/// <summary>Locate a Git <see cref="Repository"/> by name from the URL.</summary>
/// <typeparam name="C">type of connection.</typeparam>
[Sharpen.JavaName("RepositoryResolver")]
public interface IRepositoryResolver<C> {
	/// <summary>Locate and open a reference to a <see cref="Repository"/>.</summary>
	/// <param name="req">
	/// the current request, may be used to inspect session state
	///            including cookies or user authentication.
	/// </param>
	/// <param name="name">name of the repository, as parsed out of the URL.</param>
	/// <returns>the opened repository instance, never null.</returns>
	/// <exception cref="RepositoryNotFoundException">
	/// the repository does not exist or the name is incorrectly
	///             formatted as a repository name.
	/// </exception>
	/// <exception cref="ServiceNotAuthorizedException">
	/// the repository may exist, but HTTP access is not allowed
	///             without authentication, i.e. this corresponds to an HTTP 401
	///             Unauthorized.
	/// </exception>
	/// <exception cref="ServiceNotEnabledException">
	/// the repository may exist, but HTTP access is not allowed on the
	///             target repository, for the current user.
	/// </exception>
	/// <exception cref="ServiceMayNotContinueException">
	/// the repository may exist, but HTTP access is not allowed for
	///             the current request. The exception message contains a detailed
	///             message that should be shown to the user.
	/// </exception>
	/// <remarks>The caller is responsible for closing the returned Repository.</remarks>
	Repository Open(C req, string name);
}

public static class IRepositoryResolver {
	/// <summary>Resolver configured to open nothing.</summary>
	[Sharpen.JavaName("NONE")] public static readonly IRepositoryResolver<object> None = new RepositoryResolverLambda<object>((req, name) => {
		throw new RepositoryNotFoundException(name);
	});
}

public sealed class RepositoryResolverLambda<C>(System.Func<C, string, Repository> body) : IRepositoryResolver<C> {
	public Repository Open(C a0, string a1) {
		return body(a0, a1);
	}
}
