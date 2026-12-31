/*
 * Copyright (C) 2012, Research In Motion Limited and others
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

/*
 * A three-way merge strategy performing a content-merge if necessary
 *
 * @since 3.0
 */
public class StrategyRecursive : StrategyResolve {
	public override ThreeWayMerger NewMerger(Repository db) {
		return new RecursiveMerger(db, false);
	}

	public override ThreeWayMerger NewMerger(Repository db, bool inCore) {
		return new RecursiveMerger(db, inCore);
	}

	public override ThreeWayMerger NewMerger(ObjectInserter inserter, Config config) {
		return new RecursiveMerger(inserter, config);
	}

	public override string Name {
		get {
			return "recursive";
			//$NON-NLS-1$
		}
	}
}
