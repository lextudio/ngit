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
using AttributesNode = NGit.Attributes.AttributesNode;
using AttributesNodeProvider = NGit.Attributes.AttributesNodeProvider;
using AttributesRule = NGit.Attributes.AttributesRule;
using Constants = NGit.Constants;
using JGitText = NGit.Internal.JGitText;
using RefUpdate = NGit.RefUpdate;
using ReflogReader = NGit.ReflogReader;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;

/*
 * A Git repository on a DFS.
 */
public abstract class DfsRepository : Repository {
	private readonly DfsConfig config;

	private readonly DfsRepositoryDescription description;

	/*
	 * Initialize a DFS repository.
	 *
	 * @param builder
	 *            description of the repository.
	 */
	protected internal DfsRepository(DfsRepositoryBuilder builder) : base(builder) {
		this.config = new DfsConfig();
		this.description = builder.GetRepositoryDescription();
	}

	public abstract override DfsObjDatabase GetObjectDatabase();

	/*
	 * Get the description of this repository.
	 *
	 * @return the description of this repository.
	 */
	public virtual DfsRepositoryDescription GetDescription() {
		return description;
	}

	/*
	 * Check if the repository already exists.
	 *
	 * @return true if the repository exists; false if it is new.
	 * @throws java.io.IOException
	 *             the repository cannot be checked.
	 */
	public virtual bool Exists() {
		if (GetRefDatabase() is DfsRefDatabase) {
			return ((DfsRefDatabase)GetRefDatabase()).Exists();
		}
		return true;
	}

	public override void Create(bool bare) {
		if (Exists()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().repositoryAlreadyExists, ""));
		}
		//$NON-NLS-1$
		string master = Constants.R_HEADS + Constants.MASTER;
		RefUpdate.Result result = UpdateRef(Constants.HEAD, true).Link(master);
		if (result != RefUpdate.Result.NEW) {
			throw new System.IO.IOException(result.Name());
		}
	}

	public override StoredConfig GetConfig() {
		return config;
	}

	public override string GetIdentifier() {
		return GetDescription().GetRepositoryName();
	}

	public override void ScanForRepoChanges() {
		GetRefDatabase().Refresh();
		GetObjectDatabase().ClearCache();
	}

	public override void NotifyIndexChanged(bool @internal) {
		// Do not send notifications.
		// There is no index, as there is no working tree.
	}

	public override ReflogReader GetReflogReader(string refName) {
		throw new System.NotSupportedException();
	}

	public override AttributesNodeProvider CreateAttributesNodeProvider() {
		// TODO Check if the implementation used in FileRepository can be used
		// for this kind of repository
		return new DfsRepository.EmptyAttributesNodeProvider();
	}

	internal class EmptyAttributesNodeProvider : AttributesNodeProvider {
		internal DfsRepository.EmptyAttributesNodeProvider.EmptyAttributesNode emptyAttributesNode = new DfsRepository.EmptyAttributesNodeProvider.EmptyAttributesNode();

		public virtual AttributesNode GetInfoAttributesNode() {
			return emptyAttributesNode;
		}

		public virtual AttributesNode GetGlobalAttributesNode() {
			return emptyAttributesNode;
		}

		internal class EmptyAttributesNode : AttributesNode {
			public EmptyAttributesNode() : base(Collections.EmptyList<AttributesRule>()) {
			}

			public override void Parse(InputStream @in) {
				// Do nothing
			}
		}
	}
}
