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

/*
 * Specialized subclass of RevWalk to include trees, blobs and tags.
 * <p>
 * Unlike RevWalk this subclass is able to remember starting roots that include
 * annotated tags, or arbitrary trees or blobs. Once commit generation is
 * complete and all commits have been popped by the application, individual
 * annotated tag, tree and blob objects can be popped through the additional
 * method {@link #nextObject()}.
 * <p>
 * Tree and blob objects reachable from interesting commits are automatically
 * scheduled for inclusion in the results of {@link #nextObject()}, returning
 * each object exactly once. Objects are sorted and returned according to the
 * commits that reference them and the order they appear within a tree.
 * Ordering can be affected by changing the
 * {@link org.eclipse.jgit.revwalk.RevSort} used to order the commits that are
 * returned first.
 */
public class ObjectWalk : RevWalk {
	private const int ID_SZ = 20;

	private const int TYPE_SHIFT = 12;

	private const int TYPE_TREE = 16384 >>> TYPE_SHIFT;

	private const int TYPE_SYMLINK = 40960 >>> TYPE_SHIFT;

	private const int TYPE_FILE = 32768 >>> TYPE_SHIFT;

	private const int TYPE_GITLINK = 57344 >>> TYPE_SHIFT;

	/*
	 * Indicates a non-RevCommit is in {@link #pendingObjects}.
	 * <p>
	 * We can safely reuse {@link RevWalk#REWRITE} here for the same value as it
	 * is only set on RevCommit and {@link #pendingObjects} never has RevCommit
	 * instances inserted into it.
	 */
	private const int IN_PENDING = RevWalk.REWRITE;

	/*
	 * When walking over a tree and blob graph, objects are usually marked as
	 * seen as they are visited and this "seen" status is checked upon the next
	 * visit. If they are already "seen" then they are not processed (returned
	 * by {@link ObjectWalk#nextObject()}) again. However, this behavior can be
	 * overridden by supplying a different implementation of this class.
	 *
	 * @since 5.4
	 */
	public interface VisitationPolicy {
		/*
		 * Whenever the rev or object walk reaches a Git object, if that object
		 * already exists as a RevObject, this method is called to determine if
		 * that object should be visited.
		 *
		 * @param o
		 *            the object to check if it should be visited
		 * @return true if the object should be visited
		 */
		bool ShouldVisit(RevObject o);

		/*
		 * Called when an object is visited.
		 *
		 * @param o
		 *            the object that was visited
		 */
		void Visited(RevObject o);
	}

	internal sealed class VisitationPolicy_1 : ObjectWalk.VisitationPolicy {
		internal VisitationPolicy_1() {
		}

		public bool ShouldVisit(RevObject o) {
			return (o.flags & RevWalk.SEEN) == 0;
		}

		public void Visited(RevObject o) {
			o.flags |= RevWalk.SEEN;
		}
	}

	/*
	 * The default visitation policy: causes all objects to be visited exactly
	 * once.
	 *
	 * @since 5.4
	 */
	public static readonly ObjectWalk.VisitationPolicy SIMPLE_VISITATION_POLICY = new VisitationPolicy_1();

	private List<RevObject> rootObjects;

	private BlockObjQueue pendingObjects;

	private global::NGit.Revwalk.Filter.ObjectFilter objectFilter;

	private ObjectWalk.TreeVisit freeVisit;

	private ObjectWalk.TreeVisit currVisit;

	private byte[] pathBuf;

	private int pathLen;

	private bool boundary;

	private ObjectWalk.VisitationPolicy visitationPolicy = SIMPLE_VISITATION_POLICY;

	/*
	 * Create a new revision and object walker for a given repository.
	 *
	 * @param repo
	 *            the repository the walker will obtain data from.
	 */
	public ObjectWalk(Repository repo) : this(repo.NewObjectReader(), true) {
	}

	/*
	 * Create a new revision and object walker for a given repository.
	 *
	 * @param or
	 *            the reader the walker will obtain data from. The reader should
	 *            be released by the caller when the walker is no longer
	 *            required.
	 */
	public ObjectWalk(global::NGit.ObjectReader or) : this(or, false) {
	}

