/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using MutableInteger = NGit.Util.MutableInteger;
using ObjectInserter = NGit.ObjectInserter;
using RawParseUtils = NGit.Util.RawParseUtils;
using TreeFormatter = NGit.TreeFormatter;
using UnmergedPathException = NGit.Errors.UnmergedPathException;

/// <summary>
/// Single tree record from the 'TREE' <see cref="DirCache"/>
/// extension.
/// </summary>
/// <remarks>
/// <para>
/// A valid cache tree record contains the object id of a tree object and the
/// total number of <see cref="DirCacheEntry"/> instances
/// (counted recursively) from the DirCache contained within the tree. This
/// information facilitates faster traversal of the index and quicker generation
/// of tree objects prior to creating a new commit.
/// </para><para>
/// An invalid cache tree record indicates a known subtree whose file entries
/// have changed in ways that cause the tree to no longer have a known object id.
/// Invalid cache tree records must be revalidated prior to use.</para>
/// </remarks>
public class DirCacheTree {
	[Sharpen.JavaName("NO_NAME")] private static readonly byte[] NoName = new byte[] {  };

	[Sharpen.JavaName("NO_CHILDREN")] private static readonly DirCacheTree[] NoChildren = new DirCacheTree[] {  };

	[Sharpen.JavaName("TREE_CMP")] private static readonly Comparator<DirCacheTree> TreeCmp = new ComparatorLambda<DirCacheTree>((o1, o2) => {
		byte[] a = o1.encodedName;
		byte[] b = o2.encodedName;
		int aLen = a.Length;
		int bLen = b.Length;
		int cPos;
		for (cPos = 0; cPos < aLen && cPos < bLen; cPos++) {
			int cmp = (a[cPos] & 0xff) - (b[cPos] & 0xff);
			if (cmp != 0) {
				return cmp;
			}
		}
		if (aLen == bLen) {
			return 0;
		}
		if (aLen < bLen) {
			return '/' - (b[cPos] & 0xff);
		}
		return (a[cPos] & 0xff) - '/';
	});

	/// <summary>Tree this tree resides in; null if we are the root.</summary>
	private DirCacheTree parent;

	/// <summary>Name of this tree within its parent.</summary>
	internal byte[] encodedName;

	/// <summary>Number of <see cref="DirCacheEntry"/> records that belong to this tree.</summary>
	private int entrySpan;

	/// <summary>Unique SHA-1 of this tree; null if invalid.</summary>
	private global::NGit.ObjectId id;

	/// <summary>Child trees, if any, sorted by <c>encodedName</c>.</summary>
	private DirCacheTree[] children;

	/// <summary>Number of valid children in <c>children</c>.</summary>
	private int childCnt;

	internal DirCacheTree() {
		encodedName = NoName;
		children = NoChildren;
		childCnt = 0;
		entrySpan = -1;
	}

	private DirCacheTree(DirCacheTree myParent, byte[] path, int pathOff, int pathLen) {
		parent = myParent;
		encodedName = new byte[pathLen];
		JavaSystem.Arraycopy(path, pathOff, encodedName, 0, pathLen);
		children = NoChildren;
		childCnt = 0;
		entrySpan = -1;
	}

	internal DirCacheTree(byte[] @in, MutableInteger off, DirCacheTree myParent) {
		parent = myParent;
		int ptr = RawParseUtils.Next(@in, off.value, '\u0000');
		int nameLen = ptr - off.value - 1;
		if (nameLen > 0) {
			encodedName = new byte[nameLen];
			JavaSystem.Arraycopy(@in, off.value, encodedName, 0, nameLen);
		}
		else {
			encodedName = NoName;
		}
		entrySpan = RawParseUtils.ParseBase10(@in, ptr, off);
		int subcnt = RawParseUtils.ParseBase10(@in, off.value, off);
		off.value = RawParseUtils.Next(@in, off.value, '\n');
		if (entrySpan >= 0) {
			// Valid trees have a positive entry count and an id of a
			// tree object that should exist in the object database.
			//
			id = global::NGit.ObjectId.FromRaw(@in, off.value);
			off.value += Constants.ObjectIdLength;
		}
		if (subcnt > 0) {
			bool alreadySorted = true;
			children = new DirCacheTree[subcnt];
			for (int i = 0; i < subcnt; i++) {
				children[i] = new DirCacheTree(@in, off, this);
				// C Git's ordering differs from our own; it prefers to
				// sort by length first. This sometimes produces a sort
				// we do not desire. On the other hand it may have been
				// created by us, and be sorted the way we want.
				//
				if (alreadySorted && i > 0 && TreeCmp.Compare(children[i - 1], children[i]) > 0) {
					alreadySorted = false;
				}
			}
			if (!alreadySorted) {
				Arrays.Sort<DirCacheTree>(children, 0, subcnt, TreeCmp);
			}
		}
		else {
			// Leaf level trees have no children, only (file) entries.
			//
			children = NoChildren;
		}
		childCnt = subcnt;
	}

