/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using JGitText = NGit.Internal.JGitText;

/// <summary>Constructs a <see cref="DfsRepository"/>.</summary>
public abstract class DfsRepositoryBuilder : BaseRepositoryBuilder {
	private DfsReaderOptions readerOptions;

	private DfsRepositoryDescription repoDesc;

	/// <summary>Get options used by readers accessing the repository.</summary>
	/// <value>options used by readers accessing the repository.</value>
	public virtual DfsReaderOptions ReaderOptions => readerOptions;

	/// <summary>Set the reader options.</summary>
	/// <param name="opt">new reader options object.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsRepositoryBuilder SetReaderOptions(DfsReaderOptions opt) {
		readerOptions = opt;
		return this;
	}

	/// <summary>Get the description of the repository.</summary>
	/// <value>the description of the repository.</value>
	public virtual DfsRepositoryDescription RepositoryDescription => repoDesc;

	/// <summary>Set the repository description.</summary>
	/// <param name="desc">new repository description object.</param>
	/// <returns><c>this</c></returns>
	public virtual DfsRepositoryBuilder SetRepositoryDescription(DfsRepositoryDescription desc) {
		repoDesc = desc;
		return this;
	}

	public override DfsRepositoryBuilder Setup() {
		base.Setup();
		if (ReaderOptions == null) {
			SetReaderOptions(new DfsReaderOptions());
		}
		if (RepositoryDescription == null) {
			SetRepositoryDescription(new DfsRepositoryDescription());
		}
		return this;
	}

	/// <summary>Create a repository matching the configuration in this builder.</summary>
	/// <remarks>
	/// If an option was not set, the build method will try to default the option
	/// based on other options. If insufficient information is available, an
	/// exception is thrown to the caller.
	/// </remarks>
	public abstract override DfsRepository Build();

	// We don't support local file IO and thus shouldn't permit these to set.
	public override DfsRepositoryBuilder SetGitDir(File gitDir) {
		if (gitDir != null) {
			throw new System.ArgumentException();
		}
		return this;
	}

	public override DfsRepositoryBuilder SetObjectDirectory(File objectDirectory) {
		if (objectDirectory != null) {
			throw new System.ArgumentException();
		}
		return this;
	}

	public override DfsRepositoryBuilder AddAlternateObjectDirectory(File other) {
		throw new System.NotSupportedException(JGitText.Get().unsupportedAlternates);
	}

	public override DfsRepositoryBuilder SetWorkTree(File workTree) {
		if (workTree != null) {
			throw new System.ArgumentException();
		}
		return this;
	}

	public override DfsRepositoryBuilder SetIndexFile(File indexFile) {
		if (indexFile != null) {
			throw new System.ArgumentException();
		}
		return this;
	}
}
