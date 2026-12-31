/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using Repository = NGit.Repository;

/// <summary>A merge strategy to merge 2 trees, using a common base ancestor tree.</summary>
public abstract class ThreeWayMergeStrategy : MergeStrategy {
	public abstract override ThreeWayMerger NewMerger(Repository db);

	public abstract override ThreeWayMerger NewMerger(Repository db, bool inCore);
}