	internal virtual void Write(byte[] tmp, OutputStream os) {
		int ptr = tmp.Length;
		tmp[--ptr] = unchecked((byte)('\n'));
		ptr = RawParseUtils.FormatBase10(tmp, ptr, childCnt);
		tmp[--ptr] = unchecked((byte)(' '));
		ptr = RawParseUtils.FormatBase10(tmp, ptr, IsValid ? entrySpan : -1);
		tmp[--ptr] = 0;
		os.Write(encodedName);
		os.Write(tmp, ptr, tmp.Length - ptr);
		if (IsValid) {
			id.CopyRawTo(tmp, 0);
			os.Write(tmp, 0, Constants.ObjectIdLength);
		}
		for (int i = 0; i < childCnt; i++) {
			children[i].Write(tmp, os);
		}
	}

	/// <summary>Determine if this cache is currently valid.</summary>
	/// <value>
	/// true if this tree is knows key details about itself; false if the
	///         tree needs to be regenerated.
	/// </value>
	/// <remarks>
	/// A valid cache tree knows how many
	/// <see cref="DirCacheEntry"/> instances from the parent
	/// <see cref="DirCache"/> reside within this tree
	/// (recursively enumerated). It also knows the object id of the tree, as the
	/// tree should be readily available from the repository's object database.
	/// </remarks>
	public virtual bool IsValid => id != null;

	/// <summary>Get the number of entries this tree spans within the DirCache.</summary>
	/// <value>total number of entries (recursively) contained within this tree.</value>
	/// <remarks>
	/// If this tree is not valid (see <see cref="DirCacheTree.IsValid"/>) this method's return
	/// value is always strictly negative (less than 0) but is otherwise an
	/// undefined result.
	/// </remarks>
	public virtual int EntrySpan => entrySpan;

	/// <summary>Get the number of cached subtrees contained within this tree.</summary>
	/// <value>number of child trees available through this tree.</value>
	public virtual int ChildCount => childCnt;

	/// <summary>Get the i-th child cache tree.</summary>
	/// <param name="i">index of the child to obtain.</param>
	/// <returns>the child tree.</returns>
	public virtual DirCacheTree GetChild(int i) {
		return children[i];
	}

	/// <summary>Get the tree's ObjectId.</summary>
	/// <value>ObjectId of this tree or null.</value>
	/// <remarks>If <see cref="DirCacheTree.IsValid"/> returns false this method will return null.</remarks>
	public virtual global::NGit.ObjectId ObjectId => id;

	/// <summary>Get the tree's name within its parent.</summary>
	/// <value>name of the tree. This does not contain any '/' characters.</value>
	/// <remarks>
	/// This method is not very efficient and is primarily meant for debugging
	/// and final output generation. Applications should try to avoid calling it,
	/// and if invoked do so only once per interesting entry, where the name is
	/// absolutely required for correct function.
	/// </remarks>
	public virtual string NameString {
		get {
			ByteBuffer bb = ByteBuffer.Wrap(encodedName);
			return StandardCharsets.UTF_8.Decode(bb).ToString();
		}
	}

	/// <summary>Get the tree's path within the repository.</summary>
	/// <value>
	/// path of the tree, relative to the repository root. If this is not
	///         the root tree the path ends with '/'. The root tree's path string
	///         is the empty string ("").
	/// </value>
	/// <remarks>
	/// This method is not very efficient and is primarily meant for debugging
	/// and final output generation. Applications should try to avoid calling it,
	/// and if invoked do so only once per interesting entry, where the name is
	/// absolutely required for correct function.
	/// </remarks>
	public virtual string PathString {
		get {
			StringBuilder r = new StringBuilder();
			AppendName(r);
			return r.ToString();
		}
	}

