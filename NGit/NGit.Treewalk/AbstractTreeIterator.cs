/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using AttributesHandler = NGit.Attributes.AttributesHandler;
using AttributesNode = NGit.Attributes.AttributesNode;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCacheCheckout = NGit.Dircache.DirCacheCheckout;
using FileMode = NGit.FileMode;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using Paths = NGit.Util.Paths;
using StopWalkException = NGit.Errors.StopWalkException;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>Walks a Git tree (directory) in Git sort order.</summary>
/// <seealso cref="CanonicalTreeParser"/>
/// <remarks>
/// <para>
/// A new iterator instance should be positioned on the first entry, or at eof.
/// Data for the first entry (if not at eof) should be available immediately.
/// </para><para>
/// Implementors must walk a tree in the Git sort order, which has the following
/// odd sorting:
/// </para><list type="number">
/// <item><description>A.c</description></item>
/// <item><description>A/c</description></item>
/// <item><description>A0c</description></item>
/// </list>
/// <para>
/// In the second item, <c>A</c> is the name of a subtree and
/// <c>c</c> is a file within that subtree. The other two items are files
/// in the root level tree.</para>
/// </remarks>
public abstract class AbstractTreeIterator {
	/// <summary>Default size for the <see cref="AbstractTreeIterator.path"/> buffer.</summary>
	[Sharpen.JavaName("DEFAULT_PATH_SIZE")] protected internal const int DefaultPathSize = 128;

	/// <summary>A dummy object id buffer that matches the zero ObjectId.</summary>
	protected internal static readonly byte[] zeroid = new byte[Constants.ObjectIdLength];

	/// <summary>Iterator for the parent tree; null if we are the root iterator.</summary>
	/// <remarks>Used by <see cref="TreeWalk"/> and <see cref="AttributesHandler"/></remarks>
	public readonly AbstractTreeIterator parent;

	/// <summary>The iterator this current entry is path equal to.</summary>
	internal AbstractTreeIterator matches;

	/// <summary>Parsed rules of .gitattributes file if it exists.</summary>
	protected internal AttributesNode attributesNode;

	/// <summary>Number of entries we moved forward to force a D/F conflict match.</summary>
	/// <seealso cref="NameConflictTreeWalk"/>
	internal int matchShift;

	/// <summary>Mode bits for the current entry.</summary>
	/// <seealso cref="FileMode"/>
	/// <remarks>
	/// A numerical value from FileMode is usually faster for an iterator to
	/// obtain from its data source so this is the preferred representation.
	/// </remarks>
	protected internal int mode;

	/// <summary>Path buffer for the current entry.</summary>
	/// <remarks>
	/// This buffer is pre-allocated at the start of walking and is shared from
	/// parent iterators down into their subtree iterators. The sharing allows
	/// the current entry to always be a full path from the root, while each
	/// subtree only needs to populate the part that is under their control.
	/// </remarks>
	protected internal byte[] path;

	/// <summary>Position within <see cref="AbstractTreeIterator.path"/> this iterator starts writing at.</summary>
	/// <remarks>
	/// This is the first offset in <see cref="AbstractTreeIterator.path"/> that this iterator must
	/// populate during <see cref="AbstractTreeIterator.Next"/>. At the root level (when <see cref="AbstractTreeIterator.parent"/>
	/// is null) this is 0. For a subtree iterator the index before this position
	/// should have the value '/'.
	/// </remarks>
	protected internal readonly int pathOffset;

	/// <summary>Total length of the current entry's complete path from the root.</summary>
	/// <remarks>
	/// This is the number of bytes within <see cref="AbstractTreeIterator.path"/> that pertain to the
	/// current entry. Values at this index through the end of the array are
	/// garbage and may be randomly populated from prior entries.
	/// </remarks>
	protected internal int pathLen;

	/// <summary>Create a new iterator with no parent.</summary>
	protected internal AbstractTreeIterator() {
		parent = null;
		path = new byte[DefaultPathSize];
		pathOffset = 0;
	}

