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
using Constants = NGit.Constants;
using FS = NGit.Util.FS;
using Repository = NGit.Repository;

/// <summary>Attribute node loaded from the $GIT_DIR/info/attributes file.</summary>
public class InfoAttributesNode : AttributesNode {
	internal readonly Repository repository;

	/// <summary>Constructor for InfoAttributesNode.</summary>
	/// <param name="repository">the <see cref="Repository"/>.</param>
	public InfoAttributesNode(Repository repository) {
		this.repository = repository;
	}

	/// <summary>Load the attributes node</summary>
	/// <returns>the attributes node</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual AttributesNode Load() {
		AttributesNode r = new AttributesNode();
		FS fs = repository.FS;
		File attributes = fs.Resolve(repository.CommonDirectory, Constants.INFO_ATTRIBUTES);
		FileRepository.AttributesNodeProviderImpl.LoadRulesFromFile(r, attributes);
		return r.Rules.IsEmpty() ? null : r;
	}
}
