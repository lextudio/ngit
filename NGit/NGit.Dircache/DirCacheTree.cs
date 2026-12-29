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
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using RawParseUtils = NGit.Util.RawParseUtils;
using TreeFormatter = NGit.TreeFormatter;
using UnmergedPathException = NGit.Errors.UnmergedPathException;

/*
 * Single tree record from the 'TREE' {@link org.eclipse.jgit.dircache.DirCache}
 * extension.
 * <p>
 * A valid cache tree record contains the object id of a tree object and the
 * total number of {@link org.eclipse.jgit.dircache.DirCacheEntry} instances
 * (counted recursively) from the DirCache contained within the tree. This
 * information facilitates faster traversal of the index and quicker generation
 * of tree objects prior to creating a new commit.
 * <p>
 * An invalid cache tree record indicates a known subtree whose file entries
 * have changed in ways that cause the tree to no longer have a known object id.
 * Invalid cache tree records must be revalidated prior to use.
 */
public class DirCacheTree {
	private static readonly byte[] NO_NAME = new byte[] {  };

	private static readonly DirCacheTree[] NO_CHILDREN = new DirCacheTree[] {  };

	private static readonly Comparator<DirCacheTree> TREE_CMP = new ComparatorLambda<DirCacheTree>((o1, o2) => {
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

	/* Tree this tree resides in; null if we are the root. */
	private DirCacheTree parent;

	/* Name of this tree within its parent. */
	internal byte[] encodedName;

	/* Number of {@link DirCacheEntry} records that belong to this tree. */
	private int entrySpan;

	/* Unique SHA-1 of this tree; null if invalid. */
	private ObjectId id;

	/* Child trees, if any, sorted by {@link #encodedName}. */
	private DirCacheTree[] children;

	/* Number of valid children in {@link #children}. */
	private int childCnt;

	internal DirCacheTree() {
		encodedName = NO_NAME;
		children = NO_CHILDREN;
		childCnt = 0;
		entrySpan = -1;
	}

	private DirCacheTree(DirCacheTree myParent, byte[] path, int pathOff, int pathLen) {
		parent = myParent;
		encodedName = new byte[pathLen];
		JavaSystem.Arraycopy(path, pathOff, encodedName, 0, pathLen);
		children = NO_CHILDREN;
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
			encodedName = NO_NAME;
		}
		entrySpan = RawParseUtils.ParseBase10(@in, ptr, off);
		int subcnt = RawParseUtils.ParseBase10(@in, off.value, off);
		off.value = RawParseUtils.Next(@in, off.value, '\n');
		if (entrySpan >= 0) {
			// Valid trees have a positive entry count and an id of a
			// tree object that should exist in the object database.
			//
			id = ObjectId.FromRaw(@in, off.value);
			off.value += Constants.OBJECT_ID_LENGTH;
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
				if (alreadySorted && i > 0 && TREE_CMP.Compare(children[i - 1], children[i]) > 0) {
					alreadySorted = false;
				}
			}
			if (!alreadySorted) {
				Arrays.Sort<DirCacheTree>(children, 0, subcnt, TREE_CMP);
			}
		}
		else {
			// Leaf level trees have no children, only (file) entries.
			//
			children = NO_CHILDREN;
		}
		childCnt = subcnt;
	}

	internal virtual void Write(byte[] tmp, OutputStream os) {
		int ptr = tmp.Length;
		tmp[--ptr] = unchecked((byte)('\n'));
		ptr = RawParseUtils.FormatBase10(tmp, ptr, childCnt);
		tmp[--ptr] = unchecked((byte)(' '));
		ptr = RawParseUtils.FormatBase10(tmp, ptr, IsValid() ? entrySpan : -1);
		tmp[--ptr] = 0;
		os.Write(encodedName);
		os.Write(tmp, ptr, tmp.Length - ptr);
		if (IsValid()) {
			id.CopyRawTo(tmp, 0);
			os.Write(tmp, 0, Constants.OBJECT_ID_LENGTH);
		}
		for (int i = 0; i < childCnt; i++) {
			children[i].Write(tmp, os);
		}
	}

	/*
	 * Determine if this cache is currently valid.
	 * <p>
	 * A valid cache tree knows how many
	 * {@link org.eclipse.jgit.dircache.DirCacheEntry} instances from the parent
	 * {@link org.eclipse.jgit.dircache.DirCache} reside within this tree
	 * (recursively enumerated). It also knows the object id of the tree, as the
	 * tree should be readily available from the repository's object database.
	 *
	 * @return true if this tree is knows key details about itself; false if the
	 *         tree needs to be regenerated.
	 */
	public virtual bool IsValid() {
		return id != null;
	}

	/*
	 * Get the number of entries this tree spans within the DirCache.
	 * <p>
	 * If this tree is not valid (see {@link #isValid()}) this method's return
	 * value is always strictly negative (less than 0) but is otherwise an
	 * undefined result.
	 *
	 * @return total number of entries (recursively) contained within this tree.
	 */
	public virtual int GetEntrySpan() {
		return entrySpan;
	}

