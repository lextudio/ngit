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

/*
 * Attribute node loaded from the $GIT_DIR/info/attributes file.
 */
public class InfoAttributesNode : AttributesNode {
	internal readonly Repository repository;

	/*
	 * Constructor for InfoAttributesNode.
	 *
	 * @param repository
	 *            the {@link org.eclipse.jgit.lib.Repository}.
	 */
	public InfoAttributesNode(Repository repository) {
		this.repository = repository;
	}

	/*
	 * Load the attributes node
	 *
	 * @return the attributes node
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual AttributesNode Load() {
		AttributesNode r = new AttributesNode();
		FS fs = repository.GetFS();
		File attributes = fs.Resolve(repository.GetCommonDirectory(), Constants.INFO_ATTRIBUTES);
		FileRepository.AttributesNodeProviderImpl.LoadRulesFromFile(r, attributes);
		return r.GetRules().IsEmpty() ? null : r;
	}
}
