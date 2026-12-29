/*
 * Copyright (C) 2008-2013, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Attribute = NGit.Attributes.Attribute;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeFilterMarker = NGit.Treewalk.Filter.TreeFilterMarker;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * A value class representing a change to a file
 */
public class DiffEntry {
	/* Magical SHA1 used for file adds or deletes */
	internal static readonly AbbreviatedObjectId A_ZERO = AbbreviatedObjectId.FromObjectId(ObjectId.ZeroId());

	/* Magical file name used for file adds or deletes. */
	public const string DEV_NULL = "/dev/null";

	//$NON-NLS-1$
	/* General type of change a single file-level patch describes. */
	public class ChangeType : Sharpen.Enum {
		/* Add a new file to the project */
		public static readonly ChangeType ADD = (ChangeType)new ChangeType().Init("ADD", 0);

		/* Modify an existing file in the project (content and/or mode) */
		public static readonly ChangeType MODIFY = (ChangeType)new ChangeType().Init("MODIFY", 1);

		/* Delete an existing file from the project */
		public static readonly ChangeType DELETE = (ChangeType)new ChangeType().Init("DELETE", 2);

		/* Rename an existing file to a new location */
		public static readonly ChangeType RENAME = (ChangeType)new ChangeType().Init("RENAME", 3);

		/* Copy an existing file to a new location, keeping the original */
		public static readonly ChangeType COPY = (ChangeType)new ChangeType().Init("COPY", 4);

		private static readonly ChangeType[] values_ = { ADD, MODIFY, DELETE, RENAME, COPY };

		public static ChangeType[] Values() {
			return (ChangeType[])values_.Clone();
		}

		public static ChangeType ValueOf(string name) {
			return (ChangeType)Sharpen.Enum.ValueOf(typeof(ChangeType), name);
		}
	}

	/* Specify the old or new side for more generalized access. */
	public class Side : Sharpen.Enum {
		/* The old side of a DiffEntry. */
		public static readonly Side OLD = (Side)new Side().Init("OLD", 0);

		/* The new side of a DiffEntry. */
		public static readonly Side NEW = (Side)new Side().Init("NEW", 1);

		private static readonly Side[] values_ = { OLD, NEW };

		public static Side[] Values() {
			return (Side[])values_.Clone();
		}

		public static Side ValueOf(string name) {
			return (Side)Sharpen.Enum.ValueOf(typeof(Side), name);
		}
	}

	/*
	 * Create an empty DiffEntry
	 */
	protected internal DiffEntry() {
		// reduce the visibility of the default constructor
	}

	/*
	 * Convert the TreeWalk into DiffEntry headers.
	 *
	 * @param walk
	 *            the TreeWalk to walk through. Must have exactly two trees.
	 * @return headers describing the changed files.
	 * @throws java.io.IOException
	 *             the repository cannot be accessed.
	 * @throws java.lang.IllegalArgumentException
	 *             When given TreeWalk doesn't have exactly two trees.
	 */
	public static List<DiffEntry> Scan(TreeWalk walk) {
		return Scan(walk, false);
	}

	/*
	 * Convert the TreeWalk into DiffEntry headers, depending on
	 * {@code includeTrees} it will add tree objects into result or not.
	 *
	 * @param walk
	 *            the TreeWalk to walk through. Must have exactly two trees and
	 *            when {@code includeTrees} parameter is {@code true} it can't
	 *            be recursive.
	 * @param includeTrees
	 *            include tree objects.
	 * @return headers describing the changed files.
	 * @throws java.io.IOException
	 *             the repository cannot be accessed.
	 * @throws java.lang.IllegalArgumentException
	 *             when {@code includeTrees} is true and given TreeWalk is
	 *             recursive. Or when given TreeWalk doesn't have exactly two
	 *             trees
	 */
	public static List<DiffEntry> Scan(TreeWalk walk, bool includeTrees) {
		return Scan(walk, includeTrees, null);
	}

