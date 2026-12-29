/*
 * Copyright (C) 2010, Garmin International
 * Copyright (C) 2010, Matt Fischer <matt.fischer@garmin.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using Repository = NGit.Repository;

/*
 * Interface for revision walkers that perform depth filtering.
 */
public interface DepthWalk {
	/*
	 * Get depth to filter to.
	 *
	 * @return Depth to filter to.
	 */
	int GetDepth();

	/*
	 * Get deepen-since value
	 *
	 * @return the deepen-since value; if not 0, this walk only returns commits
	 *         whose commit time is at or after this limit
	 * @since 5.2
	 */
	int GetDeepenSince() {
		return 0;
	}

	/*
	 * Get deepen-not values
	 *
	 * @return the objects specified by the client using --shallow-exclude
	 * @since 5.2
	 */
	List<ObjectId> GetDeepenNots() {
		return Collections.EmptyList<ObjectId>();
	}

	/*
	 * Get unshallow flag
	 *
	 * @return flag marking commits that should become unshallow.
	 */
	/*
	 * Get flag marking commits that should become unshallow.
	 *
	 * @return flag marking commits that should become unshallow.
	 * @deprecated use {@link RevFlag#UNSHALLOW} instead
	 */
	RevFlag GetUnshallowFlag();

	/*
	 * Get flag marking commits that are interesting again.
	 *
	 * @return flag marking commits that are interesting again.
	 */
	RevFlag GetReinterestingFlag();

	/*
	 * Get deepen-not flag
	 *
	 * @return flag marking commits that are to be excluded because of
	 *         --shallow-exclude
	 * @since 5.2
	 */
	RevFlag GetDeepenNotFlag();

	/* RevCommit with a depth (in commits) from a root. */
	public class Commit : RevCommit {
		/* Depth of this commit in the graph, via shortest path. */
		internal int depth;

		internal bool isBoundary;

		/*
		 * True if this commit was excluded due to a shallow fetch
		 * setting. All its children are thus boundary commits.
		 */
		internal bool makesChildBoundary;

		/*
		 * Get depth
		 *
		 * @return depth of this commit, as found by the shortest path.
		 */
		public virtual int GetDepth() {
			return depth;
		}

		/*
		 * Whether at least one commit was excluded due to shallow fetch
		 *
		 * @return true if at least one of this commit's parents was excluded
		 *         due to a shallow fetch setting, false otherwise
		 * @since 5.2
		 */
		public virtual bool IsBoundary() {
			return isBoundary;
		}

		/*
		 * Initialize a new commit.
		 *
		 * @param id
		 *            object name for the commit.
		 */
		protected internal Commit(AnyObjectId id) : this(id, -1) {
		}

