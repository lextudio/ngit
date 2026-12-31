/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com> and others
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
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using Repository = NGit.Repository;

/// <summary>Trivial merge strategy to make the resulting tree exactly match an input.</summary>
/// <remarks>
/// This strategy can be used to cauterize an entire side branch of history, by
/// setting the output tree to one of the inputs, and ignoring any of the paths
/// of the other inputs.
/// </remarks>
public class StrategyOneSided : MergeStrategy {
	private readonly string strategyName;

	private readonly int treeIndex;

	/// <summary>Create a new merge strategy to select a specific input tree.</summary>
	/// <param name="name">name of this strategy.</param>
	/// <param name="index">the position of the input tree to accept as the result.</param>
	protected internal StrategyOneSided(string name, int index) {
		strategyName = name;
		treeIndex = index;
	}

	public override string Name => strategyName;

	public override Merger NewMerger(Repository db) {
		return new StrategyOneSided.OneSide(db, treeIndex);
	}

	public override Merger NewMerger(Repository db, bool inCore) {
		return new StrategyOneSided.OneSide(db, treeIndex);
	}

	public override Merger NewMerger(ObjectInserter inserter, Config config) {
		return new StrategyOneSided.OneSide(inserter, treeIndex);
	}

	internal class OneSide : Merger {
		internal readonly int treeIndex;

		protected internal OneSide(global::NGit.Repository local, int index) : base(local) {
			treeIndex = index;
		}

		protected internal OneSide(global::NGit.ObjectInserter inserter, int index) : base(inserter) {
			treeIndex = index;
		}

		protected internal override bool MergeImpl() {
			return treeIndex < sourceTrees.Length;
		}

		public override ObjectId ResultTreeId => sourceTrees[treeIndex];

		public override ObjectId BaseCommitId => null;
	}
}