	/// <summary>Write (if necessary) this tree to the object store.</summary>
	/// <param name="cache">the complete cache from DirCache.</param>
	/// <param name="cIdx">
	/// first position of <c>cache</c> that is a member of this
	///            tree. The path of <c>cache[cacheIdx].path</c> for the
	///            range <c>[0,pathOff-1)</c> matches the complete path of
	///            this tree, from the root of the repository.
	/// </param>
	/// <param name="pathOffset">
	/// number of bytes of <c>cache[cacheIdx].path</c> that
	///            matches this tree's path. The value at array position
	///            <c>cache[cacheIdx].path[pathOff-1]</c> is always '/' if
	///            <c>pathOff</c> is &gt; 0.
	/// </param>
	/// <param name="ow">the writer to use when serializing to the store.</param>
	/// <returns>identity of this tree.</returns>
	/// <exception cref="UnmergedPathException">
	/// one or more paths contain higher-order stages (stage &gt; 0),
	///             which cannot be stored in a tree object.
	/// </exception>
	/// <exception cref="System.IO.IOException">an unexpected error occurred writing to the object store.</exception>
	internal virtual global::NGit.ObjectId WriteTree(DirCacheEntry[] cache, int cIdx, int pathOffset, ObjectInserter ow) {
		if (id == null) {
			int endIdx = cIdx + entrySpan;
			TreeFormatter fmt = new TreeFormatter(ComputeSize(cache, cIdx, pathOffset, ow));
			int childIdx = 0;
			int entryIdx = cIdx;
			while (entryIdx < endIdx) {
				DirCacheEntry e = cache[entryIdx];
				byte[] ep = e.path;
				if (childIdx < childCnt) {
					DirCacheTree st = children[childIdx];
					if (st.Contains(ep, pathOffset, ep.Length)) {
						fmt.Append(st.encodedName, FileMode.Tree, st.id);
						entryIdx += st.entrySpan;
						childIdx++;
						continue;
					}
				}
				fmt.Append(ep, pathOffset, ep.Length - pathOffset, e.FileMode, e.IdBuffer(), e.IdOffset());
				entryIdx++;
			}
			id = ow.Insert(fmt);
		}
		return id;
	}

	private int ComputeSize(DirCacheEntry[] cache, int cIdx, int pathOffset, ObjectInserter ow) {
		int endIdx = cIdx + entrySpan;
		int childIdx = 0;
		int entryIdx = cIdx;
		int size = 0;
		while (entryIdx < endIdx) {
			DirCacheEntry e = cache[entryIdx];
			if (e.Stage != 0) {
				throw new UnmergedPathException(e);
			}
			byte[] ep = e.path;
			if (childIdx < childCnt) {
				DirCacheTree st = children[childIdx];
				if (st.Contains(ep, pathOffset, ep.Length)) {
					int stOffset = pathOffset + st.NameLength() + 1;
					st.WriteTree(cache, entryIdx, stOffset, ow);
					size += TreeFormatter.EntrySize(FileMode.Tree, st.NameLength());
					entryIdx += st.entrySpan;
					childIdx++;
					continue;
				}
			}
			size += TreeFormatter.EntrySize(e.FileMode, ep.Length - pathOffset);
			entryIdx++;
		}
		return size;
	}

	private void AppendName(StringBuilder r) {
		if (parent != null) {
			parent.AppendName(r);
			r.Append(NameString);
			r.Append('/');
		}
		else if (NameLength() > 0) {
			r.Append(NameString);
			r.Append('/');
		}
	}

	internal int NameLength() {
		return encodedName.Length;
	}

	internal bool Contains(byte[] a, int aOff, int aLen) {
		byte[] e = encodedName;
		int eLen = e.Length;
		for (int eOff = 0; eOff < eLen && aOff < aLen; eOff++, aOff++) {
			if (e[eOff] != a[aOff]) {
				return false;
			}
		}
		if (aOff >= aLen) {
			return false;
		}
		return a[aOff] == '/';
	}

