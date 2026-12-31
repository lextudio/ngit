/*
 * Copyright (C) 2008-2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using Config = NGit.Config;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using FileMode = NGit.FileMode;
using NameConflictTreeWalk = NGit.Treewalk.NameConflictTreeWalk;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using Repository = NGit.Repository;
using UnmergedPathException = NGit.Errors.UnmergedPathException;

/// <summary>Merges two commits together in-memory, ignoring any working directory.</summary>
/// <remarks>
/// <para>
/// The strategy chooses a path from one of the two input trees if the path is
/// unchanged in the other relative to their common merge base tree. This is a
/// trivial 3-way merge (at the file path level only).
/// </para><para>
/// Modifications of the same file path (content and/or file mode) by both input
/// trees will cause a merge conflict, as this strategy does not attempt to merge
/// file contents.</para>
/// </remarks>
public class StrategySimpleTwoWayInCore : ThreeWayMergeStrategy {
	/// <summary>Create a new instance of the strategy.</summary>
	protected internal StrategySimpleTwoWayInCore() {
		//
	}

	public override string Name {
		get {
			return "simple-two-way-in-core";
			//$NON-NLS-1$
		}
	}

	public override ThreeWayMerger NewMerger(Repository db) {
		return new StrategySimpleTwoWayInCore.InCoreMerger(db);
	}

	public override ThreeWayMerger NewMerger(Repository db, bool inCore) {
		// This class is always inCore, so ignore the parameter
		return NewMerger(db);
	}

	public override ThreeWayMerger NewMerger(ObjectInserter inserter, Config config) {
		return new StrategySimpleTwoWayInCore.InCoreMerger(inserter);
	}

	internal class InCoreMerger : ThreeWayMerger {
		[Sharpen.JavaName("T_BASE")] internal const int TBase = 0;

		[Sharpen.JavaName("T_OURS")] internal const int TOurs = 1;

		[Sharpen.JavaName("T_THEIRS")] internal const int TTheirs = 2;

		internal readonly NameConflictTreeWalk tw;

		internal readonly DirCache cache;

		internal DirCacheBuilder builder;

		internal ObjectId resultTree;

		internal InCoreMerger(global::NGit.Repository local) : base(local) {
			tw = new NameConflictTreeWalk(local, reader);
			cache = DirCache.NewInCore();
		}

		internal InCoreMerger(global::NGit.ObjectInserter inserter) : base(inserter) {
			tw = new NameConflictTreeWalk(null, reader);
			cache = DirCache.NewInCore();
		}

		protected internal override bool MergeImpl() {
			tw.AddTree(MergeBase());
			tw.AddTree(sourceTrees[0]);
			tw.AddTree(sourceTrees[1]);
			bool hasConflict = false;
			builder = cache.Builder();
			while (tw.Next()) {
				int modeO = tw.GetRawMode(TOurs);
				int modeT = tw.GetRawMode(TTheirs);
				if (modeO == modeT && tw.IdEqual(TOurs, TTheirs)) {
					Add(TOurs, DirCacheEntry.Stage0);
					continue;
				}
				int modeB = tw.GetRawMode(TBase);
				if (modeB == modeO && tw.IdEqual(TBase, TOurs)) {
					Add(TTheirs, DirCacheEntry.Stage0);
				}
				else if (modeB == modeT && tw.IdEqual(TBase, TTheirs)) {
					Add(TOurs, DirCacheEntry.Stage0);
				}
				else {
					if (NonTree(modeB)) {
						Add(TBase, DirCacheEntry.Stage1);
						hasConflict = true;
					}
					if (NonTree(modeO)) {
						Add(TOurs, DirCacheEntry.Stage2);
						hasConflict = true;
					}
					if (NonTree(modeT)) {
						Add(TTheirs, DirCacheEntry.Stage3);
						hasConflict = true;
					}
					if (tw.IsSubtree) {
						tw.EnterSubtree();
					}
				}
			}
			builder.Finish();
			builder = null;
			if (hasConflict) {
				return false;
			}
			try {
				global::NGit.ObjectInserter odi = ObjectInserter;
				resultTree = cache.WriteTree(odi);
				odi.Flush();
				return true;
			}
			catch (UnmergedPathException upe) {
				resultTree = null;
				return false;
			}
		}

		internal static bool NonTree(int mode) {
			return mode != 0 && !FileMode.Tree.Equals(mode);
		}

		internal void Add(int tree, int stage) {
			AbstractTreeIterator i = GetTree(tree);
			if (i != null) {
				if (FileMode.Tree.Equals(tw.GetRawMode(tree))) {
					builder.AddTree(tw.RawPath, stage, reader, tw.GetObjectId(tree));
				}
				else {
					DirCacheEntry e;
					e = new DirCacheEntry(tw.RawPath, stage);
					e.SetObjectIdFromRaw(i.IdBuffer(), i.IdOffset());
					e.FileMode = tw.GetFileMode(tree);
					builder.Add(e);
				}
			}
		}

		internal AbstractTreeIterator GetTree(int tree) {
			return tw.GetTree<AbstractTreeIterator>(tree, typeof(AbstractTreeIterator));
		}

		public override ObjectId ResultTreeId => resultTree;
	}
}
