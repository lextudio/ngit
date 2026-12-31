/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>,
 * Copyright (C) 2010, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using Config = NGit.Config;
using ObjectInserter = NGit.ObjectInserter;
using Repository = NGit.Repository;

/// <summary>A three-way merge strategy performing a content-merge if necessary</summary>
public class StrategyResolve : ThreeWayMergeStrategy {
	public override ThreeWayMerger NewMerger(Repository db) {
		return new ResolveMerger(db, false);
	}

	public override ThreeWayMerger NewMerger(Repository db, bool inCore) {
		return new ResolveMerger(db, inCore);
	}

	public override ThreeWayMerger NewMerger(ObjectInserter inserter, Config config) {
		return new ResolveMerger(inserter, config);
	}

	public override string Name {
		get {
			return "resolve";
			//$NON-NLS-1$
		}
	}
}
