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

/// <summary>A description of a Git repository on a DFS.</summary>
public class DfsRepositoryDescription {
	private readonly string repositoryName;

	/// <summary>Initialize a new, empty repository description.</summary>
	public DfsRepositoryDescription() : this(null) {
	}

	/// <summary>Initialize a new repository description.</summary>
	/// <param name="repositoryName">the name of the repository.</param>
	public DfsRepositoryDescription(string repositoryName) {
		this.repositoryName = repositoryName;
	}

	/// <summary>Get the name of the repository.</summary>
	/// <value>the name of the repository.</value>
	public virtual string RepositoryName => repositoryName;

	public override int GetHashCode() {
		if (RepositoryName != null) {
			return RepositoryName.GetHashCode();
		}
		return JavaSystem.IdentityHashCode(this);
	}

	public override bool Equals(object b) {
		if (b is DfsRepositoryDescription) {
			string name = RepositoryName;
			string otherName = ((DfsRepositoryDescription)b).RepositoryName;
			return name != null ? name.Equals(otherName) : (object)this == (object)b;
		}
		return false;
	}

	public override string ToString() {
		return "DfsRepositoryDescription[" + RepositoryName + "]";
	}
}
