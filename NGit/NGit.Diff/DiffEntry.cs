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

/// <summary>A value class representing a change to a file</summary>
public class DiffEntry {
	/// <summary>Magical SHA1 used for file adds or deletes</summary>
	[Sharpen.JavaName("A_ZERO")] internal static readonly AbbreviatedObjectId AZero = AbbreviatedObjectId.FromObjectId(ObjectId.ZeroId());

	/// <summary>Magical file name used for file adds or deletes.</summary>
	[Sharpen.JavaName("DEV_NULL")] public const string DevNull = "/dev/null";

	//$NON-NLS-1$
	/// <summary>General type of change a single file-level patch describes.</summary>
	public class ChangeType : Sharpen.Enum {
		/// <summary>Add a new file to the project</summary>
		[Sharpen.JavaName("ADD")] public static readonly ChangeType Add = (ChangeType)new ChangeType().Init("ADD", 0);

		/// <summary>Modify an existing file in the project (content and/or mode)</summary>
		[Sharpen.JavaName("MODIFY")] public static readonly ChangeType Modify = (ChangeType)new ChangeType().Init("MODIFY", 1);

		/// <summary>Delete an existing file from the project</summary>
		[Sharpen.JavaName("DELETE")] public static readonly ChangeType Delete = (ChangeType)new ChangeType().Init("DELETE", 2);

		/// <summary>Rename an existing file to a new location</summary>
		[Sharpen.JavaName("RENAME")] public static readonly ChangeType Rename = (ChangeType)new ChangeType().Init("RENAME", 3);

		/// <summary>Copy an existing file to a new location, keeping the original</summary>
		[Sharpen.JavaName("COPY")] public static readonly ChangeType Copy = (ChangeType)new ChangeType().Init("COPY", 4);

		private static readonly ChangeType[] values_ = { Add, Modify, Delete, Rename, Copy };

		public static ChangeType[] Values() {
			return (ChangeType[])values_.Clone();
		}

		public static ChangeType ValueOf(string name) {
			return (ChangeType)Sharpen.Enum.ValueOf(typeof(ChangeType), name);
		}
	}

	/// <summary>Specify the old or new side for more generalized access.</summary>
	public class Side : Sharpen.Enum {
		/// <summary>The old side of a DiffEntry.</summary>
		[Sharpen.JavaName("OLD")] public static readonly Side Old = (Side)new Side().Init("OLD", 0);

		/// <summary>The new side of a DiffEntry.</summary>
		[Sharpen.JavaName("NEW")] public static readonly Side New = (Side)new Side().Init("NEW", 1);

		private static readonly Side[] values_ = { Old, New };

		public static Side[] Values() {
			return (Side[])values_.Clone();
		}

		public static Side ValueOf(string name) {
			return (Side)Sharpen.Enum.ValueOf(typeof(Side), name);
		}
	}

	/// <summary>Create an empty DiffEntry</summary>
	protected internal DiffEntry() {
		// reduce the visibility of the default constructor
	}

	/// <summary>Convert the TreeWalk into DiffEntry headers.</summary>
	/// <param name="walk">the TreeWalk to walk through. Must have exactly two trees.</param>
	/// <returns>headers describing the changed files.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed.</exception>
	/// <exception cref="System.ArgumentException">When given TreeWalk doesn't have exactly two trees.</exception>
	public static List<DiffEntry> Scan(TreeWalk walk) {
		return Scan(walk, false);
	}

	/// <summary>
	/// Convert the TreeWalk into DiffEntry headers, depending on
	/// <c>includeTrees</c> it will add tree objects into result or not.
	/// </summary>
	/// <param name="walk">
	/// the TreeWalk to walk through. Must have exactly two trees and
	///            when <c>includeTrees</c> parameter is <c>true</c> it can't
	///            be recursive.
	/// </param>
	/// <param name="includeTrees">include tree objects.</param>
	/// <returns>headers describing the changed files.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be accessed.</exception>
	/// <exception cref="System.ArgumentException">
	/// when <c>includeTrees</c> is true and given TreeWalk is
	///             recursive. Or when given TreeWalk doesn't have exactly two
	///             trees
	/// </exception>
	public static List<DiffEntry> Scan(TreeWalk walk, bool includeTrees) {
		return Scan(walk, includeTrees, null);
	}