	/// <summary>Update (if necessary) this tree's entrySpan.</summary>
	/// <param name="cache">the complete cache from DirCache.</param>
	/// <param name="cCnt">
	/// number of entries in <c>cache</c> that are valid for
	///            iteration.
	/// </param>
	/// <param name="cIdx">
	/// first position of <c>cache</c> that is a member of this
	///            tree. The path of <c>cache[cacheIdx].path</c> for the
	///            range <c>[0,pathOff-1)</c> matches the complete path of
	///            this tree, from the root of the repository.
	/// </param>
	/// <param name="pathOff">
	/// number of bytes of <c>cache[cacheIdx].path</c> that
	///            matches this tree's path. The value at array position
	///            <c>cache[cacheIdx].path[pathOff-1]</c> is always '/' if
	///            <c>pathOff</c> is &gt; 0.
	/// </param>
	internal virtual void Validate(DirCacheEntry[] cache, int cCnt, int cIdx, int pathOff) {
		if (entrySpan >= 0 && cIdx + entrySpan <= cCnt) {
			// If we are valid, our children are also valid.
			// We have no need to validate them.
			//
			return;
		}
		entrySpan = 0;
		if (cCnt == 0) {
			// Special case of an empty index, and we are the root tree.
			//
			return;
		}
		byte[] firstPath = cache[cIdx].path;
		int stIdx = 0;
		while (cIdx < cCnt) {
			byte[] currPath = cache[cIdx].path;
			if (pathOff > 0 && !Peq(firstPath, currPath, pathOff)) {
				// The current entry is no longer in this tree. Our
				// span is updated and the remainder goes elsewhere.
				//
				break;
			}
			DirCacheTree st = stIdx < childCnt ? children[stIdx] : null;
			int cc = Namecmp(currPath, pathOff, st);
			if (cc > 0) {
				// This subtree is now empty.
				//
				RemoveChild(stIdx);
				continue;
			}
			if (cc < 0) {
				int p = Slash(currPath, pathOff);
				if (p < 0) {
					// The entry has no '/' and thus is directly in this
					// tree. Count it as one of our own.
					//
					cIdx++;
					entrySpan++;
					continue;
				}
				// Build a new subtree for this entry.
				//
				st = new DirCacheTree(this, currPath, pathOff, p - pathOff);
				InsertChild(stIdx, st);
			}
			// The entry is contained in this subtree.
			//
			System.Diagnostics.Debug.Assert((st != null));
			st.Validate(cache, cCnt, cIdx, pathOff + st.NameLength() + 1);
			cIdx += st.entrySpan;
			entrySpan += st.entrySpan;
			stIdx++;
		}
		// None of our remaining children can be in this tree
		// as the current cache entry is after our own name.
		//
		while (stIdx < childCnt) {
			RemoveChild(childCnt - 1);
		}
	}

	private void InsertChild(int stIdx, DirCacheTree st) {
		DirCacheTree[] c = children;
		if (childCnt + 1 <= c.Length) {
			if (stIdx < childCnt) {
				JavaSystem.Arraycopy(c, stIdx, c, stIdx + 1, childCnt - stIdx);
			}
			c[stIdx] = st;
			childCnt++;
			return;
		}
		int n = c.Length;
		DirCacheTree[] a = new DirCacheTree[n + 1];
		if (stIdx > 0) {
			JavaSystem.Arraycopy(c, 0, a, 0, stIdx);
		}
		a[stIdx] = st;
		if (stIdx < n) {
			JavaSystem.Arraycopy(c, stIdx, a, stIdx + 1, n - stIdx);
		}
		children = a;
		childCnt++;
	}

	private void RemoveChild(int stIdx) {
		int n = --childCnt;
		if (stIdx < n) {
			JavaSystem.Arraycopy(children, stIdx + 1, children, stIdx, n - stIdx);
		}
		children[n] = null;
	}

	internal static bool Peq(byte[] a, byte[] b, int aLen) {
		if (b.Length < aLen) {
			return false;
		}
		for (aLen--; aLen >= 0; aLen--) {
			if (a[aLen] != b[aLen]) {
				return false;
			}
		}
		return true;
	}

	private static int Namecmp(byte[] a, int aPos, DirCacheTree ct) {
		if (ct == null) {
			return -1;
		}
		byte[] b = ct.encodedName;
		int aLen = a.Length;
		int bLen = b.Length;
		int bPos = 0;
		for (; aPos < aLen && bPos < bLen; aPos++, bPos++) {
			int cmp = (a[aPos] & 0xff) - (b[bPos] & 0xff);
			if (cmp != 0) {
				return cmp;
			}
		}
		if (bPos == bLen) {
			return a[aPos] == '/' ? 0 : -1;
		}
		return aLen - bLen;
	}

	private static int Slash(byte[] a, int aPos) {
		int aLen = a.Length;
		for (; aPos < aLen; aPos++) {
			if (a[aPos] == '/') {
				return aPos;
			}
		}
		return -1;
	}

	public override string ToString() {
		return NameString;
	}
}