		/*
		 * Initialize a new commit.
		 *
		 * @param id
		 *            object name for the commit.
		 * @param graphPosition
		 *            the position of this commit in the commit graph
		 * @since 7.8
		 */
		protected internal Commit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
			depth = -1;
		}
	}

	/* Subclass of RevWalk that performs depth filtering. */
	public class RevWalk : global::NGit.Revwalk.RevWalk, DepthWalk {
		internal readonly int depth;

		internal int deepenSince;

		internal List<ObjectId> deepenNots;

		internal readonly RevFlag REINTERESTING;

		internal readonly RevFlag DEEPEN_NOT;

		/*
		 * Create RevWalk
		 *
		 * @param repo
		 *            Repository to walk
		 * @param depth
		 *            Maximum depth to return
		 */
		public RevWalk(Repository repo, int depth) : base(repo) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/*
		 * Create RevWalk
		 *
		 * @param or
		 *            ObjectReader to use
		 * @param depth
		 *            Maximum depth to return
		 */
		public RevWalk(ObjectReader or, int depth) : base(or) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/*
		 * Mark a root commit (i.e., one whose depth should be considered 0.)
		 *
		 * @param c
		 *            Commit to mark
		 * @throws IOException
		 *             if an IO error occurred
		 * @throws IncorrectObjectTypeException
		 *             if object has an unexpected type
		 * @throws MissingObjectException
		 *             if object is missing
		 */
		public virtual void MarkRoot(RevCommit c) {
			if (c is DepthWalk.Commit) {
				((DepthWalk.Commit)c).depth = 0;
			}
			base.MarkStart(c);
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new DepthWalk.Commit(id, graphPos);
		}

		public virtual int GetDepth() {
			return depth;
		}

		public virtual int GetDeepenSince() {
			return deepenSince;
		}

		/*
		 * Sets the deepen-since value.
		 *
		 * @param limit
		 *            new deepen-since value
		 * @since 5.2
		 */
		public virtual void SetDeepenSince(int limit) {
			deepenSince = limit;
		}

		public virtual List<ObjectId> GetDeepenNots() {
			return deepenNots;
		}

		/*
		 * Mark objects that the client specified using
		 * --shallow-exclude. Objects that are not commits have no
		 * effect.
		 *
		 * @param deepenNots specified objects
		 * @since 5.2
		 */
		public virtual void SetDeepenNots(List<ObjectId> deepenNots) {
			this.deepenNots = Objects.RequireNonNull<List<ObjectId>>(deepenNots);
		}

		/*
		 * @deprecated use {@link RevFlag#UNSHALLOW} instead
		 */
		public virtual RevFlag GetUnshallowFlag() {
			return RevFlag.UNSHALLOW;
		}

		public virtual RevFlag GetReinterestingFlag() {
			return REINTERESTING;
		}

		public virtual RevFlag GetDeepenNotFlag() {
			return DEEPEN_NOT;
		}

		/*
		 * Convert to ObjectWalk with same objects
		 *
		 * @since 4.5
		 */
		public override DepthWalk.ObjectWalk ToObjectWalkWithSameObjects() {
			DepthWalk.ObjectWalk ow = new DepthWalk.ObjectWalk(reader, depth);
			ow.deepenSince = deepenSince;
			ow.deepenNots = deepenNots;
			ow.objects = objects;
			ow.freeFlags = freeFlags;
			return ow;
		}
	}

	/* Subclass of ObjectWalk that performs depth filtering. */
	public class ObjectWalk : global::NGit.Revwalk.ObjectWalk, DepthWalk {
		internal readonly int depth;

		internal int deepenSince;

		internal List<ObjectId> deepenNots;

		internal readonly RevFlag REINTERESTING;

		internal readonly RevFlag DEEPEN_NOT;

		/*
		 * Create ObjectWalk
		 *
		 * @param repo
		 *            Repository to walk
		 * @param depth
		 *            Maximum depth to return
		 */
		public ObjectWalk(Repository repo, int depth) : base(repo) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/*
		 * Create ObjectWalk
		 *
		 * @param or
		 *            Object Reader
		 * @param depth
		 *            Maximum depth to return
		 */
		public ObjectWalk(ObjectReader or, int depth) : base(or) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/*
		 * Mark a root commit (i.e., one whose depth should be considered 0.)
		 *
		 * @param o
		 *            Commit to mark
		 * @throws IOException
		 *             if an IO error occurred
		 * @throws IncorrectObjectTypeException
		 *             if object has an unexpected type
		 * @throws MissingObjectException
		 *             if object is missing
		 */
		public virtual void MarkRoot(RevObject o) {
			RevObject c = o;
			while (c is RevTag) {
				c = ((RevTag)c).GetObject();
				ParseHeaders(c);
			}
			if (c is DepthWalk.Commit) {
				((DepthWalk.Commit)c).depth = 0;
			}
			base.MarkStart(o);
		}

		/*
		 * Mark an element which used to be shallow in the client, but which
		 * should now be considered a full commit. Any ancestors of this commit
		 * should be included in the walk, even if they are the ancestor of an
		 * uninteresting commit.
		 *
		 * @param c
		 *            Commit to mark
		 * @throws MissingObjectException
		 *             if object is missing
		 * @throws IncorrectObjectTypeException
		 *             if object has an unexpected type
		 * @throws IOException
		 *             if an IO error occurred
		 */
		public virtual void MarkUnshallow(RevObject c) {
			if (c is RevCommit) {
				c.Add(RevFlag.UNSHALLOW);
			}
			base.MarkStart(c);
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new DepthWalk.Commit(id, graphPos);
		}

		public virtual int GetDepth() {
			return depth;
		}

		public virtual int GetDeepenSince() {
			return deepenSince;
		}

		public virtual List<ObjectId> GetDeepenNots() {
			return deepenNots;
		}

		/*
		 * @deprecated use {@link RevFlag#UNSHALLOW} instead
		 */
		public virtual RevFlag GetUnshallowFlag() {
			return RevFlag.UNSHALLOW;
		}

		public virtual RevFlag GetReinterestingFlag() {
			return REINTERESTING;
		}

		public virtual RevFlag GetDeepenNotFlag() {
			return DEEPEN_NOT;
		}
	}
}