	private ObjectWalk(global::NGit.ObjectReader or, bool closeReader) : base(or, closeReader) {
		RetainBody = false;
		rootObjects = new ArrayList<RevObject>();
		pendingObjects = new BlockObjQueue();
		objectFilter = global::NGit.Revwalk.Filter.ObjectFilter.ALL;
		pathBuf = new byte[256];
	}

	/*
	 * Mark an object or commit to start graph traversal from.
	 * <p>
	 * Callers are encouraged to use
	 * {@link org.eclipse.jgit.revwalk.RevWalk#parseAny(AnyObjectId)} instead of
	 * {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}, as
	 * this method requires the object to be parsed before it can be added as a
	 * root for the traversal.
	 * <p>
	 * The method will automatically parse an unparsed object, but error
	 * handling may be more difficult for the application to explain why a
	 * RevObject is not actually valid. The object pool of this walker would
	 * also be 'poisoned' by the invalid RevObject.
	 * <p>
	 * This method will automatically call
	 * {@link org.eclipse.jgit.revwalk.RevWalk#markStart(RevCommit)} if passed
	 * RevCommit instance, or a RevTag that directly (or indirectly) references
	 * a RevCommit.
	 *
	 * @param o
	 *            the object to start traversing from. The object passed must be
	 *            from this same revision walker.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object supplied is not available from the object
	 *             database. This usually indicates the supplied object is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually the type of the instance
	 *             passed in. This usually indicates the caller used the wrong
	 *             type in a
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}
	 *             call.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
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

	/*
	 * Mark an object to not produce in the output.
	 * <p>
	 * Uninteresting objects denote not just themselves but also their entire
	 * reachable chain, back until the merge base of an uninteresting commit and
	 * an otherwise interesting commit.
	 * <p>
	 * Callers are encouraged to use
	 * {@link org.eclipse.jgit.revwalk.RevWalk#parseAny(AnyObjectId)} instead of
	 * {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}, as
	 * this method requires the object to be parsed before it can be added as a
	 * root for the traversal.
	 * <p>
	 * The method will automatically parse an unparsed object, but error
	 * handling may be more difficult for the application to explain why a
	 * RevObject is not actually valid. The object pool of this walker would
	 * also be 'poisoned' by the invalid RevObject.
	 * <p>
	 * This method will automatically call
	 * {@link org.eclipse.jgit.revwalk.RevWalk#markStart(RevCommit)} if passed
	 * RevCommit instance, or a RevTag that directly (or indirectly) references
	 * a RevCommit.
	 *
	 * @param o
	 *            the object to start traversing from. The object passed must be
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object supplied is not available from the object
	 *             database. This usually indicates the supplied object is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually the type of the instance
	 *             passed in. This usually indicates the caller used the wrong
	 *             type in a
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupAny(AnyObjectId, int)}
	 *             call.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void MarkUninteresting(RevObject o) {
		while (o is RevTag) {
			o.flags |= RevWalk.UNINTERESTING;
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
			o.flags |= RevWalk.UNINTERESTING;
		}
		if (o.Type != Constants.OBJ_COMMIT && boundary) {
			AddObject(o);
		}
	}

	public override void Sort(global::NGit.Revwalk.RevSort s) {
		base.Sort(s);
		boundary = HasRevSort(global::NGit.Revwalk.RevSort.BOUNDARY);
	}

	public override void Sort(global::NGit.Revwalk.RevSort s, bool use) {
		base.Sort(s, use);
		boundary = HasRevSort(global::NGit.Revwalk.RevSort.BOUNDARY);
	}

	/*
	 * Get the currently configured object filter.
	 *
	 * @return the current filter. Never null as a filter is always needed.
	 * @since 4.0
	 */
	public virtual global::NGit.Revwalk.Filter.ObjectFilter ObjectFilter {
		get {
			return objectFilter;
		}
		/*
		 * Set the object filter for this walker. This filter affects the objects
		 * visited by {@link #nextObject()}. It does not affect the commits listed
		 * by {@link #next()}.
		 * <p>
		 * If the filter returns false for an object, then that object is skipped
		 * and objects reachable from it are not enqueued to be walked recursively.
		 * This can be used to speed up the object walk by skipping subtrees that
		 * are known to be uninteresting.
		 *
		 * @param newFilter
		 *            the new filter. If null the special
		 *            {@link org.eclipse.jgit.revwalk.filter.ObjectFilter#ALL}
		 *            filter will be used instead, as it matches every object.
		 * @since 4.0
		 */
		set {
			AssertNotStarted();
			objectFilter = value != null ? value : global::NGit.Revwalk.Filter.ObjectFilter.ALL;
		}
	}

