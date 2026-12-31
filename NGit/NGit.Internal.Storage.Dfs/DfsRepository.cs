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
using AttributesRule = NGit.Attributes.AttributesRule;
using Constants = NGit.Constants;
using IAttributesNodeProvider = NGit.Attributes.IAttributesNodeProvider;
using IReflogReader = NGit.IReflogReader;
using JGitText = NGit.Internal.JGitText;
using RefUpdate = NGit.RefUpdate;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;

/// <summary>A Git repository on a DFS.</summary>
public abstract class DfsRepository : Repository {
	private readonly DfsConfig config;

	private readonly DfsRepositoryDescription description;

	/// <summary>Initialize a DFS repository.</summary>
	/// <param name="builder">description of the repository.</param>
	protected internal DfsRepository(DfsRepositoryBuilder builder) : base(builder) {
		this.config = new DfsConfig();
		this.description = builder.RepositoryDescription;
	}

	public abstract override DfsObjDatabase ObjectDatabase { get; }

	/// <summary>Get the description of this repository.</summary>
	/// <value>the description of this repository.</value>
	public virtual DfsRepositoryDescription Description => description;

	/// <summary>Check if the repository already exists.</summary>
	/// <returns>true if the repository exists; false if it is new.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be checked.</exception>
	public virtual bool Exists() {
		if (RefDatabase is DfsRefDatabase) {
			return ((DfsRefDatabase)RefDatabase).Exists();
		}
		return true;
	}

	public override void Create(bool bare) {
		if (Exists()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().repositoryAlreadyExists, ""));
		}
		//$NON-NLS-1$
		string master = Constants.RHeads + Constants.Master;
		RefUpdate.Result result = UpdateRef(Constants.Head, true).Link(master);
		if (result != RefUpdate.Result.New) {
			throw new System.IO.IOException(result.Name());
		}
	}

	public override StoredConfig GetConfig() {
		return config;
	}

	public override string Identifier => Description.RepositoryName;

	public override void ScanForRepoChanges() {
		RefDatabase.Refresh();
		ObjectDatabase.ClearCache();
	}

	public override void NotifyIndexChanged(bool @internal) {
		// Do not send notifications.
		// There is no index, as there is no working tree.
	}

	public override IReflogReader GetReflogReader(string refName) {
		throw new System.NotSupportedException();
	}

	public override IAttributesNodeProvider CreateAttributesNodeProvider() {
		// TODO Check if the implementation used in FileRepository can be used
		// for this kind of repository
		return new DfsRepository.EmptyAttributesNodeProvider();
	}

	internal class EmptyAttributesNodeProvider : IAttributesNodeProvider {
		internal DfsRepository.EmptyAttributesNodeProvider.EmptyAttributesNode emptyAttributesNode = new DfsRepository.EmptyAttributesNodeProvider.EmptyAttributesNode();

		public virtual AttributesNode InfoAttributesNode => emptyAttributesNode;

		public virtual AttributesNode GlobalAttributesNode => emptyAttributesNode;

		internal class EmptyAttributesNode : AttributesNode {
			public EmptyAttributesNode() : base(Collections.EmptyList<AttributesRule>()) {
			}

			public override void Parse(InputStream @in) {
				// Do nothing
			}
		}
	}
}
