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
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;

/// <summary>Interface for revision walkers that perform depth filtering.</summary>
[Sharpen.JavaName("DepthWalk")]
public interface IDepthWalk {
	/// <summary>Get depth to filter to.</summary>
	/// <value>Depth to filter to.</value>
	int Depth { get; }

	/// <summary>Get deepen-since value</summary>
	/// <value>
	/// the deepen-since value; if not 0, this walk only returns commits
	///         whose commit time is at or after this limit
	/// </value>
	int DeepenSince => 0;

	/// <summary>Get deepen-not values</summary>
	/// <value>the objects specified by the client using --shallow-exclude</value>
	List<ObjectId> DeepenNots => Collections.EmptyList<ObjectId>();

	/*
	 * Get unshallow flag
	 *
	 * @return flag marking commits that should become unshallow.
	 */
	/// <summary>Get flag marking commits that should become unshallow.</summary>
	/// <value>flag marking commits that should become unshallow.</value>
	/// <remarks>Deprecated. use <see cref="RevFlag.Unshallow"/> instead</remarks>
	RevFlag UnshallowFlag { get; }

	/// <summary>Get flag marking commits that are interesting again.</summary>
	/// <value>flag marking commits that are interesting again.</value>
	RevFlag ReinterestingFlag { get; }

	/// <summary>Get deepen-not flag</summary>
	/// <value>
	/// flag marking commits that are to be excluded because of
	///         --shallow-exclude
	/// </value>
	RevFlag DeepenNotFlag { get; }

	/// <summary>RevCommit with a depth (in commits) from a root.</summary>
	public class Commit : RevCommit {
		/// <summary>Depth of this commit in the graph, via shortest path.</summary>
		internal int depth;

		internal bool isBoundary;

		/// <summary>
		/// True if this commit was excluded due to a shallow fetch
		/// setting. All its children are thus boundary commits.
		/// </summary>
		internal bool makesChildBoundary;

		/// <summary>Get depth</summary>
		/// <value>depth of this commit, as found by the shortest path.</value>
		public virtual int Depth => depth;

		/// <summary>Whether at least one commit was excluded due to shallow fetch</summary>
		/// <value>
		/// true if at least one of this commit's parents was excluded
		///         due to a shallow fetch setting, false otherwise
		/// </value>
		public virtual bool IsBoundary => isBoundary;

		/// <summary>Initialize a new commit.</summary>
		/// <param name="id">object name for the commit.</param>
		protected internal Commit(AnyObjectId id) : this(id, -1) {
		}

		/// <summary>Initialize a new commit.</summary>
		/// <param name="id">object name for the commit.</param>
		/// <param name="graphPosition">the position of this commit in the commit graph</param>
		protected internal Commit(AnyObjectId id, int graphPosition) : base(id, graphPosition) {
			depth = -1;
		}
	}

	/// <summary>Subclass of RevWalk that performs depth filtering.</summary>
	public class RevWalk : global::NGit.Revwalk.RevWalk, IDepthWalk {
		internal readonly int depth;

		internal int deepenSince;

		internal List<ObjectId> deepenNots;

		internal readonly RevFlag REINTERESTING;

		internal readonly RevFlag DEEPEN_NOT;

		/// <summary>Create RevWalk</summary>
		/// <param name="repo">Repository to walk</param>
		/// <param name="depth">Maximum depth to return</param>
		public RevWalk(Repository repo, int depth) : base(repo) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/// <summary>Create RevWalk</summary>
		/// <param name="or">ObjectReader to use</param>
		/// <param name="depth">Maximum depth to return</param>
		public RevWalk(global::NGit.ObjectReader or, int depth) : base(or) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/// <summary>Mark a root commit (i.e., one whose depth should be considered 0.)</summary>
		/// <param name="c">Commit to mark</param>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		/// <exception cref="IncorrectObjectTypeException">if object has an unexpected type</exception>
		/// <exception cref="MissingObjectException">if object is missing</exception>
		public virtual void MarkRoot(RevCommit c) {
			if (c is IDepthWalk.Commit) {
				((IDepthWalk.Commit)c).depth = 0;
			}
			base.MarkStart(c);
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new IDepthWalk.Commit(id, graphPos);
		}

		public virtual int Depth => depth;

		public virtual int DeepenSince => deepenSince;

		/// <summary>Sets the deepen-since value.</summary>
		/// <param name="limit">new deepen-since value</param>
		public virtual void SetDeepenSince(int limit) {
			deepenSince = limit;
		}