	/// <summary>Create a new iterator with no parent and a prefix.</summary>
	/// <param name="prefix">
	/// position of this iterator in the repository tree. The value
	///            may be null or the empty string to indicate the prefix is the
	///            root of the repository. A trailing slash ('/') is
	///            automatically appended if the prefix does not end in '/'.
	/// </param>
	/// <remarks>
	/// The prefix path supplied is inserted in front of all paths generated by
	/// this iterator. It is intended to be used when an iterator is being
	/// created for a subsection of an overall repository and needs to be
	/// combined with other iterators that are created to run over the entire
	/// repository namespace.
	/// </remarks>
	protected internal AbstractTreeIterator(string prefix) {
		parent = null;
		if (prefix != null && prefix.Length > 0) {
			ByteBuffer b;
			b = StandardCharsets.UTF_8.Encode(CharBuffer.Wrap(Strings.Chars(prefix)));
			pathLen = b.Limit();
			path = new byte[JavaMath.Max(DefaultPathSize, pathLen + 1)];
			b.Get(path, 0, pathLen);
			if (path[pathLen - 1] != '/') {
				path[pathLen++] = unchecked((byte)('/'));
			}
			pathOffset = pathLen;
		}
		else {
			path = new byte[DefaultPathSize];
			pathOffset = 0;
		}
	}

	/// <summary>Create a new iterator with no parent and a prefix.</summary>
	/// <param name="prefix">
	/// position of this iterator in the repository tree. The value
	///            may be null or the empty array to indicate the prefix is the
	///            root of the repository. A trailing slash ('/') is
	///            automatically appended if the prefix does not end in '/'.
	/// </param>
	/// <remarks>
	/// The prefix path supplied is inserted in front of all paths generated by
	/// this iterator. It is intended to be used when an iterator is being
	/// created for a subsection of an overall repository and needs to be
	/// combined with other iterators that are created to run over the entire
	/// repository namespace.
	/// </remarks>
	protected internal AbstractTreeIterator(byte[] prefix) {
		parent = null;
		if (prefix != null && prefix.Length > 0) {
			pathLen = prefix.Length;
			path = new byte[JavaMath.Max(DefaultPathSize, pathLen + 1)];
			JavaSystem.Arraycopy(prefix, 0, path, 0, pathLen);
			if (path[pathLen - 1] != '/') {
				path[pathLen++] = unchecked((byte)('/'));
			}
			pathOffset = pathLen;
		}
		else {
			path = new byte[DefaultPathSize];
			pathOffset = 0;
		}
	}

	/// <summary>Create an iterator for a subtree of an existing iterator.</summary>
	/// <param name="p">parent tree iterator.</param>
	protected internal AbstractTreeIterator(AbstractTreeIterator p) {
		parent = p;
		path = p.path;
		pathOffset = p.pathLen + 1;
		if (pathOffset > path.Length) {
			GrowPath(p.pathLen);
		}
		path[pathOffset - 1] = unchecked((byte)('/'));
	}

	/// <summary>Create an iterator for a subtree of an existing iterator.</summary>
	/// <param name="p">parent tree iterator.</param>
	/// <param name="childPath">
	/// path array to be used by the child iterator. This path must
	///            contain the path from the top of the walk to the first child
	///            and must end with a '/'.
	/// </param>
	/// <param name="childPathOffset">
	/// position within <c>childPath</c> where the child can
	///            insert its data. The value at
	///            <c>childPath[childPathOffset-1]</c> must be '/'.
	/// </param>
	/// <remarks>The caller is responsible for setting up the path of the child iterator.</remarks>
	protected internal AbstractTreeIterator(AbstractTreeIterator p, byte[] childPath, int childPathOffset) {
		parent = p;
		path = childPath;
		pathOffset = childPathOffset;
	}

	/// <summary>Grow the path buffer larger.</summary>
	/// <param name="len">
	/// number of live bytes in the path buffer. This many bytes will
	///            be moved into the larger buffer.
	/// </param>
	protected internal virtual void GrowPath(int len) {
		SetPathCapacity(path.Length << 1, len);
	}

