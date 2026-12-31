/*
 * Copyright (C) 2008, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using Repository = NGit.Repository;

/// <summary>Specialized TreeWalk to detect directory-file (D/F) name conflicts.</summary>
/// <remarks>
/// <para>
/// Due to the way a Git tree is organized the standard
/// <see cref="TreeWalk"/> won't easily find a D/F conflict
/// when merging two or more trees together. In the standard TreeWalk the file
/// will be returned first, and then much later the directory will be returned.
/// This makes it impossible for the application to efficiently detect and handle
/// the conflict.
/// </para><para>
/// Using this walk implementation causes the directory to report earlier than
/// usual, at the same time as the non-directory entry. This permits the
/// application to handle the D/F conflict in a single step. The directory is
/// returned only once, so it does not get returned later in the iteration.
/// </para><para>
/// When a D/F conflict is detected
/// <see cref="TreeWalk.IsSubtree"/> will return true and
/// <see cref="TreeWalk.EnterSubtree"/> will recurse into
/// the subtree, no matter which iterator originally supplied the subtree.
/// </para><para>
/// Because conflicted directories report early, using this walk implementation
/// to populate a <see cref="DirCacheBuilder"/> may cause the
/// automatic resorting to run and fix the entry ordering.
/// </para><para>
/// This walk implementation requires more CPU to implement a look-ahead and a
/// look-behind to merge a D/F pair together, or to skip a previously reported
/// directory. In typical Git repositories the look-ahead cost is 0 and the
/// look-behind doesn't trigger, as users tend not to create trees which contain
/// both "foo" as a directory and "foo.c" as a file.
/// </para><para>
/// In the worst-case however several thousand look-ahead steps per walk step may
/// be necessary, making the overhead quite significant. Since this worst-case
/// should never happen this walk implementation has made the time/space tradeoff
/// in favor of more-time/less-space, as that better suits the typical case.</para>
/// </remarks>
public class NameConflictTreeWalk : TreeWalk {
	[Sharpen.JavaName("TREE_MODE")] private static readonly int TreeMode = global::NGit.FileMode.Tree.Bits;

	/// <summary>
	/// True if all <c>trees</c> point to entries with equal names.
	///
	/// If at least one tree iterator point to a different name or
	/// reached end of the tree, the value is false.
	/// Note: if all iterators reached end of trees, the value is true.
	/// </summary>
	private bool allTreesNamesMatchFastMinRef;

	private AbstractTreeIterator dfConflict;

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="repo">the repository the walker will obtain data from.</param>
	public NameConflictTreeWalk(Repository repo) : base(repo) {
	}

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="repo">the repository the walker will obtain data from.</param>
	/// <param name="or">the reader the walker will obtain tree data from.</param>
	public NameConflictTreeWalk(Repository repo, global::NGit.ObjectReader or) : base(repo, or) {
	}

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="or">the reader the walker will obtain tree data from.</param>
	public NameConflictTreeWalk(global::NGit.ObjectReader or) : base(or) {
	}

	internal override AbstractTreeIterator Min() {
		for (; ; ) {
			AbstractTreeIterator minRef = FastMin();
			if (allTreesNamesMatchFastMinRef) {
				return minRef;
			}
			if (IsTree(minRef)) {
				if (SkipEntry(minRef)) {
					foreach (AbstractTreeIterator t in trees) {
						if (t.matches == minRef) {
							t.Next(1);
							t.matches = null;
						}
					}
					continue;
				}
				return minRef;
			}
			return CombineDF(minRef);
		}
	}

	private AbstractTreeIterator FastMin() {
		int i = FirstNonEofTreeIndex;
		if (i == -1) {
			// All trees reached the end.
			allTreesNamesMatchFastMinRef = true;
			return trees[trees.Length - 1];
		}
		AbstractTreeIterator minRef = trees[i];
		// if i > 0 then we already know that only some trees reached the end
		// (but not all), so it is impossible that ALL trees points to the
		// minRef entry.
		// Only if i == 0 it is still possible that all trees points to the same
		// minRef entry.
		allTreesNamesMatchFastMinRef = i == 0;
		bool hasConflict = false;
		minRef.matches = minRef;
		while (++i < trees.Length) {
			AbstractTreeIterator t = trees[i];
			if (t.Eof()) {
				allTreesNamesMatchFastMinRef = false;
				continue;
			}
			int cmp = t.PathCompare(minRef);
			if (cmp < 0) {
				if (allTreesNamesMatchFastMinRef && IsTree(minRef) && !IsTree(t) && NameEqual(minRef, t)) {
					// We used to be at a tree, but now we are at a file
					// with the same name. Allow the file to match the
					// tree anyway.
					//
					t.matches = minRef;
					hasConflict = true;
				}
				else {
					allTreesNamesMatchFastMinRef = false;
					t.matches = t;
					minRef = t;
				}
			}
			else if (cmp == 0) {
				// Exact name/mode match is best.
				//
				t.matches = minRef;
			}
			else if (allTreesNamesMatchFastMinRef && IsTree(t) && !IsTree(minRef) && !IsGitlink(minRef) && NameEqual(t, minRef)) {
				// The minimum is a file (non-tree) but the next entry
				// of this iterator is a tree whose name matches our file.
				// This is a classic D/F conflict and commonly occurs like
				// this, with no gaps in between the file and directory.
				//
				// Use the tree as the minimum instead (see combineDF).
				//
				for (int k = 0; k < i; k++) {
					AbstractTreeIterator p = trees[k];
					if (p.matches == minRef) {
						p.matches = t;
					}
				}
				t.matches = t;
				minRef = t;
				hasConflict = true;
			}
			else {
				allTreesNamesMatchFastMinRef = false;
			}
		}
		if (hasConflict && allTreesNamesMatchFastMinRef && dfConflict == null) {
			dfConflict = minRef;
		}
		return minRef;
	}

	private int FirstNonEofTreeIndex {
		get {
			for (int i = 0; i < trees.Length; i++) {
				if (!trees[i].Eof()) {
					return i;
				}
			}
			return -1;
		}
	}

	private static bool NameEqual(AbstractTreeIterator a, AbstractTreeIterator b) {
		return a.PathCompare(b, TreeMode) == 0;
	}

	private bool IsGitlink(AbstractTreeIterator p) {
		return global::NGit.FileMode.Gitlink.Equals(p.mode);
	}

	private static bool IsTree(AbstractTreeIterator p) {
		return global::NGit.FileMode.Tree.Equals(p.mode);
	}

	private bool SkipEntry(AbstractTreeIterator minRef) {
		// A tree D/F may have been handled earlier. We need to
		// not report this path if it has already been reported.
		//
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == minRef || t.First()) {
				continue;
			}
			int stepsBack = 0;
			for (; ; ) {
				stepsBack++;
				t.Back(1);
				int cmp = t.PathCompare(minRef, 0);
				if (cmp == 0) {
					// We have already seen this "$path" before. Skip it.
					//
					t.Next(stepsBack);
					return true;
				}
				else if (cmp < 0 || t.First()) {
					// We cannot find "$path" in t; it will never appear.
					//
					t.Next(stepsBack);
					break;
				}
			}
		}
		// We have never seen the current path before.
		//
		return false;
	}

	private AbstractTreeIterator CombineDF(AbstractTreeIterator minRef) {
		// Look for a possible D/F conflict forward in the tree(s)
		// as there may be a "$path/" which matches "$path". Make
		// such entries match this entry.
		//
		AbstractTreeIterator treeMatch = null;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == minRef || t.Eof()) {
				continue;
			}
			for (; ; ) {
				int cmp = t.PathCompare(minRef, TreeMode);
				if (cmp < 0) {
					// The "$path/" may still appear later.
					//
					t.matchShift++;
					t.Next(1);
					if (t.Eof()) {
						t.Back(t.matchShift);
						t.matchShift = 0;
						break;
					}
				}
				else if (cmp == 0) {
					// We have a conflict match here.
					//
					t.matches = minRef;
					treeMatch = t;
					break;
				}
				else {
					// A conflict match is not possible.
					//
					if (t.matchShift != 0) {
						t.Back(t.matchShift);
						t.matchShift = 0;
					}
					break;
				}
			}
		}
		// When the combineDF is called, the t.matches field stores other
		// entry (i.e. tree iterator) with an equal path. However, the
		// previous loop moves each iterator independently. As a result,
		// iterators which have had equals path at the start of the
		// method can have different paths at this point.
		// Reevaluate existing matches.
		// The NameConflictTreeWalkTest.testDF_specialFileNames test
		// cover this situation.
		foreach (AbstractTreeIterator t in trees) {
			// The previous loop doesn't touch tree iterator if it matches
			// minRef. Skip it here
			if (t.Eof() || t.matches == null || t.matches == minRef) {
				continue;
			}
			// The t.pathCompare takes into account the entry type (file
			// or directory) and returns non-zero value if names match
			// but entry type don't match.
			// We want to keep such matches (file/directory conflict),
			// so reset matches only if names are not equal.
			if (!NameEqual(t, t.matches)) {
				t.matches = null;
			}
		}
		if (treeMatch != null) {
			// If we do have a conflict use one of the directory
			// matching iterators instead of the file iterator.
			// This way isSubtree is true and isRecursive works.
			//
			foreach (AbstractTreeIterator t in trees) {
				if (t.matches == minRef) {
					t.matches = treeMatch;
				}
			}
			if (dfConflict == null && !IsGitlink(minRef)) {
				dfConflict = treeMatch;
			}
			return treeMatch;
		}
		return minRef;
	}

	internal override void PopEntriesEqual() {
		AbstractTreeIterator ch = currentHead;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == ch) {
				if (t.matchShift == 0) {
					t.Next(1);
				}
				else {
					t.Back(t.matchShift);
					t.matchShift = 0;
				}
				t.matches = null;
			}
		}
		if (ch == dfConflict) {
			dfConflict = null;
		}
	}

	internal override void SkipEntriesEqual() {
		AbstractTreeIterator ch = currentHead;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == ch) {
				if (t.matchShift == 0) {
					t.Skip();
				}
				else {
					t.Back(t.matchShift);
					t.matchShift = 0;
				}
				t.matches = null;
			}
		}
		if (ch == dfConflict) {
			dfConflict = null;
		}
	}

	internal override void StopWalk() {
		if (!NeedsStopWalk()) {
			return;
		}
		// Name conflicts make aborting early difficult. Multiple paths may
		// exist between the file and directory versions of a name. To ensure
		// the directory version is skipped over (as it was previously visited
		// during the file version step) requires popping up the stack and
		// finishing out each subtree that the walker dove into. Siblings in
		// parents do not need to be recursed into, bounding the cost.
		for (; ; ) {
			AbstractTreeIterator t = Min();
			if (t.Eof()) {
				if (depth > 0) {
					ExitSubtree();
					PopEntriesEqual();
					continue;
				}
				return;
			}
			currentHead = t;
			SkipEntriesEqual();
		}
	}

	private bool NeedsStopWalk() {
		foreach (AbstractTreeIterator t in trees) {
			if (t.NeedsStopWalk()) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// True if the current entry is covered by a directory/file conflict.
	///
	/// This means that for some prefix of the current entry's path, this walk
	/// has detected a directory/file conflict. Also true if the current entry
	/// itself is a directory/file conflict.
	///
	/// Example: If this TreeWalk points to foo/bar/a.txt and this method returns
	/// true then you know that either for path foo or for path foo/bar files and
	/// folders were detected.
	/// </summary>
	/// <value>
	/// <c>true</c> if the current entry is covered by a
	///         directory/file conflict, <c>false</c> otherwise
	/// </value>
	public virtual bool IsDirectoryFileConflict => dfConflict != null;
}