	/// <summary>
	/// Convert the TreeWalk into DiffEntry headers, depending on
	/// <c>includeTrees</c> it will add tree objects into result or not.
	/// </summary>
	/// <param name="walk">
	/// the TreeWalk to walk through. Must have exactly two trees and
	///            when <c>includeTrees</c> parameter is <c>true</c> it can't
	///            be recursive.
	/// </param>
	/// <param name="includeTrees">include tree objects.</param>
	/// <param name="markTreeFilters">
	/// array of tree filters which will be tested for each entry. If
	///            an entry matches, the entry will later return true when
	///            queried through {<see cref="DiffEntry.IsMarked"/> (with the index from
	///            this passed array).
	/// @return headers describing the changed files.
	/// @throws java.io.IOException
	///             the repository cannot be accessed.
	/// @throws java.lang.IllegalArgumentException
	///             when <c>includeTrees</c> is true and given TreeWalk is
	///             recursive. Or when given TreeWalk doesn't have exactly two
	///             trees
	/// @since 2.3
	/// </param>
	public static List<DiffEntry> Scan(TreeWalk walk, bool includeTrees, TreeFilter[] markTreeFilters) {
		if (walk.TreeCount != 2) {
			throw new System.ArgumentException(JGitText.Get().treeWalkMustHaveExactlyTwoTrees);
		}
		if (includeTrees && walk.IsRecursive) {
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
			entry.newPath = entry.oldPath = walk.PathString;
			if (walk.AttributesNodeProvider != null) {
				entry.diffAttribute = walk.Attributes.Get(Constants.AttrDiff);
			}
			if (treeFilterMarker != null) {
				entry.treeFilterMarks = treeFilterMarker.GetMarks(walk);
			}
			if (entry.oldMode == FileMode.Missing) {
				entry.oldPath = DevNull;
				entry.changeType = DiffEntry.ChangeType.Add;
				r.Add(entry);
			}
			else if (entry.newMode == FileMode.Missing) {
				entry.newPath = DevNull;
				entry.changeType = DiffEntry.ChangeType.Delete;
				r.Add(entry);
			}
			else if (!entry.oldId.Equals(entry.newId)) {
				entry.changeType = DiffEntry.ChangeType.Modify;
				if (RenameDetector.SameType(entry.oldMode, entry.newMode)) {
					r.Add(entry);
				}
				else {
					r.AddAll(BreakModify(entry));
				}
			}
			else if (entry.oldMode != entry.newMode) {
				entry.changeType = DiffEntry.ChangeType.Modify;
				r.Add(entry);
			}
			if (includeTrees && walk.IsSubtree) {
				walk.EnterSubtree();
			}
		}
		return r;
	}

	internal static DiffEntry Add(string path, AnyObjectId id) {
		DiffEntry e = new DiffEntry();
		e.oldId = AZero;
		e.oldMode = FileMode.Missing;
		e.oldPath = DevNull;
		e.newId = AbbreviatedObjectId.FromObjectId(id);
		e.newMode = FileMode.RegularFile;
		e.newPath = path;
		e.changeType = DiffEntry.ChangeType.Add;
		return e;
	}

	internal static DiffEntry Delete(string path, AnyObjectId id) {
		DiffEntry e = new DiffEntry();
		e.oldId = AbbreviatedObjectId.FromObjectId(id);
		e.oldMode = FileMode.RegularFile;
		e.oldPath = path;
		e.newId = AZero;
		e.newMode = FileMode.Missing;
		e.newPath = DevNull;
		e.changeType = DiffEntry.ChangeType.Delete;
		return e;
	}