	/// <summary>Ensure that path is capable to hold at least <c>capacity</c> bytes</summary>
	/// <param name="capacity">the amount of bytes to hold</param>
	/// <param name="len">the amount of live bytes in path buffer</param>
	protected internal virtual void EnsurePathCapacity(int capacity, int len) {
		if (path.Length >= capacity) {
			return;
		}
		byte[] o = path;
		int current = o.Length;
		int newCapacity = current;
		while (newCapacity < capacity && newCapacity > 0) {
			newCapacity <<= 1;
		}
		SetPathCapacity(newCapacity, len);
	}

	/// <summary>Set path buffer capacity to the specified size</summary>
	/// <param name="capacity">the new size</param>
	/// <param name="len">the amount of bytes to copy</param>
	private void SetPathCapacity(int capacity, int len) {
		byte[] o = path;
		byte[] n = new byte[capacity];
		JavaSystem.Arraycopy(o, 0, n, 0, len);
		for (AbstractTreeIterator p = this; p != null && p.path == o; p = p.parent) {
			p.path = n;
		}
	}

	/// <summary>Compare the path of this current entry to another iterator's entry.</summary>
	/// <param name="p">the other iterator to compare the path against.</param>
	/// <returns>
	/// -1 if this entry sorts first; 0 if the entries are equal; 1 if
	///         p's entry sorts first.
	/// </returns>
	public virtual int PathCompare(AbstractTreeIterator p) {
		return PathCompare(p, p.mode);
	}

	internal virtual int PathCompare(AbstractTreeIterator p, int pMode) {
		// Its common when we are a subtree for both parents to match;
		// when this happens everything in path[0..cPos] is known to
		// be equal and does not require evaluation again.
		//
		int cPos = AlreadyMatch(this, p);
		return PathCompare(p.path, cPos, p.pathLen, pMode, cPos);
	}

	/// <summary>Seek the iterator on a file, if present.</summary>
	/// <param name="name">file name to find (will not find a directory).</param>
	/// <returns>true if the file exists in this tree; false otherwise.</returns>
	/// <exception cref="CorruptObjectException">tree is invalid.</exception>
	public virtual bool FindFile(string name) {
		return FindFile(Constants.Encode(name));
	}

	/// <summary>Seek the iterator on a file, if present.</summary>
	/// <param name="name">file name to find (will not find a directory).</param>
	/// <returns>true if the file exists in this tree; false otherwise.</returns>
	/// <exception cref="CorruptObjectException">tree is invalid.</exception>
	public virtual bool FindFile(byte[] name) {
		for (; !Eof(); Next(1)) {
			int cmp = PathCompare(name, 0, name.Length, 0, pathOffset);
			if (cmp == 0) {
				return true;
			}
			else if (cmp > 0) {
				return false;
			}
		}
		return false;
	}

	/// <summary>Compare the path of this current entry to a raw buffer.</summary>
	/// <param name="buf">the raw path buffer.</param>
	/// <param name="pos">position to start reading the raw buffer.</param>
	/// <param name="end">one past the end of the raw buffer (length is end - pos).</param>
	/// <param name="pathMode">the mode of the path.</param>
	/// <returns>
	/// -1 if this entry sorts first; 0 if the entries are equal; 1 if
	///         p's entry sorts first.
	/// </returns>
	public virtual int PathCompare(byte[] buf, int pos, int end, int pathMode) {
		return PathCompare(buf, pos, end, pathMode, 0);
	}

	private int PathCompare(byte[] b, int bPos, int bEnd, int bMode, int aPos) {
		return Paths.Compare(path, aPos, pathLen, mode, b, bPos, bEnd, bMode);
	}

	private static int AlreadyMatch(AbstractTreeIterator a, AbstractTreeIterator b) {
		for (; ; ) {
			AbstractTreeIterator ap = a.parent;
			AbstractTreeIterator bp = b.parent;
			if (ap == null || bp == null) {
				return 0;
			}
			if (ap.matches == bp.matches) {
				return a.pathOffset;
			}
			a = ap;
			b = bp;
		}
	}

