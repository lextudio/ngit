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

/// <summary>
/// Create and configure <see cref="UploadPack"/> service
/// instance.
/// </summary>
/// <typeparam name="C">the connection type</typeparam>
[Sharpen.JavaName("UploadPackFactory")]
public interface IUploadPackFactory<C> {
	/// <summary>Create and configure a new UploadPack instance for a repository.</summary>
	/// <param name="req">
	/// current request, in case information from the request may help
	///            configure the UploadPack instance.
	/// </param>
	/// <param name="db">the repository the upload would read from.</param>
	/// <returns>the newly configured UploadPack instance, must not be null.</returns>
	/// <exception cref="ServiceNotEnabledException">
	/// this factory refuses to create the instance because it is not
	///             allowed on the target repository, by any user.
	/// </exception>
	/// <exception cref="ServiceNotAuthorizedException">
	/// this factory refuses to create the instance for this HTTP
	///             request and repository, such as due to a permission error.
	/// </exception>
	UploadPack Create(C req, Repository db);
}

public static class IUploadPackFactory {
	/// <summary>A factory disabling the UploadPack service for all repositories.</summary>
	[Sharpen.JavaName("DISABLED")] public static readonly IUploadPackFactory<object> Disabled = new UploadPackFactoryLambda<object>((req, db) => {
		throw new ServiceNotEnabledException();
	});
}

public sealed class UploadPackFactoryLambda<C>(System.Func<C, Repository, UploadPack> body) : IUploadPackFactory<C> {
	public UploadPack Create(C a0, Repository a1) {
		return body(a0, a1);
	}
}