	internal static DiffEntry Modify(string path) {
		DiffEntry e = new DiffEntry();
		e.oldMode = FileMode.RegularFile;
		e.oldPath = path;
		e.newMode = FileMode.RegularFile;
		e.newPath = path;
		e.changeType = DiffEntry.ChangeType.Modify;
		return e;
	}

	/// <summary>Breaks apart a DiffEntry into two entries, one DELETE and one ADD.</summary>
	/// <param name="entry">the DiffEntry to break apart.</param>
	/// <returns>
	/// a list containing two entries. Calling <see cref="DiffEntry.GetChangeType"/>
	///         on the first entry will return ChangeType.DELETE. Calling it on
	///         the second entry will return ChangeType.ADD.
	/// </returns>
	internal static List<DiffEntry> BreakModify(DiffEntry entry) {
		DiffEntry del = new DiffEntry();
		del.oldId = entry.OldId;
		del.oldMode = entry.OldMode;
		del.oldPath = entry.OldPath;
		del.newId = AZero;
		del.newMode = FileMode.Missing;
		del.newPath = DevNull;
		del.changeType = DiffEntry.ChangeType.Delete;
		del.diffAttribute = entry.diffAttribute;
		DiffEntry add = new DiffEntry();
		add.oldId = AZero;
		add.oldMode = FileMode.Missing;
		add.oldPath = DevNull;
		add.newId = entry.NewId;
		add.newMode = entry.NewMode;
		add.newPath = entry.NewPath;
		add.changeType = DiffEntry.ChangeType.Add;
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

	/// <summary>File name of the old (pre-image).</summary>
	protected internal string oldPath;

	/// <summary>File name of the new (post-image).</summary>
	protected internal string newPath;

	/// <summary>diff filter attribute</summary>
	protected internal Attribute diffAttribute;

	/// <summary>Old mode of the file, if described by the patch, else null.</summary>
	protected internal FileMode oldMode;

	/// <summary>New mode of the file, if described by the patch, else null.</summary>
	protected internal FileMode newMode;

	/// <summary>General type of change indicated by the patch.</summary>
	protected internal DiffEntry.ChangeType changeType;

	/// <summary>Similarity score if <see cref="DiffEntry.changeType"/> is a copy or rename.</summary>
	protected internal int score;

	/// <summary>ObjectId listed on the index line for the old (pre-image)</summary>
	protected internal AbbreviatedObjectId oldId;

	/// <summary>ObjectId listed on the index line for the new (post-image)</summary>
	protected internal AbbreviatedObjectId newId;

	/// <summary>
	/// Bitset for marked flags of tree filters passed to
	/// <see cref="DiffEntry.Scan"/>
	/// </summary>
	private int treeFilterMarks = 0;

	/// <summary>Get the old name associated with this file.</summary>
	/// <value>old name for this file.</value>
	/// <remarks>
	/// <para>
	/// The meaning of the old name can differ depending on the semantic meaning
	/// of this patch:
	/// </para><list type="bullet">
	/// <item><description>file add: always <c>/dev/null</c></description></item>
	/// <item><description>file modify: always <see cref="DiffEntry.NewPath"/></description></item>
	/// <item><description>file delete: always the file being deleted</description></item>
	/// <item><description>file copy: source file the copy originates from</description></item>
	/// <item><description>file rename: source file the rename originates from</description></item>
	/// </list>
	/// </remarks>
	public virtual string OldPath => oldPath;

	/// <summary>Get the new name associated with this file.</summary>
	/// <value>new name for this file.</value>
	/// <remarks>
	/// <para>
	/// The meaning of the new name can differ depending on the semantic meaning
	/// of this patch:
	/// </para><list type="bullet">
	/// <item><description>file add: always the file being created</description></item>
	/// <item><description>file modify: always <see cref="DiffEntry.OldPath"/></description></item>
	/// <item><description>file delete: always <c>/dev/null</c></description></item>
	/// <item><description>file copy: destination file the copy ends up at</description></item>
	/// <item><description>file rename: destination file the rename ends up at</description></item>
	/// </list>
	/// </remarks>
	public virtual string NewPath => newPath;

	/// <summary>Get the path associated with this file.</summary>
	/// <param name="side">which path to obtain.</param>
	/// <returns>name for this file.</returns>
	public virtual string GetPath(DiffEntry.Side side) {
		return side == DiffEntry.Side.Old ? OldPath : NewPath;
	}

	/// <summary>Get diff attribute</summary>
	/// <value>the <see cref="Attribute"/> determining filters to be applied.</value>
	public virtual Attribute DiffAttribute => diffAttribute;

	/// <summary>Get the old file mode</summary>
	/// <value>the old file mode, if described in the patch</value>
	public virtual FileMode OldMode => oldMode;

	/// <summary>Get the new file mode</summary>
	/// <value>the new file mode, if described in the patch</value>
	public virtual FileMode NewMode => newMode;

	/// <summary>Get the mode associated with this file.</summary>
	/// <param name="side">which mode to obtain.</param>
	/// <returns>the mode.</returns>
	public virtual FileMode GetMode(DiffEntry.Side side) {
		return side == DiffEntry.Side.Old ? OldMode : NewMode;
	}

	/// <summary>Get the change type</summary>
	/// <returns>the type of change this patch makes on <see cref="DiffEntry.NewPath"/></returns>
	public virtual DiffEntry.ChangeType GetChangeType() {
		return changeType;
	}

	/// <summary>Get similarity score</summary>
	/// <value>
	/// similarity score between <see cref="DiffEntry.OldPath"/> and
	///         <see cref="DiffEntry.NewPath"/> if <see cref="DiffEntry.GetChangeType"/> is
	///         <see cref="DiffEntry.ChangeType.Copy"/> or
	///         <see cref="DiffEntry.ChangeType.Rename"/>.
	/// </value>
	public virtual int Score => score;

	/// <summary>Get the old object id from the <c>index</c>.</summary>
	/// <value>the object id; null if there is no index line</value>
	public virtual AbbreviatedObjectId OldId => oldId;

	/// <summary>Get the new object id from the <c>index</c>.</summary>
	/// <value>the object id; null if there is no index line</value>
	public virtual AbbreviatedObjectId NewId => newId;

	/// <summary>
	/// Whether the mark tree filter with the specified index matched during scan
	/// or not, see <see cref="DiffEntry.Scan"/>. Example:
	/// </summary>
	/// <param name="index">
	/// the index of the tree filter to check for (must be between 0
	///            and <c>java.lang.Integer.SIZE</c>).
	/// </param>
	/// <returns>a boolean.</returns>
	/// <remarks>
	/// <code>
	/// TreeFilter filterA = ...;
	/// TreeFilter filterB = ...;
	/// List&lt;DiffEntry&gt; entries = DiffEntry.scan(walk, false, filterA, filterB);
	/// DiffEntry entry = entries.get(0);
	/// boolean filterAMatched = entry.isMarked(0);
	/// boolean filterBMatched = entry.isMarked(1);
	/// </code>
	/// <para>
	/// Note that 0 corresponds to filterA because it was the first filter that
	/// was passed to scan.
	/// </para><para>
	/// To query more than one flag at once, see <see cref="DiffEntry.TreeFilterMarks"/>.</para>
	/// </remarks>
	public virtual bool IsMarked(int index) {
		return (treeFilterMarks & (1L << index)) != 0;
	}

	/// <summary>
	/// Get the raw tree filter marks, as set during
	/// <see cref="DiffEntry.Scan"/>. See
	/// <see cref="DiffEntry.IsMarked"/> to query each mark individually.
	/// </summary>
	/// <value>the bitset of tree filter marks</value>
	public virtual int TreeFilterMarks => treeFilterMarks;

	/// <summary>Get the object id.</summary>
	/// <param name="side">the side of the id to get.</param>
	/// <returns>the object id; null if there is no index line</returns>
	public virtual AbbreviatedObjectId GetId(DiffEntry.Side side) {
		return side == DiffEntry.Side.Old ? OldId : NewId;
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