	/// <summary>Check if the current entry of both iterators has the same id.</summary>
	/// <param name="otherIterator">the other iterator to test against.</param>
	/// <returns>true if both iterators have the same object id; false otherwise.</returns>
	/// <remarks>
	/// This method is faster than <see cref="AbstractTreeIterator.GetEntryObjectId"/> as it does not
	/// require copying the bytes out of the buffers. A direct <see cref="AbstractTreeIterator.IdBuffer"/>
	/// compare operation is performed.
	/// </remarks>
	public virtual bool IdEqual(AbstractTreeIterator otherIterator) {
		return ObjectId.Equals(IdBuffer(), IdOffset(), otherIterator.IdBuffer(), otherIterator.IdOffset());
	}

	/// <summary>Whether the entry has a valid ObjectId.</summary>
	/// <returns><c>true</c> if the entry has a valid ObjectId.</returns>
	public abstract bool HasId();

	/// <summary>Get the object id of the current entry.</summary>
	/// <returns>an object id for the current entry.</returns>
	public virtual ObjectId GetEntryObjectId() {
		return ObjectId.FromRaw(IdBuffer(), IdOffset());
	}

	/// <summary>Obtain the ObjectId for the current entry.</summary>
	/// <param name="out">buffer to copy the object id into.</param>
	public virtual void GetEntryObjectId(MutableObjectId @out) {
		@out.FromRaw(IdBuffer(), IdOffset());
	}

	/// <summary>Get the file mode of the current entry.</summary>
	/// <value>the file mode of the current entry.</value>
	public virtual FileMode EntryFileMode => FileMode.FromBits(mode);

	/// <summary>Get the file mode of the current entry as bits.</summary>
	/// <value>the file mode of the current entry as bits.</value>
	public virtual int EntryRawMode => mode;

	/// <summary>Get path of the current entry, as a string.</summary>
	/// <value>path of the current entry, as a string.</value>
	public virtual string EntryPathString => TreeWalk.PathOf(this);

	/// <summary>Get the current entry path buffer.</summary>
	/// <value>the internal buffer holding the current path.</value>
	/// <remarks>
	/// Note that the returned byte[] has to be used together with
	/// <see cref="AbstractTreeIterator.EntryPathLength"/> (only use bytes up to this length).
	/// </remarks>
	public virtual byte[] EntryPathBuffer => path;

	/// <summary>Get length of the path in <see cref="AbstractTreeIterator.EntryPathBuffer"/>.</summary>
	/// <value>length of the path in <see cref="AbstractTreeIterator.EntryPathBuffer"/>.</value>
	public virtual int EntryPathLength => pathLen;

	/// <summary>Get the current entry's path hash code.</summary>
	/// <value>path hash code; any integer may be returned.</value>
	/// <remarks>
	/// This method computes a hash code on the fly for this path, the hash is
	/// suitable to cluster objects that may have similar paths together.
	/// </remarks>
	public virtual int EntryPathHashCode {
		get {
			int hash = 0;
			for (int i = JavaMath.Max(0, pathLen - 16); i < pathLen; i++) {
				byte c = path[i];
				if (c != ' ') {
					hash = (hash >>> 2) + ((sbyte)c << 24);
				}
			}
			return hash;
		}
	}

	/// <summary>Get the byte array buffer object IDs must be copied out of.</summary>
	/// <returns>byte array the implementation stores object IDs within.</returns>
	/// <seealso cref="AbstractTreeIterator.GetEntryObjectId"/>
	/// <remarks>
	/// The id buffer contains the bytes necessary to construct an ObjectId for
	/// the current entry of this iterator. The buffer can be the same buffer for
	/// all entries, or it can be a unique buffer per-entry. Implementations are
	/// encouraged to expose their private buffer whenever possible to reduce
	/// garbage generation and copying costs.
	/// </remarks>
	public abstract byte[] IdBuffer();

