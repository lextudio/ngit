/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/*
 * A {@link org.eclipse.jgit.lib.Ref} that points directly at an
 * {@link org.eclipse.jgit.lib.ObjectId}.
 */
public abstract class ObjectIdRef : Ref {
	/* Any reference whose peeled value is not yet known. */
	public class Unpeeled : ObjectIdRef {
		/*
		 * Create a new ref pairing.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref. May be {@code null} to indicate
		 *            a ref that does not exist yet.
		 */
		public Unpeeled(Ref.Storage st, string name, global::NGit.ObjectId id) : base(st, name, id, Ref.UNDEFINED_UPDATE_INDEX) {
		}

		/*
		 * Create a new ref pairing with update index.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref. May be {@code null} to indicate
		 *            a ref that does not exist yet.
		 * @param updateIndex
		 *            number increasing with each update to the reference.
		 * @since 5.3
		 */
		public Unpeeled(Ref.Storage st, string name, global::NGit.ObjectId id, long updateIndex) : base(st, name, id, updateIndex) {
		}

		public override global::NGit.ObjectId PeeledObjectId => null;

		public override bool IsPeeled => false;
	}

	/* An annotated tag whose peeled object has been cached. */
	public class PeeledTag : ObjectIdRef {
		internal readonly global::NGit.ObjectId peeledObjectId;

		/*
		 * Create a new ref pairing.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref.
		 * @param p
		 *            the first non-tag object that tag {@code id} points to.
		 */
		public PeeledTag(Ref.Storage st, string name, global::NGit.ObjectId id, global::NGit.ObjectId p) : base(st, name, id, Ref.UNDEFINED_UPDATE_INDEX) {
			peeledObjectId = p;
		}

		/*
		 * Create a new ref pairing with update index.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref. May be {@code null} to indicate
		 *            a ref that does not exist yet.
		 * @param p
		 *            the first non-tag object that tag {@code id} points to.
		 * @param updateIndex
		 *            number increasing with each update to the reference.
		 * @since 5.3
		 */
		public PeeledTag(Ref.Storage st, string name, global::NGit.ObjectId id, global::NGit.ObjectId p, long updateIndex) : base(st, name, id, updateIndex) {
			peeledObjectId = p;
		}

		public override global::NGit.ObjectId PeeledObjectId => peeledObjectId;

		public override bool IsPeeled => true;
	}

	/* A reference to a non-tag object coming from a cached source. */
	public class PeeledNonTag : ObjectIdRef {
		/*
		 * Create a new ref pairing.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref. May be {@code null} to indicate
		 *            a ref that does not exist yet.
		 */
		public PeeledNonTag(Ref.Storage st, string name, global::NGit.ObjectId id) : base(st, name, id, Ref.UNDEFINED_UPDATE_INDEX) {
		}

		/*
		 * Create a new ref pairing with update index.
		 *
		 * @param st
		 *            method used to store this ref.
		 * @param name
		 *            name of this ref.
		 * @param id
		 *            current value of the ref. May be {@code null} to indicate
		 *            a ref that does not exist yet.
		 * @param updateIndex
		 *            number increasing with each update to the reference.
		 * @since 5.3
		 */
		public PeeledNonTag(Ref.Storage st, string name, global::NGit.ObjectId id, long updateIndex) : base(st, name, id, updateIndex) {
		}

		public override global::NGit.ObjectId PeeledObjectId => null;

		public override bool IsPeeled => true;
	}

	private readonly string name;

	private readonly Ref.Storage storage;

	private readonly global::NGit.ObjectId objectId;

	private readonly long updateIndex;

	/*
	 * Create a new ref pairing.
	 *
	 * @param st
	 *            method used to store this ref.
	 * @param name
	 *            name of this ref.
	 * @param id
	 *            current value of the ref. May be {@code null} to indicate a
	 *            ref that does not exist yet.
	 * @param updateIndex
	 *            number that increases with each ref update. Set to -1 if the
	 *            storage doesn't support versioning.
	 * @since 5.3
	 */
	protected internal ObjectIdRef(Ref.Storage st, string name, global::NGit.ObjectId id, long updateIndex) {
		this.name = name;
		this.storage = st;
		this.objectId = id;
		this.updateIndex = updateIndex;
	}

	public virtual string Name => name;

	public virtual bool IsSymbolic => false;

	public virtual Ref Leaf => this;

	public virtual Ref Target => this;

	public virtual global::NGit.ObjectId ObjectId => objectId;

	public virtual Ref.Storage GetStorage() {
		return storage;
	}

	/*
	 * {@inheritDoc}
	 * @since 5.3
	 */
	public virtual long UpdateIndex {
		get {
			if (updateIndex == Ref.UNDEFINED_UPDATE_INDEX) {
				throw new System.NotSupportedException();
			}
			return updateIndex;
		}
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("Ref[");
		//$NON-NLS-1$
		r.Append(Name);
		r.Append('=');
		r.Append(global::NGit.ObjectId.ToString(ObjectId));
		r.Append('(');
		r.Append(updateIndex);
		// Print value, even if -1
		r.Append(")]");
		//$NON-NLS-1$
		return r.ToString();
	}

	public abstract global::NGit.ObjectId PeeledObjectId { get; }

	public abstract bool IsPeeled { get; }
}