	/*
	 * Get the number of cached subtrees contained within this tree.
	 *
	 * @return number of child trees available through this tree.
	 */
	public virtual int GetChildCount() {
		return childCnt;
	}

	/*
	 * Get the i-th child cache tree.
	 *
	 * @param i
	 *            index of the child to obtain.
	 * @return the child tree.
	 */
	public virtual DirCacheTree GetChild(int i) {
		return children[i];
	}

	/*
	 * Get the tree's ObjectId.
	 * <p>
	 * If {@link #isValid()} returns false this method will return null.
	 *
	 * @return ObjectId of this tree or null.
	 * @since 4.3
	 */
	public virtual ObjectId GetObjectId() {
		return id;
	}

	/*
	 * Get the tree's name within its parent.
	 * <p>
	 * This method is not very efficient and is primarily meant for debugging
	 * and final output generation. Applications should try to avoid calling it,
	 * and if invoked do so only once per interesting entry, where the name is
	 * absolutely required for correct function.
	 *
	 * @return name of the tree. This does not contain any '/' characters.
	 */
	public virtual string GetNameString() {
		ByteBuffer bb = ByteBuffer.Wrap(encodedName);
		return StandardCharsets.UTF_8.Decode(bb).ToString();
	}

	/*
	 * Get the tree's path within the repository.
	 * <p>
	 * This method is not very efficient and is primarily meant for debugging
	 * and final output generation. Applications should try to avoid calling it,
	 * and if invoked do so only once per interesting entry, where the name is
	 * absolutely required for correct function.
	 *
	 * @return path of the tree, relative to the repository root. If this is not
	 *         the root tree the path ends with '/'. The root tree's path string
	 *         is the empty string ("").
	 */
	public virtual string GetPathString() {
		StringBuilder r = new StringBuilder();
		AppendName(r);
		return r.ToString();
	}

	/*
	 * Write (if necessary) this tree to the object store.
	 *
	 * @param cache
	 *            the complete cache from DirCache.
	 * @param cIdx
	 *            first position of <code>cache</code> that is a member of this
	 *            tree. The path of <code>cache[cacheIdx].path</code> for the
	 *            range <code>[0,pathOff-1)</code> matches the complete path of
	 *            this tree, from the root of the repository.
	 * @param pathOffset
	 *            number of bytes of <code>cache[cacheIdx].path</code> that
	 *            matches this tree's path. The value at array position
	 *            <code>cache[cacheIdx].path[pathOff-1]</code> is always '/' if
	 *            <code>pathOff</code> is &gt; 0.
	 * @param ow
	 *            the writer to use when serializing to the store.
	 * @return identity of this tree.
	 * @throws UnmergedPathException
	 *             one or more paths contain higher-order stages (stage &gt; 0),
	 *             which cannot be stored in a tree object.
	 * @throws IOException
	 *             an unexpected error occurred writing to the object store.
	 */
	internal virtual ObjectId WriteTree(DirCacheEntry[] cache, int cIdx, int pathOffset, ObjectInserter ow) {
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
						fmt.Append(st.encodedName, FileMode.TREE, st.id);
						entryIdx += st.entrySpan;
						childIdx++;
						continue;
					}
				}
				fmt.Append(ep, pathOffset, ep.Length - pathOffset, e.GetFileMode(), e.IdBuffer(), e.IdOffset());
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
			if (e.GetStage() != 0) {
				throw new UnmergedPathException(e);
			}
			byte[] ep = e.path;
			if (childIdx < childCnt) {
				DirCacheTree st = children[childIdx];
				if (st.Contains(ep, pathOffset, ep.Length)) {
					int stOffset = pathOffset + st.NameLength() + 1;
					st.WriteTree(cache, entryIdx, stOffset, ow);
					size += TreeFormatter.EntrySize(FileMode.TREE, st.NameLength());
					entryIdx += st.entrySpan;
					childIdx++;
					continue;
				}
			}
			size += TreeFormatter.EntrySize(e.GetFileMode(), ep.Length - pathOffset);
			entryIdx++;
		}
		return size;
	}

	private void AppendName(StringBuilder r) {
		if (parent != null) {
			parent.AppendName(r);
			r.Append(GetNameString());
			r.Append('/');
		}
		else if (NameLength() > 0) {
			r.Append(GetNameString());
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

	/*
	 * Update (if necessary) this tree's entrySpan.
	 *
	 * @param cache
	 *            the complete cache from DirCache.
	 * @param cCnt
	 *            number of entries in <code>cache</code> that are valid for
	 *            iteration.
	 * @param cIdx
	 *            first position of <code>cache</code> that is a member of this
	 *            tree. The path of <code>cache[cacheIdx].path</code> for the
	 *            range <code>[0,pathOff-1)</code> matches the complete path of
	 *            this tree, from the root of the repository.
	 * @param pathOff
	 *            number of bytes of <code>cache[cacheIdx].path</code> that
	 *            matches this tree's path. The value at array position
	 *            <code>cache[cacheIdx].path[pathOff-1]</code> is always '/' if
	 *            <code>pathOff</code> is &gt; 0.
	 */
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
		return GetNameString();
	}
}