	/*
	 * Convert the TreeWalk into DiffEntry headers, depending on
	 * {@code includeTrees} it will add tree objects into result or not.
	 *
	 * @param walk
	 *            the TreeWalk to walk through. Must have exactly two trees and
	 *            when {@code includeTrees} parameter is {@code true} it can't
	 *            be recursive.
	 * @param includeTrees
	 *            include tree objects.
	 * @param markTreeFilters
	 *            array of tree filters which will be tested for each entry. If
	 *            an entry matches, the entry will later return true when
	 *            queried through {{@link #isMarked(int)} (with the index from
	 *            this passed array).
	 * @return headers describing the changed files.
	 * @throws java.io.IOException
	 *             the repository cannot be accessed.
	 * @throws java.lang.IllegalArgumentException
	 *             when {@code includeTrees} is true and given TreeWalk is
	 *             recursive. Or when given TreeWalk doesn't have exactly two
	 *             trees
	 * @since 2.3
	 */
	public static List<DiffEntry> Scan(TreeWalk walk, bool includeTrees, TreeFilter[] markTreeFilters) {
		if (walk.GetTreeCount() != 2) {
			throw new System.ArgumentException(JGitText.Get().treeWalkMustHaveExactlyTwoTrees);
		}
		if (includeTrees && walk.IsRecursive()) {
			throw new System.ArgumentException(JGitText.Get().cannotBeRecursiveWhenTreesAreIncluded);
		}
		TreeFilterMarker treeFilterMarker;
		if (markTreeFilters != null && markTreeFilters.Length > 0) {
			treeFilterMarker = new TreeFilterMarker(markTreeFilters);
		}
		else {
			treeFilterMarker = null;
		}
		List<DiffEntry> r = new ArrayList<DiffEntry>();
		MutableObjectId idBuf = new MutableObjectId();
		while (walk.Next()) {
			DiffEntry entry = new DiffEntry();
			walk.GetObjectId(idBuf, 0);
			entry.oldId = AbbreviatedObjectId.FromObjectId(idBuf);
			walk.GetObjectId(idBuf, 1);
			entry.newId = AbbreviatedObjectId.FromObjectId(idBuf);
			entry.oldMode = walk.GetFileMode(0);
			entry.newMode = walk.GetFileMode(1);
			entry.newPath = entry.oldPath = walk.GetPathString();
			if (walk.GetAttributesNodeProvider() != null) {
				entry.diffAttribute = walk.GetAttributes().Get(Constants.ATTR_DIFF);
			}
			if (treeFilterMarker != null) {
				entry.treeFilterMarks = treeFilterMarker.GetMarks(walk);
			}
			if (entry.oldMode == FileMode.MISSING) {
				entry.oldPath = DEV_NULL;
				entry.changeType = DiffEntry.ChangeType.ADD;
				r.Add(entry);
			}
			else if (entry.newMode == FileMode.MISSING) {
				entry.newPath = DEV_NULL;
				entry.changeType = DiffEntry.ChangeType.DELETE;
				r.Add(entry);
			}
			else if (!entry.oldId.Equals(entry.newId)) {
				entry.changeType = DiffEntry.ChangeType.MODIFY;
				if (RenameDetector.SameType(entry.oldMode, entry.newMode)) {
					r.Add(entry);
				}
				else {
					r.AddAll(BreakModify(entry));
				}
			}
			else if (entry.oldMode != entry.newMode) {
				entry.changeType = DiffEntry.ChangeType.MODIFY;
				r.Add(entry);
			}
			if (includeTrees && walk.IsSubtree()) {
				walk.EnterSubtree();
			}
		}
		return r;
	}

	internal static DiffEntry Add(string path, AnyObjectId id) {
		DiffEntry e = new DiffEntry();
		e.oldId = A_ZERO;
		e.oldMode = FileMode.MISSING;
		e.oldPath = DEV_NULL;
		e.newId = AbbreviatedObjectId.FromObjectId(id);
		e.newMode = FileMode.REGULAR_FILE;
		e.newPath = path;
		e.changeType = DiffEntry.ChangeType.ADD;
		return e;
	}

	internal static DiffEntry Delete(string path, AnyObjectId id) {
		DiffEntry e = new DiffEntry();
		e.oldId = AbbreviatedObjectId.FromObjectId(id);
		e.oldMode = FileMode.REGULAR_FILE;
		e.oldPath = path;
		e.newId = A_ZERO;
		e.newMode = FileMode.MISSING;
		e.newPath = DEV_NULL;
		e.changeType = DiffEntry.ChangeType.DELETE;
		return e;
	}

	internal static DiffEntry Modify(string path) {
		DiffEntry e = new DiffEntry();
		e.oldMode = FileMode.REGULAR_FILE;
		e.oldPath = path;
		e.newMode = FileMode.REGULAR_FILE;
		e.newPath = path;
		e.changeType = DiffEntry.ChangeType.MODIFY;
		return e;
	}

