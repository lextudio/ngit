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

/// <summary>
/// A <see cref="IRef"/> that points directly at an
/// <see cref="ObjectId"/>.
/// </summary>
public abstract class ObjectIdRef : IRef {
	/// <summary>Any reference whose peeled value is not yet known.</summary>
	public class Unpeeled : ObjectIdRef {
		/// <summary>Create a new ref pairing.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">
		/// current value of the ref. May be <c>null</c> to indicate
		///            a ref that does not exist yet.
		/// </param>
		public Unpeeled(IRef.Storage st, string name, global::NGit.ObjectId id) : base(st, name, id, IRef.UndefinedUpdateIndex) {
		}

		/// <summary>Create a new ref pairing with update index.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">
		/// current value of the ref. May be <c>null</c> to indicate
		///            a ref that does not exist yet.
		/// </param>
		/// <param name="updateIndex">number increasing with each update to the reference.</param>
		public Unpeeled(IRef.Storage st, string name, global::NGit.ObjectId id, long updateIndex) : base(st, name, id, updateIndex) {
		}

		public override global::NGit.ObjectId PeeledObjectId => null;

		public override bool IsPeeled => false;
	}

	/// <summary>An annotated tag whose peeled object has been cached.</summary>
	public class PeeledTag : ObjectIdRef {
		internal readonly global::NGit.ObjectId peeledObjectId;

		/// <summary>Create a new ref pairing.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">current value of the ref.</param>
		/// <param name="p">the first non-tag object that tag <c>id</c> points to.</param>
		public PeeledTag(IRef.Storage st, string name, global::NGit.ObjectId id, global::NGit.ObjectId p) : base(st, name, id, IRef.UndefinedUpdateIndex) {
			peeledObjectId = p;
		}

		/// <summary>Create a new ref pairing with update index.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">
		/// current value of the ref. May be <c>null</c> to indicate
		///            a ref that does not exist yet.
		/// </param>
		/// <param name="p">the first non-tag object that tag <c>id</c> points to.</param>
		/// <param name="updateIndex">number increasing with each update to the reference.</param>
		public PeeledTag(IRef.Storage st, string name, global::NGit.ObjectId id, global::NGit.ObjectId p, long updateIndex) : base(st, name, id, updateIndex) {
			peeledObjectId = p;
		}

		public override global::NGit.ObjectId PeeledObjectId => peeledObjectId;

		public override bool IsPeeled => true;
	}

	/// <summary>A reference to a non-tag object coming from a cached source.</summary>
	public class PeeledNonTag : ObjectIdRef {
		/// <summary>Create a new ref pairing.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">
		/// current value of the ref. May be <c>null</c> to indicate
		///            a ref that does not exist yet.
		/// </param>
		public PeeledNonTag(IRef.Storage st, string name, global::NGit.ObjectId id) : base(st, name, id, IRef.UndefinedUpdateIndex) {
		}

		/// <summary>Create a new ref pairing with update index.</summary>
		/// <param name="st">method used to store this ref.</param>
		/// <param name="name">name of this ref.</param>
		/// <param name="id">
		/// current value of the ref. May be <c>null</c> to indicate
		///            a ref that does not exist yet.
		/// </param>
		/// <param name="updateIndex">number increasing with each update to the reference.</param>
		public PeeledNonTag(IRef.Storage st, string name, global::NGit.ObjectId id, long updateIndex) : base(st, name, id, updateIndex) {
		}

		public override global::NGit.ObjectId PeeledObjectId => null;

		public override bool IsPeeled => true;
	}

	private readonly string name;

	private readonly IRef.Storage storage;

	private readonly global::NGit.ObjectId objectId;

	private readonly long updateIndex;

	/// <summary>Create a new ref pairing.</summary>
	/// <param name="st">method used to store this ref.</param>
	/// <param name="name">name of this ref.</param>
	/// <param name="id">
	/// current value of the ref. May be <c>null</c> to indicate a
	///            ref that does not exist yet.
	/// </param>
	/// <param name="updateIndex">
	/// number that increases with each ref update. Set to -1 if the
	///            storage doesn't support versioning.
	/// </param>
	protected internal ObjectIdRef(IRef.Storage st, string name, global::NGit.ObjectId id, long updateIndex) {
		this.name = name;
		this.storage = st;
		this.objectId = id;
		this.updateIndex = updateIndex;
	}

	public virtual string Name => name;

	public virtual bool IsSymbolic => false;

	public virtual IRef Leaf => this;

	public virtual IRef Target => this;

	public virtual global::NGit.ObjectId ObjectId => objectId;

	public virtual IRef.Storage GetStorage() {
		return storage;
	}

	public virtual long UpdateIndex {
		get {
			if (updateIndex == IRef.UndefinedUpdateIndex) {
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
