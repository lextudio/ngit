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

/*
 * A description of a Git repository on a DFS.
 */
public class DfsRepositoryDescription {
	private readonly string repositoryName;

	/*
	 * Initialize a new, empty repository description.
	 */
	public DfsRepositoryDescription() : this(null) {
	}

	/*
	 * Initialize a new repository description.
	 *
	 * @param repositoryName
	 *             the name of the repository.
	 */
	public DfsRepositoryDescription(string repositoryName) {
		this.repositoryName = repositoryName;
	}

	/*
	 * Get the name of the repository.
	 *
	 * @return the name of the repository.
	 */
	public virtual string GetRepositoryName() {
		return repositoryName;
	}

	public override int GetHashCode() {
		if (GetRepositoryName() != null) {
			return GetRepositoryName().GetHashCode();
		}
		return JavaSystem.IdentityHashCode(this);
	}

	public override bool Equals(object b) {
		if (b is DfsRepositoryDescription) {
			string name = GetRepositoryName();
			string otherName = ((DfsRepositoryDescription)b).GetRepositoryName();
			return name != null ? name.Equals(otherName) : (object)this == (object)b;
		}
		return false;
	}

	public override string ToString() {
		return "DfsRepositoryDescription[" + GetRepositoryName() + "]";
	}
}
