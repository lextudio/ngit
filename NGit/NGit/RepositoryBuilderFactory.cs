/*
 * Copyright (c) 2019, Thomas Wolf <thomas.wolf@paranor.ch> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * http://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>A factory for <see cref="BaseRepositoryBuilder"/>s.</summary>
/// <remarks>
/// Note that a <see cref="BaseRepositoryBuilder"/> should be used only once to build a
/// repository. Otherwise subsequently built repositories may be built using
/// settings made for earlier built repositories.
/// </remarks>
[Sharpen.JavaName("RepositoryBuilderFactory")]
public interface IRepositoryBuilderFactory : Supplier<BaseRepositoryBuilder> {
}

public sealed class RepositoryBuilderFactoryLambda(System.Func<BaseRepositoryBuilder> body) : IRepositoryBuilderFactory {
	public BaseRepositoryBuilder Get() {
		return body();
	}
}
