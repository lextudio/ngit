/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Storage.File;

using Sharpen;
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using Repository = NGit.Repository;
using RepositoryNotFoundException = NGit.Errors.RepositoryNotFoundException;

/// <summary>Constructs a <see cref="FileRepository"/>.</summary>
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
/// new FileRepositoryBuilder() //
/// 		.setGitDir(gitDirArgument) // --git-dir if supplied, no-op if null
/// 		.readEnvironment() // scan environment GIT_* variables
/// 		.findGitDir() // scan up the file system tree
/// 		.build()
/// </code></para>
/// </remarks>
public class FileRepositoryBuilder : BaseRepositoryBuilder {
	/// <summary>Create a repository matching the configuration in this builder.</summary>
	/// <remarks>
	/// If an option was not set, the build method will try to default the option
	/// based on other options. If insufficient information is available, an
	/// exception is thrown to the caller.
	/// </remarks>
	public override Repository Build() {
		FileRepository repo = new FileRepository(Setup());
		if (IsMustExist && !repo.ObjectDatabase.Exists()) {
			throw new RepositoryNotFoundException(GitDir);
		}
		return repo;
	}

	/// <summary>
	/// Convenience factory method to construct a
	/// <see cref="FileRepository"/>.
	/// </summary>
	/// <param name="gitDir"><c>GIT_DIR</c>, the repository meta directory.</param>
	/// <returns>a repository matching this configuration.</returns>
	/// <exception cref="System.IO.IOException">
	/// the repository could not be accessed to configure the rest of
	///             the builder's parameters.
	/// </exception>
	public static Repository Create(File gitDir) {
		return (new FileRepositoryBuilder()).SetGitDir(gitDir).ReadEnvironment().Build();
	}
}