	/*
	 * Breaks apart a DiffEntry into two entries, one DELETE and one ADD.
	 *
	 * @param entry
	 *            the DiffEntry to break apart.
	 * @return a list containing two entries. Calling {@link #getChangeType()}
	 *         on the first entry will return ChangeType.DELETE. Calling it on
	 *         the second entry will return ChangeType.ADD.
	 */
	internal static List<DiffEntry> BreakModify(DiffEntry entry) {
		DiffEntry del = new DiffEntry();
		del.oldId = entry.GetOldId();
		del.oldMode = entry.GetOldMode();
		del.oldPath = entry.GetOldPath();
		del.newId = A_ZERO;
		del.newMode = FileMode.MISSING;
		del.newPath = DEV_NULL;
		del.changeType = DiffEntry.ChangeType.DELETE;
		del.diffAttribute = entry.diffAttribute;
		DiffEntry add = new DiffEntry();
		add.oldId = A_ZERO;
		add.oldMode = FileMode.MISSING;
		add.oldPath = DEV_NULL;
		add.newId = entry.GetNewId();
		add.newMode = entry.GetNewMode();
		add.newPath = entry.GetNewPath();
		add.changeType = DiffEntry.ChangeType.ADD;
		add.diffAttribute = entry.diffAttribute;
		return Arrays.AsList<DiffEntry>(del, add);
	}

	internal static DiffEntry Pair(DiffEntry.ChangeType changeType, DiffEntry src, DiffEntry dst, int score) {
		DiffEntry r = new DiffEntry();
		r.oldId = src.oldId;
		r.oldMode = src.oldMode;
		r.oldPath = src.oldPath;
		r.newId = dst.newId;
		r.newMode = dst.newMode;
		r.newPath = dst.newPath;
		r.diffAttribute = dst.diffAttribute;
		r.changeType = changeType;
		r.score = score;
		r.treeFilterMarks = src.treeFilterMarks | dst.treeFilterMarks;
		return r;
	}

	/* File name of the old (pre-image). */
	protected internal string oldPath;

	/* File name of the new (post-image). */
	protected internal string newPath;

	/*
	 * diff filter attribute
	 *
	 * @since 4.11
	 */
	protected internal Attribute diffAttribute;

	/* Old mode of the file, if described by the patch, else null. */
	protected internal FileMode oldMode;

	/* New mode of the file, if described by the patch, else null. */
	protected internal FileMode newMode;

	/* General type of change indicated by the patch. */
	protected internal DiffEntry.ChangeType changeType;

	/* Similarity score if {@link #changeType} is a copy or rename. */
	protected internal int score;

	/* ObjectId listed on the index line for the old (pre-image) */
	protected internal AbbreviatedObjectId oldId;

	/* ObjectId listed on the index line for the new (post-image) */
	protected internal AbbreviatedObjectId newId;

	/*
	 * Bitset for marked flags of tree filters passed to
	 * {@link #scan(TreeWalk, boolean, TreeFilter...)}
	 */
	private int treeFilterMarks = 0;

	/*
	 * Get the old name associated with this file.
	 * <p>
	 * The meaning of the old name can differ depending on the semantic meaning
	 * of this patch:
	 * <ul>
	 * <li><i>file add</i>: always <code>/dev/null</code></li>
	 * <li><i>file modify</i>: always {@link #getNewPath()}</li>
	 * <li><i>file delete</i>: always the file being deleted</li>
	 * <li><i>file copy</i>: source file the copy originates from</li>
	 * <li><i>file rename</i>: source file the rename originates from</li>
	 * </ul>
	 *
	 * @return old name for this file.
	 */
	public virtual string GetOldPath() {
		return oldPath;
	}

	/*
	 * Get the new name associated with this file.
	 * <p>
	 * The meaning of the new name can differ depending on the semantic meaning
	 * of this patch:
	 * <ul>
	 * <li><i>file add</i>: always the file being created</li>
	 * <li><i>file modify</i>: always {@link #getOldPath()}</li>
	 * <li><i>file delete</i>: always <code>/dev/null</code></li>
	 * <li><i>file copy</i>: destination file the copy ends up at</li>
	 * <li><i>file rename</i>: destination file the rename ends up at</li>
	 * </ul>
	 *
	 * @return new name for this file.
	 */
	public virtual string GetNewPath() {
		return newPath;
	}

	/*
	 * Get the path associated with this file.
	 *
	 * @param side
	 *            which path to obtain.
	 * @return name for this file.
	 */
	public virtual string GetPath(DiffEntry.Side side) {
		return side == DiffEntry.Side.OLD ? GetOldPath() : GetNewPath();
	}