	/*
	 * Sets the visitation policy to use during this walk.
	 *
	 * @param policy
	 *            the {@code VisitationPolicy} to use
	 * @since 5.4
	 */
	public virtual void SetVisitationPolicy(ObjectWalk.VisitationPolicy policy) {
		AssertNotStarted();
		visitationPolicy = Objects.RequireNonNull<ObjectWalk.VisitationPolicy>(policy);
	}

	public override RevCommit Next() {
		for (; ; ) {
			RevCommit r = base.Next();
			if (r == null) {
				return null;
			}
			RevTree t = r.Tree;
			if ((r.flags & RevWalk.UNINTERESTING) != 0) {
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

	/*
	 * Skips the current tree such that {@link #nextObject()} does not return
	 * any objects inside it. This should be called right after
	 * {@link #nextObject()} returns the tree.
	 *
	 * @since 5.4
	 */
	public virtual void SkipTree() {
		if (currVisit != null) {
			currVisit.ptr = currVisit.buf.Length;
		}
	}

	/*
	 * Pop the next most recent object.
	 *
	 * @return next most recent object; null if traversal is over.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one or more of the next objects are not available from the
	 *             object database, but were thought to be candidates for
	 *             traversal. This usually indicates a broken link.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             one or more of the objects in a tree do not match the type
	 *             indicated.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevObject NextObject() {
		pathLen = 0;
		ObjectWalk.TreeVisit tv = currVisit;
		while (tv != null) {
			byte[] buf = tv.buf;
			for (int ptr = tv.ptr; ptr < buf.Length; ) {
				int startPtr = ptr;
				ptr = FindObjectId(buf, ptr);
				idBuffer.FromRaw(buf, ptr);
				ptr += ID_SZ;
				if (!objectFilter.Include(this, idBuffer)) {
					continue;
				}
				RevObject obj = objects.Get(idBuffer);
				if (obj != null && !visitationPolicy.ShouldVisit(obj)) {
					continue;
				}
				int mode = ParseMode(buf, startPtr, ptr, tv);
				switch (mode >>> TYPE_SHIFT) {
				case TYPE_FILE:
				case TYPE_SYMLINK:
					if (obj == null) {
						obj = new RevBlob(idBuffer);
						visitationPolicy.Visited(obj);
						objects.Add<RevObject>(obj);
						return obj;
					}
					if (!(obj is RevBlob)) {
						throw new IncorrectObjectTypeException(obj, Constants.OBJ_BLOB);
					}
					visitationPolicy.Visited(obj);
					if ((obj.flags & RevWalk.UNINTERESTING) == 0) {
						return obj;
					}
					if (boundary) {
						return obj;
					}
					continue;
				case TYPE_TREE:
					if (obj == null) {
						obj = new RevTree(idBuffer);
						visitationPolicy.Visited(obj);
						objects.Add<RevObject>(obj);
						return PushTree(obj);
					}
					if (!(obj is RevTree)) {
						throw new IncorrectObjectTypeException(obj, Constants.OBJ_TREE);
					}
					visitationPolicy.Visited(obj);
					if ((obj.flags & RevWalk.UNINTERESTING) == 0) {
						return PushTree(obj);
					}
					if (boundary) {
						return PushTree(obj);
					}
					continue;
				case TYPE_GITLINK:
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
			if ((o.flags & RevWalk.UNINTERESTING) == 0 || boundary) {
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
		tv.nameEnd = recEndPtr - (ID_SZ + 1);
		return mode;
	}

	/*
	 * Verify all interesting objects are available, and reachable.
	 * <p>
	 * Callers should populate starting points and ending points with
	 * {@link #markStart(RevObject)} and {@link #markUninteresting(RevObject)}
	 * and then use this method to verify all objects between those two points
	 * exist in the repository and are readable.
	 * <p>
	 * This method returns successfully if everything is connected; it throws an
	 * exception if there is a connectivity problem. The exception message
	 * provides some detail about the connectivity failure.
	 *
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one or more of the next objects are not available from the
	 *             object database, but were thought to be candidates for
	 *             traversal. This usually indicates a broken link.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             one or more of the objects in a tree do not match the type
	 *             indicated.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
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
				throw new MissingObjectException(o, Constants.OBJ_BLOB);
			}
		}
	}

	/*
	 * Get the current object's complete path.
	 * <p>
	 * This method is not very efficient and is primarily meant for debugging
	 * and final output generation. Applications should try to avoid calling it,
	 * and if invoked do so only once per interesting entry, where the name is
	 * absolutely required for correct function.
	 *
	 * @return complete path of the current entry, from the root of the
	 *         repository. If the current entry is in a subtree there will be at
	 *         least one '/' in the returned string. Null if the current entry
	 *         has no path, such as for annotated tags or root level trees.
	 */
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

	/*
	 * Get the current traversal depth from the root tree object
	 *
	 * @return the current traversal depth from the root tree object
	 * @since 5.4
	 */
	public virtual int TreeDepth {
		get {
			if (currVisit == null) {
				return 0;
			}
			return currVisit.depth;
		}
	}

	/*
	 * Get the current object's path hash code.
	 * <p>
	 * This method computes a hash code on the fly for this path, the hash is
	 * suitable to cluster objects that may have similar paths together.
	 *
	 * @return path hash code; any integer may be returned.
	 */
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

	/*
	 * Get the internal buffer holding the current path.
	 *
	 * @return the internal buffer holding the current path.
	 */
	public virtual byte[] PathBuffer {
		get {
			if (pathLen == 0) {
				pathLen = UpdatePathBuf(currVisit);
			}
			return pathBuf;
		}
	}

	/*
	 * Get length of the path in {@link #getPathBuffer()}.
	 *
	 * @return length of the path in {@link #getPathBuffer()}.
	 */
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
			obj.flags &= ~IN_PENDING;
		}
		rootObjects = new ArrayList<RevObject>();
		pendingObjects = new BlockObjQueue();
		currVisit = null;
		freeVisit = null;
	}

	private void AddObject(RevObject o) {
		if ((o.flags & IN_PENDING) == 0) {
			o.flags |= IN_PENDING;
			rootObjects.Add(o);
			pendingObjects.Add(o);
		}
	}

	private void MarkTreeUninteresting(RevTree tree) {
		if ((tree.flags & RevWalk.UNINTERESTING) != 0) {
			return;
		}
		tree.flags |= RevWalk.UNINTERESTING;
		byte[] raw = reader.Open(tree, Constants.OBJ_TREE).CachedBytes;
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
			switch (mode >>> TYPE_SHIFT) {
			case TYPE_FILE:
			case TYPE_SYMLINK:
				idBuffer.FromRaw(raw, ptr);
				LookupBlob(idBuffer).flags |= RevWalk.UNINTERESTING;
				break;
			case TYPE_TREE:
				idBuffer.FromRaw(raw, ptr);
				MarkTreeUninteresting(LookupTree(idBuffer));
				break;
			case TYPE_GITLINK:
				break;
			default:
				idBuffer.FromRaw(raw, ptr);
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode3, Strings.Format("%o", Integer.ValueOf(mode)), idBuffer.Name(), "", tree));
				//$NON-NLS-1$
			}
			ptr += ID_SZ;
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
		tv.buf = reader.Open(obj, Constants.OBJ_TREE).CachedBytes;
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
		/* Parent tree visit that entered this tree, null if root tree. */
		internal ObjectWalk.TreeVisit parent;

		/* The RevTree currently being iterated through. */
		internal RevObject obj;

		/* Canonical encoding of the tree named by {@link #obj}. */
		internal byte[] buf;

		/* Index of next entry to parse in {@link #buf}. */
		internal int ptr;

		/* Start of the current name entry in {@link #buf}. */
		internal int namePtr;

		/* One past end of name, {@code nameEnd - namePtr} is the length. */
		internal int nameEnd;

		/* Number of bytes in the path leading up to this tree. */
		internal int pathLen;

		/* Number of levels deep from the root tree. 0 for root tree. */
		internal int depth;
	}
}
