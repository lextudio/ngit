/*
 * Copyright (C) 2014, Arthur Daussy <arthur.daussy@obeo.fr>
 * Copyright (C) 2015, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AttributesNode = NGit.Attributes.AttributesNode;
using CoreConfig = NGit.CoreConfig;
using FS = NGit.Util.FS;
using Repository = NGit.Repository;

/// <summary>Attribute node loaded from global system-wide file.</summary>
public class GlobalAttributesNode : AttributesNode {
	internal readonly Repository repository;

	/// <summary>Constructor for GlobalAttributesNode.</summary>
	/// <param name="repository">the <see cref="Repository"/>.</param>
	public GlobalAttributesNode(Repository repository) {
		this.repository = repository;
	}

	/// <summary>Load the attributes node</summary>
	/// <returns>the attributes node</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual AttributesNode Load() {
		AttributesNode r = new AttributesNode();
		FS fs = repository.FS;
		string path = repository.GetConfig().Get<CoreConfig>(CoreConfig.Key).AttributesFile;
		if (path != null) {
			File attributesFile;
			if (path.StartsWithOrdinal("~/")) {
				//$NON-NLS-1$
				attributesFile = fs.Resolve(fs.UserHome(), path.Substring(2));
			}
			else {
				attributesFile = fs.Resolve(null, path);
			}
			FileRepository.AttributesNodeProviderImpl.LoadRulesFromFile(r, attributesFile);
		}
		return r.Rules.IsEmpty() ? null : r;
	}
}
