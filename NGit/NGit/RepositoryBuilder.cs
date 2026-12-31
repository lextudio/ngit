/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using FileRepositoryBuilder = NGit.Storage.File.FileRepositoryBuilder;

/// <summary>Base class to support constructing a <see cref="Repository"/>.</summary>
/// <seealso cref="FileRepositoryBuilder"/>
/// <remarks>
/// <para>
/// Applications must set one of <see cref="BaseRepositoryBuilder.SetGitDir"/> or
/// <see cref="BaseRepositoryBuilder.SetWorkTree"/>, or use <see cref="BaseRepositoryBuilder.ReadEnvironment"/> or
/// <see cref="BaseRepositoryBuilder.FindGitDir"/> in order to configure the minimum property set
/// necessary to open a repository.
/// </para><para>
/// Single repository applications trying to be compatible with other Git
/// implementations are encouraged to use a model such as:
///
/// <code>
/// new RepositoryBuilder() //
/// 		.setGitDir(gitDirArgument) // --git-dir if supplied, no-op if null
/// 		.readEnviroment() // scan environment GIT_* variables
/// 		.findGitDir() // scan up the file system tree
/// 		.build()
/// </code></para>
/// </remarks>
public class RepositoryBuilder : BaseRepositoryBuilder {
}