	/// <summary>
	/// Get the position within <see cref="AbstractTreeIterator.IdBuffer"/> of this entry's ObjectId.
	/// </summary>
	/// <returns>
	/// offset into the array returned by <see cref="AbstractTreeIterator.IdBuffer"/> where the
	///         ObjectId must be copied out of.
	/// </returns>
	public abstract int IdOffset();

	/// <summary>Create a new iterator for the current entry's subtree.</summary>
	/// <param name="reader">reader to load the tree data from.</param>
	/// <returns>a new parser that walks over the current subtree.</returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// the current entry is not actually a tree and cannot be parsed
	///             as though it were a tree.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	/// <remarks>
	/// The parent reference of the iterator must be <c>this</c>,
	/// otherwise the caller would not be able to exit out of the subtree
	/// iterator correctly and return to continue walking <c>this</c>.
	/// </remarks>
	public abstract AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader);

	/// <summary>Create a new iterator as though the current entry were a subtree.</summary>
	/// <returns>a new empty tree iterator.</returns>
	public virtual EmptyTreeIterator CreateEmptyTreeIterator() {
		return new EmptyTreeIterator(this);
	}

	/// <summary>Create a new iterator for the current entry's subtree.</summary>
	/// <param name="reader">reader to load the tree data from.</param>
	/// <param name="idBuffer">temporary ObjectId buffer for use by this method.</param>
	/// <returns>a new parser that walks over the current subtree.</returns>
	/// <exception cref="IncorrectObjectTypeException">
	/// the current entry is not actually a tree and cannot be parsed
	///             as though it were a tree.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	/// <remarks>
	/// The parent reference of the iterator must be <c>this</c>, otherwise
	/// the caller would not be able to exit out of the subtree iterator
	/// correctly and return to continue walking <c>this</c>.
	/// </remarks>
	public virtual AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader, MutableObjectId idBuffer) {
		return CreateSubtreeIterator(reader);
	}

	/// <summary>
	/// Position this iterator on the first entry.
	///
	/// The default implementation of this method uses <c>back(1)</c> until
	/// <c>first()</c> is true. This is most likely not the most efficient
	/// method of repositioning the iterator to its first entry, so subclasses
	/// are strongly encouraged to override the method.
	/// </summary>
	/// <exception cref="CorruptObjectException">the tree is invalid.</exception>
	public virtual void Reset() {
		while (!First()) {
			Back(1);
		}
	}

	/// <summary>Is this tree iterator positioned on its first entry?</summary>
	/// <returns>true if the iterator is positioned on the first entry.</returns>
	/// <remarks>
	/// <para>
	/// An iterator is positioned on the first entry if <c>back(1)</c>
	/// would be an invalid request as there is no entry before the current one.
	/// </para><para>
	/// An empty iterator (one with no entries) will be
	/// <c>first() &amp;&amp; eof()</c>.</para>
	/// </remarks>
	public abstract bool First();

	/// <summary>Is this tree iterator at its EOF point (no more entries)?</summary>
	/// <returns>true if we have walked all entries and have none left.</returns>
	/// <remarks>An iterator is at EOF if there is no current entry.</remarks>
	public abstract bool Eof();

	/// <summary>Move to next entry, populating this iterator with the entry data.</summary>
	/// <param name="delta">
	/// number of entries to move the iterator by. Must be a positive,
	///            non-zero integer.
	/// </param>
	/// <exception cref="CorruptObjectException">the tree is invalid.</exception>
	/// <remarks>
	/// <para>
	/// The delta indicates how many moves forward should occur. The most common
	/// delta is 1 to move to the next entry.
	/// </para><para>
	/// Implementations must populate the following members:
	/// </para><list type="bullet">
	/// <item><description><see cref="AbstractTreeIterator.mode"/></description></item>
	/// <item><description><see cref="AbstractTreeIterator.path"/> (from <see cref="AbstractTreeIterator.pathOffset"/> to <see cref="AbstractTreeIterator.pathLen"/>)</description></item>
	/// <item><description><see cref="AbstractTreeIterator.pathLen"/></description></item>
	/// </list>
	/// as well as any implementation dependent information necessary to
	/// accurately return data from <see cref="AbstractTreeIterator.IdBuffer"/> and <see cref="AbstractTreeIterator.IdOffset"/>
	/// when demanded.
	/// </remarks>
	public abstract void Next(int delta);

	/// <summary>Move to prior entry, populating this iterator with the entry data.</summary>
	/// <param name="delta">
	/// number of entries to move the iterator by. Must be a positive,
	///            non-zero integer.
	/// </param>
	/// <exception cref="CorruptObjectException">the tree is invalid.</exception>
	/// <remarks>
	/// <para>
	/// The delta indicates how many moves backward should occur.The most common
	/// delta is 1 to move to the prior entry.
	/// </para><para>
	/// Implementations must populate the following members:
	/// </para><list type="bullet">
	/// <item><description><see cref="AbstractTreeIterator.mode"/></description></item>
	/// <item><description><see cref="AbstractTreeIterator.path"/> (from <see cref="AbstractTreeIterator.pathOffset"/> to <see cref="AbstractTreeIterator.pathLen"/>)</description></item>
	/// <item><description><see cref="AbstractTreeIterator.pathLen"/></description></item>
	/// </list>
	/// as well as any implementation dependent information necessary to
	/// accurately return data from <see cref="AbstractTreeIterator.IdBuffer"/> and <see cref="AbstractTreeIterator.IdOffset"/>
	/// when demanded.
	/// </remarks>
	public abstract void Back(int delta);

	/// <summary>Advance to the next tree entry, populating this iterator with its data.</summary>
	/// <exception cref="CorruptObjectException">the tree is invalid.</exception>
	/// <remarks>
	/// This method behaves like <c>seek(1)</c> but is called by
	/// <see cref="TreeWalk"/> only if a
	/// <see cref="TreeFilter"/> was used and ruled
	/// out the current entry from the results. In such cases this tree iterator
	/// may perform special behavior.
	/// </remarks>
	public virtual void Skip() {
		Next(1);
	}

	/// <summary>Indicates to the iterator that no more entries will be read.</summary>
	/// <remarks>
	/// This is only invoked by TreeWalk when the iteration is aborted early due
	/// to a <see cref="StopWalkException"/> being thrown from
	/// within a TreeFilter.
	/// </remarks>
	public virtual void StopWalk() {
		// Do nothing by default.  Most iterators do not care.
	}

	/// <summary>Whether the iterator implements <see cref="AbstractTreeIterator.StopWalk"/>.</summary>
	/// <returns><c>true</c> if the iterator implements <see cref="AbstractTreeIterator.StopWalk"/>.</returns>
	protected internal virtual bool NeedsStopWalk() {
		return false;
	}

	/// <summary>Get the length of the name component of the path for the current entry.</summary>
	/// <value>
	/// the length of the name component of the path for the current
	///         entry.
	/// </value>
	public virtual int NameLength => pathLen - pathOffset;

	/// <summary>
	/// JGit internal API for use by
	/// <see cref="DirCacheCheckout"/>
	/// </summary>
	/// <value>start of name component part within <see cref="AbstractTreeIterator.EntryPathBuffer"/></value>
	public virtual int NameOffset => pathOffset;

	/// <summary>
	/// Get the name component of the current entry path into the provided
	/// buffer.
	/// </summary>
	/// <param name="buffer">
	/// the buffer to get the name into, it is assumed that buffer can
	///            hold the name
	/// </param>
	/// <param name="offset">the offset of the name in the buffer</param>
	/// <seealso cref="AbstractTreeIterator.NameLength"/>
	public virtual void GetName(byte[] buffer, int offset) {
		JavaSystem.Arraycopy(path, pathOffset, buffer, offset, pathLen - pathOffset);
	}

	public override string ToString() {
		return this.GetType().GetSimpleName() + "[" + EntryPathString + "]";
		//$NON-NLS-1$
	}

	/// <summary>Whether or not this Iterator is iterating through the working tree.</summary>
	/// <value>
	/// whether or not this Iterator is iterating through the working
	///         tree
	/// </value>
	public virtual bool IsWorkTree => false;
}