		public virtual List<ObjectId> DeepenNots => deepenNots;

		/// <summary>
		/// Mark objects that the client specified using
		/// --shallow-exclude. Objects that are not commits have no
		/// effect.
		/// </summary>
		/// <param name="deepenNots">specified objects</param>
		public virtual void SetDeepenNots(List<ObjectId> deepenNots) {
			this.deepenNots = Objects.RequireNonNull<List<ObjectId>>(deepenNots);
		}

		/// <remarks>Deprecated. use <see cref="RevFlag.Unshallow"/> instead</remarks>
		public virtual RevFlag UnshallowFlag => RevFlag.Unshallow;

		public virtual RevFlag ReinterestingFlag => REINTERESTING;

		public virtual RevFlag DeepenNotFlag => DEEPEN_NOT;

		/// <summary>Convert to ObjectWalk with same objects</summary>
		public override IDepthWalk.ObjectWalk ToObjectWalkWithSameObjects() {
			IDepthWalk.ObjectWalk ow = new IDepthWalk.ObjectWalk(reader, depth);
			ow.deepenSince = deepenSince;
			ow.deepenNots = deepenNots;
			ow.objects = objects;
			ow.freeFlags = freeFlags;
			return ow;
		}
	}

	/// <summary>Subclass of ObjectWalk that performs depth filtering.</summary>
	public class ObjectWalk : global::NGit.Revwalk.ObjectWalk, IDepthWalk {
		internal readonly int depth;

		internal int deepenSince;

		internal List<ObjectId> deepenNots;

		internal readonly RevFlag REINTERESTING;

		internal readonly RevFlag DEEPEN_NOT;

		/// <summary>Create ObjectWalk</summary>
		/// <param name="repo">Repository to walk</param>
		/// <param name="depth">Maximum depth to return</param>
		public ObjectWalk(Repository repo, int depth) : base(repo) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/// <summary>Create ObjectWalk</summary>
		/// <param name="or">Object Reader</param>
		/// <param name="depth">Maximum depth to return</param>
		public ObjectWalk(global::NGit.ObjectReader or, int depth) : base(or) {
			this.depth = depth;
			this.deepenNots = Collections.EmptyList<ObjectId>();
			this.REINTERESTING = NewFlag("REINTERESTING");
			//$NON-NLS-1$
			this.DEEPEN_NOT = NewFlag("DEEPEN_NOT");
			//$NON-NLS-1$
		}

		/// <summary>Mark a root commit (i.e., one whose depth should be considered 0.)</summary>
		/// <param name="o">Commit to mark</param>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		/// <exception cref="IncorrectObjectTypeException">if object has an unexpected type</exception>
		/// <exception cref="MissingObjectException">if object is missing</exception>
		public virtual void MarkRoot(RevObject o) {
			RevObject c = o;
			while (c is RevTag) {
				c = ((RevTag)c).Object;
				ParseHeaders(c);
			}
			if (c is IDepthWalk.Commit) {
				((IDepthWalk.Commit)c).depth = 0;
			}
			base.MarkStart(o);
		}

		/// <summary>
		/// Mark an element which used to be shallow in the client, but which
		/// should now be considered a full commit. Any ancestors of this commit
		/// should be included in the walk, even if they are the ancestor of an
		/// uninteresting commit.
		/// </summary>
		/// <param name="c">Commit to mark</param>
		/// <exception cref="MissingObjectException">if object is missing</exception>
		/// <exception cref="IncorrectObjectTypeException">if object has an unexpected type</exception>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		public virtual void MarkUnshallow(RevObject c) {
			if (c is RevCommit) {
				c.Add(RevFlag.Unshallow);
			}
			base.MarkStart(c);
		}

		protected internal override RevCommit CreateCommit(AnyObjectId id, int graphPos) {
			return new IDepthWalk.Commit(id, graphPos);
		}

		public virtual int Depth => depth;

		public virtual int DeepenSince => deepenSince;

		public virtual List<ObjectId> DeepenNots => deepenNots;

		/// <remarks>Deprecated. use <see cref="RevFlag.Unshallow"/> instead</remarks>
		public virtual RevFlag UnshallowFlag => RevFlag.Unshallow;

		public virtual RevFlag ReinterestingFlag => REINTERESTING;

		public virtual RevFlag DeepenNotFlag => DEEPEN_NOT;
	}
}
