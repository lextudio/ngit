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

/*
 * Constructs a {@link org.eclipse.jgit.internal.storage.dfs.DfsRepository}.
 */
public abstract class DfsRepositoryBuilder : BaseRepositoryBuilder {
	private DfsReaderOptions readerOptions;

	private DfsRepositoryDescription repoDesc;

	/*
	 * Get options used by readers accessing the repository.
	 *
	 * @return options used by readers accessing the repository.
	 */
	public virtual DfsReaderOptions GetReaderOptions() {
		return readerOptions;
	}

	/*
	 * Set the reader options.
	 *
	 * @param opt
	 *            new reader options object.
	 * @return {@code this}
	 */
	public virtual DfsRepositoryBuilder SetReaderOptions(DfsReaderOptions opt) {
		readerOptions = opt;
		return this;
	}

	/*
	 * Get the description of the repository.
	 *
	 * @return the description of the repository.
	 */
	public virtual DfsRepositoryDescription GetRepositoryDescription() {
		return repoDesc;
	}

	/*
	 * Set the repository description.
	 *
	 * @param desc
	 *            new repository description object.
	 * @return {@code this}
	 */
	public virtual DfsRepositoryBuilder SetRepositoryDescription(DfsRepositoryDescription desc) {
		repoDesc = desc;
		return this;
	}

	public override DfsRepositoryBuilder Setup() {
		base.Setup();
		if (GetReaderOptions() == null) {
			SetReaderOptions(new DfsReaderOptions());
		}
		if (GetRepositoryDescription() == null) {
			SetRepositoryDescription(new DfsRepositoryDescription());
		}
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Create a repository matching the configuration in this builder.
	 * <p>
	 * If an option was not set, the build method will try to default the option
	 * based on other options. If insufficient information is available, an
	 * exception is thrown to the caller.
	 */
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