	/*
	 * Get diff attribute
	 *
	 * @return the {@link Attribute} determining filters to be applied.
	 * @since 4.11
	 */
	public virtual Attribute GetDiffAttribute() {
		return diffAttribute;
	}

	/*
	 * Get the old file mode
	 *
	 * @return the old file mode, if described in the patch
	 */
	public virtual FileMode GetOldMode() {
		return oldMode;
	}

	/*
	 * Get the new file mode
	 *
	 * @return the new file mode, if described in the patch
	 */
	public virtual FileMode GetNewMode() {
		return newMode;
	}

	/*
	 * Get the mode associated with this file.
	 *
	 * @param side
	 *            which mode to obtain.
	 * @return the mode.
	 */
	public virtual FileMode GetMode(DiffEntry.Side side) {
		return side == DiffEntry.Side.OLD ? GetOldMode() : GetNewMode();
	}

	/*
	 * Get the change type
	 *
	 * @return the type of change this patch makes on {@link #getNewPath()}
	 */
	public virtual DiffEntry.ChangeType GetChangeType() {
		return changeType;
	}

	/*
	 * Get similarity score
	 *
	 * @return similarity score between {@link #getOldPath()} and
	 *         {@link #getNewPath()} if {@link #getChangeType()} is
	 *         {@link org.eclipse.jgit.diff.DiffEntry.ChangeType#COPY} or
	 *         {@link org.eclipse.jgit.diff.DiffEntry.ChangeType#RENAME}.
	 */
	public virtual int GetScore() {
		return score;
	}

	/*
	 * Get the old object id from the <code>index</code>.
	 *
	 * @return the object id; null if there is no index line
	 */
	public virtual AbbreviatedObjectId GetOldId() {
		return oldId;
	}

	/*
	 * Get the new object id from the <code>index</code>.
	 *
	 * @return the object id; null if there is no index line
	 */
	public virtual AbbreviatedObjectId GetNewId() {
		return newId;
	}

	/*
	 * Whether the mark tree filter with the specified index matched during scan
	 * or not, see {@link #scan(TreeWalk, boolean, TreeFilter...)}. Example:
	 *
	 * <pre>
	 * TreeFilter filterA = ...;
	 * TreeFilter filterB = ...;
	 * List&lt;DiffEntry&gt; entries = DiffEntry.scan(walk, false, filterA, filterB);
	 * DiffEntry entry = entries.get(0);
	 * boolean filterAMatched = entry.isMarked(0);
	 * boolean filterBMatched = entry.isMarked(1);
	 * </pre>
	 * <p>
	 * Note that 0 corresponds to filterA because it was the first filter that
	 * was passed to scan.
	 * <p>
	 * To query more than one flag at once, see {@link #getTreeFilterMarks()}.
	 *
	 * @param index
	 *            the index of the tree filter to check for (must be between 0
	 *            and {@link java.lang.Integer#SIZE}).
	 * @since 2.3
	 * @return a boolean.
	 */
	public virtual bool IsMarked(int index) {
		return (treeFilterMarks & (1L << index)) != 0;
	}

	/*
	 * Get the raw tree filter marks, as set during
	 * {@link #scan(TreeWalk, boolean, TreeFilter...)}. See
	 * {@link #isMarked(int)} to query each mark individually.
	 *
	 * @return the bitset of tree filter marks
	 * @since 2.3
	 */
	public virtual int GetTreeFilterMarks() {
		return treeFilterMarks;
	}

	/*
	 * Get the object id.
	 *
	 * @param side
	 *            the side of the id to get.
	 * @return the object id; null if there is no index line
	 */
	public virtual AbbreviatedObjectId GetId(DiffEntry.Side side) {
		return side == DiffEntry.Side.OLD ? GetOldId() : GetNewId();
	}

	public override string ToString() {
		StringBuilder buf = new StringBuilder();
		buf.Append("DiffEntry[");
		buf.Append(changeType);
		buf.Append(" ");
		switch (changeType.Ordinal()) {
		case 0 /* ADD */:
			buf.Append(newPath);
			break;
		case 4 /* COPY */:
			buf.Append(oldPath + "->" + newPath);
			break;
		case 2 /* DELETE */:
			buf.Append(oldPath);
			break;
		case 1 /* MODIFY */:
			buf.Append(oldPath);
			break;
		case 3 /* RENAME */:
			buf.Append(oldPath + "->" + newPath);
			break;
		}
		buf.Append("]");
		return buf.ToString();
	}
}
