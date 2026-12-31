/*
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using Constants = NGit.Constants;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using RawParseUtils = NGit.Util.RawParseUtils;
using Repository = NGit.Repository;

/// <summary>Specialized subclass of RevWalk to include trees, blobs and tags.</summary>
/// <remarks>
/// <para>
/// Unlike RevWalk this subclass is able to remember starting roots that include
/// annotated tags, or arbitrary trees or blobs. Once commit generation is
/// complete and all commits have been popped by the application, individual
/// annotated tag, tree and blob objects can be popped through the additional
/// method <see cref="ObjectWalk.NextObject"/>.
/// </para><para>
/// Tree and blob objects reachable from interesting commits are automatically
/// scheduled for inclusion in the results of <see cref="ObjectWalk.NextObject"/>, returning
/// each object exactly once. Objects are sorted and returned according to the
/// commits that reference them and the order they appear within a tree.
/// Ordering can be affected by changing the
/// <see cref="RevSort"/> used to order the commits that are
/// returned first.</para>
/// </remarks>
public class ObjectWalk : RevWalk {
	[Sharpen.JavaName("ID_SZ")] private const int IdSz = 20;

	[Sharpen.JavaName("TYPE_SHIFT")] private const int TypeShift = 12;

	[Sharpen.JavaName("TYPE_TREE")] private const int TypeTree = 16384 >>> TypeShift;

	[Sharpen.JavaName("TYPE_SYMLINK")] private const int TypeSymlink = 40960 >>> TypeShift;

	[Sharpen.JavaName("TYPE_FILE")] private const int TypeFile = 32768 >>> TypeShift;

	[Sharpen.JavaName("TYPE_GITLINK")] private const int TypeGitlink = 57344 >>> TypeShift;

	/// <summary>Indicates a non-RevCommit is in <c>pendingObjects</c>.</summary>
	/// <remarks>
	/// We can safely reuse <c>RevWalk.REWRITE</c> here for the same value as it
	/// is only set on RevCommit and <c>pendingObjects</c> never has RevCommit
	/// instances inserted into it.
	/// </remarks>
	[Sharpen.JavaName("IN_PENDING")] private const int InPending = RevWalk.Rewrite;

	/// <summary>
	/// When walking over a tree and blob graph, objects are usually marked as
	/// seen as they are visited and this "seen" status is checked upon the next
	/// visit. If they are already "seen" then they are not processed (returned
	/// by <see cref="ObjectWalk.NextObject"/>) again. However, this behavior can be
	/// overridden by supplying a different implementation of this class.
	/// </summary>
	[Sharpen.JavaName("VisitationPolicy")]
	public interface IVisitationPolicy {
		/// <summary>
		/// Whenever the rev or object walk reaches a Git object, if that object
		/// already exists as a RevObject, this method is called to determine if
		/// that object should be visited.
		/// </summary>
		/// <param name="o">the object to check if it should be visited</param>
		/// <returns>true if the object should be visited</returns>
		bool ShouldVisit(RevObject o);

		/// <summary>Called when an object is visited.</summary>
		/// <param name="o">the object that was visited</param>
		void Visited(RevObject o);
	}

	internal sealed class VisitationPolicy_1 : ObjectWalk.IVisitationPolicy {
		internal VisitationPolicy_1() {
		}

		public bool ShouldVisit(RevObject o) {
			return (o.flags & RevWalk.Seen) == 0;
		}

		public void Visited(RevObject o) {
			o.flags |= RevWalk.Seen;
		}
	}

	/// <summary>
	/// The default visitation policy: causes all objects to be visited exactly
	/// once.
	/// </summary>
	[Sharpen.JavaName("SIMPLE_VISITATION_POLICY")] public static readonly ObjectWalk.IVisitationPolicy SimpleVisitationPolicy = new VisitationPolicy_1();

	private List<RevObject> rootObjects;

	private BlockObjQueue pendingObjects;

	private global::NGit.Revwalk.Filter.ObjectFilter objectFilter;

	private ObjectWalk.TreeVisit freeVisit;

	private ObjectWalk.TreeVisit currVisit;

	private byte[] pathBuf;

	private int pathLen;

	private bool boundary;

	private ObjectWalk.IVisitationPolicy visitationPolicy = SimpleVisitationPolicy;

	/// <summary>Create a new revision and object walker for a given repository.</summary>
	/// <param name="repo">the repository the walker will obtain data from.</param>
	public ObjectWalk(Repository repo) : this(repo.NewObjectReader(), true) {
	}

	/// <summary>Create a new revision and object walker for a given repository.</summary>
	/// <param name="or">
	/// the reader the walker will obtain data from. The reader should
	///            be released by the caller when the walker is no longer
	///            required.
	/// </param>
	public ObjectWalk(global::NGit.ObjectReader or) : this(or, false) {
	}

	private ObjectWalk(global::NGit.ObjectReader or, bool closeReader) : base(or, closeReader) {
		RetainBody = false;
		rootObjects = new ArrayList<RevObject>();
		pendingObjects = new BlockObjQueue();
		objectFilter = global::NGit.Revwalk.Filter.ObjectFilter.All;
		pathBuf = new byte[256];
	}

	/// <summary>Mark an object or commit to start graph traversal from.</summary>
	/// <param name="o">
	/// the object to start traversing from. The object passed must be
	///            from this same revision walker.
	/// </param>
	/// <exception cref="MissingObjectException">
	/// the object supplied is not available from the object
	///             database. This usually indicates the supplied object is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupAny"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually the type of the instance
	///             passed in. This usually indicates the caller used the wrong
	///             type in a
	///             <see cref="RevWalk.LookupAny"/>
	///             call.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// Callers are encouraged to use
	/// <see cref="RevWalk.ParseAny"/> instead of
	/// <see cref="RevWalk.LookupAny"/>, as
	/// this method requires the object to be parsed before it can be added as a
	/// root for the traversal.
	/// </para><para>
	/// The method will automatically parse an unparsed object, but error
	/// handling may be more difficult for the application to explain why a
	/// RevObject is not actually valid. The object pool of this walker would
	/// also be 'poisoned' by the invalid RevObject.
	/// </para><para>
	/// This method will automatically call
	/// <see cref="RevWalk.MarkStart"/> if passed
	/// RevCommit instance, or a RevTag that directly (or indirectly) references
	/// a RevCommit.</para>
	/// </remarks>
	public virtual void MarkStart(RevObject o) {
		while (o is RevTag) {
			AddObject(o);
			o = ((RevTag)o).Object;
			ParseHeaders(o);
		}
		if (o is RevCommit) {
			base.MarkStart((RevCommit)o);
		}
		else {
			AddObject(o);
		}
	}

	/// <summary>Mark an object to not produce in the output.</summary>
	/// <param name="o">the object to start traversing from. The object passed must be</param>
	/// <exception cref="MissingObjectException">
	/// the object supplied is not available from the object
	///             database. This usually indicates the supplied object is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupAny"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually the type of the instance
	///             passed in. This usually indicates the caller used the wrong
	///             type in a
	///             <see cref="RevWalk.LookupAny"/>
	///             call.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// Uninteresting objects denote not just themselves but also their entire
	/// reachable chain, back until the merge base of an uninteresting commit and
	/// an otherwise interesting commit.
	/// </para><para>
	/// Callers are encouraged to use
	/// <see cref="RevWalk.ParseAny"/> instead of
	/// <see cref="RevWalk.LookupAny"/>, as
	/// this method requires the object to be parsed before it can be added as a
	/// root for the traversal.
	/// </para><para>
	/// The method will automatically parse an unparsed object, but error
	/// handling may be more difficult for the application to explain why a
	/// RevObject is not actually valid. The object pool of this walker would
	/// also be 'poisoned' by the invalid RevObject.
	/// </para><para>
	/// This method will automatically call
	/// <see cref="RevWalk.MarkStart"/> if passed
	/// RevCommit instance, or a RevTag that directly (or indirectly) references
	/// a RevCommit.</para>
	/// </remarks>
	public virtual void MarkUninteresting(RevObject o) {
		while (o is RevTag) {
			o.flags |= RevWalk.Uninteresting;
			if (boundary) {
				AddObject(o);
			}
			o = ((RevTag)o).Object;
			ParseHeaders(o);
		}
		if (o is RevCommit) {
			base.MarkUninteresting((RevCommit)o);
		}
		else if (o is RevTree) {
			MarkTreeUninteresting((RevTree)o);
		}
		else {
			o.flags |= RevWalk.Uninteresting;
		}
		if (o.Type != Constants.ObjCommit && boundary) {
			AddObject(o);
		}
	}

	public override void Sort(global::NGit.Revwalk.RevSort s) {
		base.Sort(s);
		boundary = HasRevSort(global::NGit.Revwalk.RevSort.Boundary);
	}

	public override void Sort(global::NGit.Revwalk.RevSort s, bool use) {
		base.Sort(s, use);
		boundary = HasRevSort(global::NGit.Revwalk.RevSort.Boundary);
	}

	/// <summary>Get the currently configured object filter.</summary>
	/// <value>the current filter. Never null as a filter is always needed.</value>
	public virtual global::NGit.Revwalk.Filter.ObjectFilter ObjectFilter {
		get {
			return objectFilter;
		}
		set {
			AssertNotStarted();
			objectFilter = value != null ? value : global::NGit.Revwalk.Filter.ObjectFilter.All;
		}
	}

	/// <summary>Sets the visitation policy to use during this walk.</summary>
	/// <param name="policy">the <c>VisitationPolicy</c> to use</param>
	public virtual void SetVisitationPolicy(ObjectWalk.IVisitationPolicy policy) {
		AssertNotStarted();
		visitationPolicy = Objects.RequireNonNull<ObjectWalk.IVisitationPolicy>(policy);
	}

	public override RevCommit Next() {
		for (; ; ) {
			RevCommit r = base.Next();
			if (r == null) {
				return null;
			}
			RevTree t = r.Tree;
			if ((r.flags & RevWalk.Uninteresting) != 0) {
				if (objectFilter.Include(this, t)) {
					MarkTreeUninteresting(t);
				}
				if (boundary) {
					return r;
				}
				continue;
			}
			if (objectFilter.Include(this, t)) {
				pendingObjects.Add(t);
			}
			return r;
		}
	}

	/// <summary>
	/// Skips the current tree such that <see cref="ObjectWalk.NextObject"/> does not return
	/// any objects inside it. This should be called right after
	/// <see cref="ObjectWalk.NextObject"/> returns the tree.
	/// </summary>
	public virtual void SkipTree() {
		if (currVisit != null) {
			currVisit.ptr = currVisit.buf.Length;
		}
	}

	/// <summary>Pop the next most recent object.</summary>
	/// <returns>next most recent object; null if traversal is over.</returns>
	/// <exception cref="MissingObjectException">
	/// one or more of the next objects are not available from the
	///             object database, but were thought to be candidates for
	///             traversal. This usually indicates a broken link.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// one or more of the objects in a tree do not match the type
	///             indicated.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual RevObject NextObject() {
		pathLen = 0;
		ObjectWalk.TreeVisit tv = currVisit;
		while (tv != null) {
			byte[] buf = tv.buf;
			for (int ptr = tv.ptr; ptr < buf.Length; ) {
				int startPtr = ptr;
				ptr = FindObjectId(buf, ptr);
				idBuffer.FromRaw(buf, ptr);
				ptr += IdSz;
				if (!objectFilter.Include(this, idBuffer)) {
					continue;
				}
				RevObject obj = objects.Get(idBuffer);
				if (obj != null && !visitationPolicy.ShouldVisit(obj)) {
					continue;
				}
				int mode = ParseMode(buf, startPtr, ptr, tv);
				switch (mode >>> TypeShift) {
				case TypeFile:
				case TypeSymlink:
					if (obj == null) {
						obj = new RevBlob(idBuffer);
						visitationPolicy.Visited(obj);
						objects.Add<RevObject>(obj);
						return obj;
					}
					if (!(obj is RevBlob)) {
						throw new IncorrectObjectTypeException(obj, Constants.ObjBlob);
					}
					visitationPolicy.Visited(obj);
					if ((obj.flags & RevWalk.Uninteresting) == 0) {
						return obj;
					}
					if (boundary) {
						return obj;
					}
					continue;
				case TypeTree:
					if (obj == null) {
						obj = new RevTree(idBuffer);
						visitationPolicy.Visited(obj);
						objects.Add<RevObject>(obj);
						return PushTree(obj);
					}
					if (!(obj is RevTree)) {
						throw new IncorrectObjectTypeException(obj, Constants.ObjTree);
					}
					visitationPolicy.Visited(obj);
					if ((obj.flags & RevWalk.Uninteresting) == 0) {
						return PushTree(obj);
					}
					if (boundary) {
						return PushTree(obj);
					}
					continue;
				case TypeGitlink:
					continue;
				default:
					throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, Strings.Format("%o", Integer.ValueOf(mode)), idBuffer.Name(), RawParseUtils.Decode(buf, tv.namePtr, tv.nameEnd), tv.obj));
				}
			}
			currVisit = tv.parent;
			ReleaseTreeVisit(tv);
			tv = currVisit;
		}
		for (; ; ) {
			RevObject o = pendingObjects.Next();
			if (o == null) {
				return null;
			}
			if (!visitationPolicy.ShouldVisit(o)) {
				continue;
			}
			visitationPolicy.Visited(o);
			if ((o.flags & RevWalk.Uninteresting) == 0 || boundary) {
				if (o is RevTree) {
					// The previous while loop should have exhausted the stack
					// of trees.
					System.Diagnostics.Debug.Assert(currVisit == null);
					PushTree(o);
				}
				return o;
			}
		}
	}

	private static int FindObjectId(byte[] buf, int ptr) {
		// Skip over the mode and name until the NUL before the ObjectId
		// can be located. Skip the NUL as the function returns.
		for (; ; ) {
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
			if (buf[++ptr] == 0) {
				return ++ptr;
			}
		}
	}

	private static int ParseMode(byte[] buf, int startPtr, int recEndPtr, ObjectWalk.TreeVisit tv) {
		int mode = (sbyte)buf[startPtr] - '0';
		for (; ; ) {
			byte c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
			c = buf[++startPtr];
			if (' ' == c) {
				break;
			}
			mode <<= 3;
			mode += (sbyte)c - '0';
		}
		tv.ptr = recEndPtr;
		tv.namePtr = startPtr + 1;
		tv.nameEnd = recEndPtr - (IdSz + 1);
		return mode;
	}

	/// <summary>Verify all interesting objects are available, and reachable.</summary>
	/// <exception cref="MissingObjectException">
	/// one or more of the next objects are not available from the
	///             object database, but were thought to be candidates for
	///             traversal. This usually indicates a broken link.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// one or more of the objects in a tree do not match the type
	///             indicated.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// Callers should populate starting points and ending points with
	/// <see cref="ObjectWalk.MarkStart"/> and <see cref="ObjectWalk.MarkUninteresting"/>
	/// and then use this method to verify all objects between those two points
	/// exist in the repository and are readable.
	/// </para><para>
	/// This method returns successfully if everything is connected; it throws an
	/// exception if there is a connectivity problem. The exception message
	/// provides some detail about the connectivity failure.</para>
	/// </remarks>
	public virtual void CheckConnectivity() {
		for (; ; ) {
			RevCommit c = Next();
			if (c == null) {
				break;
			}
		}
		for (; ; ) {
			RevObject o = NextObject();
			if (o == null) {
				break;
			}
			if (o is RevBlob && !reader.Has(o)) {
				throw new MissingObjectException(o, Constants.ObjBlob);
			}
		}
	}

	/// <summary>Get the current object's complete path.</summary>
	/// <value>
	/// complete path of the current entry, from the root of the
	///         repository. If the current entry is in a subtree there will be at
	///         least one '/' in the returned string. Null if the current entry
	///         has no path, such as for annotated tags or root level trees.
	/// </value>
	/// <remarks>
	/// This method is not very efficient and is primarily meant for debugging
	/// and final output generation. Applications should try to avoid calling it,
	/// and if invoked do so only once per interesting entry, where the name is
	/// absolutely required for correct function.
	/// </remarks>
	public virtual string PathString {
		get {
			if (pathLen == 0) {
				pathLen = UpdatePathBuf(currVisit);
				if (pathLen == 0) {
					return null;
				}
			}
			return RawParseUtils.Decode(pathBuf, 0, pathLen);
		}
	}

	/// <summary>Get the current traversal depth from the root tree object</summary>
	/// <value>the current traversal depth from the root tree object</value>
	public virtual int TreeDepth {
		get {
			if (currVisit == null) {
				return 0;
			}
			return currVisit.depth;
		}
	}

	/// <summary>Get the current object's path hash code.</summary>
	/// <value>path hash code; any integer may be returned.</value>
	/// <remarks>
	/// This method computes a hash code on the fly for this path, the hash is
	/// suitable to cluster objects that may have similar paths together.
	/// </remarks>
	public virtual int PathHashCode {
		get {
			ObjectWalk.TreeVisit tv = currVisit;
			if (tv == null) {
				return 0;
			}
			int nameEnd = tv.nameEnd;
			if (nameEnd == 0) {
				// When nameEnd == 0 the subtree is itself the current path
				// being visited. The name hash must be obtained from its
				// parent tree. If there is no parent, this is a root tree with
				// a hash code of 0.
				tv = tv.parent;
				if (tv == null) {
					return 0;
				}
				nameEnd = tv.nameEnd;
			}
			byte[] buf;
			int ptr;
			if (16 <= (nameEnd - tv.namePtr)) {
				buf = tv.buf;
				ptr = nameEnd - 16;
			}
			else {
				nameEnd = pathLen;
				if (nameEnd == 0) {
					nameEnd = UpdatePathBuf(currVisit);
					pathLen = nameEnd;
				}
				buf = pathBuf;
				ptr = JavaMath.Max(0, nameEnd - 16);
			}
			int hash = 0;
			for (; ptr < nameEnd; ptr++) {
				byte c = buf[ptr];
				if (c != ' ') {
					hash = (hash >>> 2) + ((sbyte)c << 24);
				}
			}
			return hash;
		}
	}

	/// <summary>Get the internal buffer holding the current path.</summary>
	/// <value>the internal buffer holding the current path.</value>
	public virtual byte[] PathBuffer {
		get {
			if (pathLen == 0) {
				pathLen = UpdatePathBuf(currVisit);
			}
			return pathBuf;
		}
	}

	/// <summary>Get length of the path in <see cref="ObjectWalk.PathBuffer"/>.</summary>
	/// <value>length of the path in <see cref="ObjectWalk.PathBuffer"/>.</value>
	public virtual int PathLength {
		get {
			if (pathLen == 0) {
				pathLen = UpdatePathBuf(currVisit);
			}
			return pathLen;
		}
	}

	private int UpdatePathBuf(ObjectWalk.TreeVisit tv) {
		if (tv == null) {
			return 0;
		}
		// If nameEnd == 0 this tree has not yet contributed an entry.
		// Update only for the parent, which if null will be empty.
		int nameEnd = tv.nameEnd;
		if (nameEnd == 0) {
			return UpdatePathBuf(tv.parent);
		}
		int ptr = tv.pathLen;
		if (ptr == 0) {
			ptr = UpdatePathBuf(tv.parent);
			if (ptr == pathBuf.Length) {
				GrowPathBuf(ptr);
			}
			if (ptr != 0) {
				pathBuf[ptr++] = unchecked((byte)('/'));
			}
			tv.pathLen = ptr;
		}
		int namePtr = tv.namePtr;
		int nameLen = nameEnd - namePtr;
		int end = ptr + nameLen;
		while (pathBuf.Length < end) {
			GrowPathBuf(ptr);
		}
		JavaSystem.Arraycopy(tv.buf, namePtr, pathBuf, ptr, nameLen);
		return end;
	}

	private void GrowPathBuf(int ptr) {
		byte[] newBuf = new byte[pathBuf.Length << 1];
		JavaSystem.Arraycopy(pathBuf, 0, newBuf, 0, ptr);
		pathBuf = newBuf;
	}

	public override void DoDispose() {
		base.DoDispose();
		pendingObjects = new BlockObjQueue();
		currVisit = null;
		freeVisit = null;
	}

	protected internal override void Reset(int retainFlags) {
		base.Reset(retainFlags);
		foreach (RevObject obj in rootObjects) {
			obj.flags &= ~InPending;
		}
		rootObjects = new ArrayList<RevObject>();
		pendingObjects = new BlockObjQueue();
		currVisit = null;
		freeVisit = null;
	}

	private void AddObject(RevObject o) {
		if ((o.flags & InPending) == 0) {
			o.flags |= InPending;
			rootObjects.Add(o);
			pendingObjects.Add(o);
		}
	}

	private void MarkTreeUninteresting(RevTree tree) {
		if ((tree.flags & RevWalk.Uninteresting) != 0) {
			return;
		}
		tree.flags |= RevWalk.Uninteresting;
		byte[] raw = reader.Open(tree, Constants.ObjTree).CachedBytes;
		for (int ptr = 0; ptr < raw.Length; ) {
			byte c = raw[ptr];
			int mode = (sbyte)c - '0';
			for (; ; ) {
				c = raw[++ptr];
				if (' ' == c) {
					break;
				}
				mode <<= 3;
				mode += (sbyte)c - '0';
			}
			while (raw[++ptr] != 0) {
				// Skip entry name.
			}
			ptr++;
			// Skip NUL after entry name.
			switch (mode >>> TypeShift) {
			case TypeFile:
			case TypeSymlink:
				idBuffer.FromRaw(raw, ptr);
				LookupBlob(idBuffer).flags |= RevWalk.Uninteresting;
				break;
			case TypeTree:
				idBuffer.FromRaw(raw, ptr);
				MarkTreeUninteresting(LookupTree(idBuffer));
				break;
			case TypeGitlink:
				break;
			default:
				idBuffer.FromRaw(raw, ptr);
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, Strings.Format("%o", Integer.ValueOf(mode)), idBuffer.Name(), "", tree));
				//$NON-NLS-1$
			}
			ptr += IdSz;
		}
	}

	private RevObject PushTree(RevObject obj) {
		ObjectWalk.TreeVisit tv = freeVisit;
		if (tv != null) {
			freeVisit = tv.parent;
			tv.ptr = 0;
			tv.namePtr = 0;
			tv.nameEnd = 0;
			tv.pathLen = 0;
		}
		else {
			tv = new ObjectWalk.TreeVisit();
		}
		tv.obj = obj;
		tv.buf = reader.Open(obj, Constants.ObjTree).CachedBytes;
		tv.parent = currVisit;
		currVisit = tv;
		if (tv.parent == null) {
			tv.depth = 1;
		}
		else {
			tv.depth = tv.parent.depth + 1;
		}
		return obj;
	}

	private void ReleaseTreeVisit(ObjectWalk.TreeVisit tv) {
		tv.buf = null;
		tv.parent = freeVisit;
		freeVisit = tv;
	}

	internal class TreeVisit {
		/// <summary>Parent tree visit that entered this tree, null if root tree.</summary>
		internal ObjectWalk.TreeVisit parent;

		/// <summary>The RevTree currently being iterated through.</summary>
		internal RevObject obj;

		/// <summary>Canonical encoding of the tree named by <c>obj</c>.</summary>
		internal byte[] buf;

		/// <summary>Index of next entry to parse in <c>buf</c>.</summary>
		internal int ptr;

		/// <summary>Start of the current name entry in <c>buf</c>.</summary>
		internal int namePtr;

		/// <summary>One past end of name, <c>nameEnd - namePtr</c> is the length.</summary>
		internal int nameEnd;

		/// <summary>Number of bytes in the path leading up to this tree.</summary>
		internal int pathLen;

		/// <summary>Number of levels deep from the root tree. 0 for root tree.</summary>
		internal int depth;
	}
}
