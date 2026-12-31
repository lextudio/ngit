/*
 * Copyright (C) 2006-2008, Shawn O. Pearce <spearce@spearce.org> and others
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
/// Pairing of a name and the <see cref="ObjectId"/> it currently
/// has.
/// </summary>
/// <remarks>
/// <para>
/// A ref in Git is (more or less) a variable that holds a single object
/// identifier. The object identifier can be any valid Git object (blob, tree,
/// commit, annotated tag, ...).
/// </para><para>
/// The ref name has the attributes of the ref that was asked for as well as the
/// ref it was resolved to for symbolic refs plus the object id it points to and
/// (for tags) the peeled target object id, i.e. the tag resolved recursively
/// until a non-tag object is referenced.</para>
/// </remarks>
[Sharpen.JavaName("Ref")]
public interface IRef {
	/// <summary>Location where a <see cref="IRef"/> is stored.</summary>
	public class Storage : Sharpen.Enum {
		/// <summary>The ref does not exist yet, updating it may create it.</summary>
		/// <remarks>Creation is likely to choose <see cref="IRef.Storage.Loose"/> storage.</remarks>
		[Sharpen.JavaName("NEW")] public static readonly Storage New = (Storage)new Storage(true, false).Init("NEW", 0);

		/// <summary>The ref is stored in a file by itself.</summary>
		/// <remarks>Updating this ref affects only this ref.</remarks>
		[Sharpen.JavaName("LOOSE")] public static readonly Storage Loose = (Storage)new Storage(true, false).Init("LOOSE", 1);

		/// <summary>The ref is stored in the <c>packed-refs</c> file, with others.</summary>
		/// <remarks>
		/// Updating this ref requires rewriting the file, with perhaps many
		/// other refs being included at the same time.
		/// </remarks>
		[Sharpen.JavaName("PACKED")] public static readonly Storage Packed = (Storage)new Storage(false, true).Init("PACKED", 2);

		/// <summary>The ref is both <see cref="IRef.Storage.Loose"/> and <see cref="IRef.Storage.Packed"/>.</summary>
		/// <remarks>
		/// Updating this ref requires only updating the loose file, but deletion
		/// requires updating both the loose file and the packed refs file.
		/// </remarks>
		[Sharpen.JavaName("LOOSE_PACKED")] public static readonly Storage LoosePacked = (Storage)new Storage(true, true).Init("LOOSE_PACKED", 3);

		/// <summary>The ref came from a network advertisement and storage is unknown.</summary>
		/// <remarks>
		/// This ref cannot be updated without Git-aware support on the remote
		/// side, as Git-aware code consolidate the remote refs and reported them
		/// to this process.
		/// </remarks>
		[Sharpen.JavaName("NETWORK")] public static readonly Storage Network = (Storage)new Storage(false, false).Init("NETWORK", 4);

		private static readonly Storage[] values_ = { New, Loose, Packed, LoosePacked, Network };

		public static Storage[] Values() {
			return (Storage[])values_.Clone();
		}

		public static Storage ValueOf(string name) {
			return (Storage)Sharpen.Enum.ValueOf(typeof(Storage), name);
		}

		internal readonly bool loose;

		internal readonly bool packed;

		internal Storage(bool l, bool p) {
			loose = l;
			packed = p;
		}

		/// <summary>Whether this storage has a loose file</summary>
		/// <value>true if this storage has a loose file.</value>
		public virtual bool IsLoose => loose;

		/// <summary>Whether this storage is inside the packed file</summary>
		/// <value>true if this storage is inside the packed file.</value>
		public virtual bool IsPacked => packed;
	}

	/// <summary>Update index value when a reference doesn't have one</summary>
	[Sharpen.JavaName("UNDEFINED_UPDATE_INDEX")] public const long UndefinedUpdateIndex = -1L;

	/// <summary>What this ref is called within the repository.</summary>
	/// <value>name of this ref.</value>
	string Name { get; }

	/// <summary>Test if this reference is a symbolic reference.</summary>
	/// <value>
	/// true if this is a symbolic reference; false if this reference
	///         contains its own ObjectId.
	/// </value>
	/// <remarks>
	/// A symbolic reference does not have its own
	/// <see cref="global::NGit.ObjectId"/> value, but instead points to
	/// another <c>Ref</c> in the same database and always uses that other
	/// reference's value as its own.
	/// </remarks>
	bool IsSymbolic { get; }

	/// <summary>Traverse target references until <see cref="IRef.IsSymbolic"/> is false.</summary>
	/// <value>the reference that actually stores the ObjectId value.</value>
	/// <remarks>
	/// <para>
	/// If <see cref="IRef.IsSymbolic"/> is false, returns <c>this</c>.
	/// </para><para>
	/// If <see cref="IRef.IsSymbolic"/> is true, this method recursively traverses
	/// <see cref="IRef.Target"/> until <see cref="IRef.IsSymbolic"/> returns false.
	/// </para><para>
	/// This method is effectively
	///
	/// <code>
	/// return isSymbolic() ? getTarget().getLeaf() : this;
	/// </code></para>
	/// </remarks>
	IRef Leaf { get; }

	/// <summary>Get the reference this reference points to, or <c>this</c>.</summary>
	/// <value>the target reference, or <c>this</c>.</value>
	/// <remarks>
	/// <para>
	/// If <see cref="IRef.IsSymbolic"/> is true this method returns the reference it
	/// directly names, which might not be the leaf reference, but could be
	/// another symbolic reference.
	/// </para><para>
	/// If this is a leaf level reference that contains its own ObjectId,this
	/// method returns <c>this</c>.</para>
	/// </remarks>
	IRef Target { get; }

	/// <summary>Cached value of this ref.</summary>
	/// <value>
	/// the value of this ref at the last time we read it. May be
	///         <c>null</c> to indicate a ref that does not exist yet or a
	///         symbolic ref pointing to an unborn branch.
	/// </value>
	global::NGit.ObjectId ObjectId { get; }

	/// <summary>Cached value of <c>ref^{}</c> (the ref peeled to commit).</summary>
	/// <value>
	/// if this ref is an annotated tag the id of the commit (or tree or
	///         blob) that the annotated tag refers to; <c>null</c> if this ref
	///         does not refer to an annotated tag.
	/// </value>
	global::NGit.ObjectId PeeledObjectId { get; }

	/// <summary>Whether the Ref represents a peeled tag.</summary>
	/// <value>whether the Ref represents a peeled tag.</value>
	bool IsPeeled { get; }

	/// <summary>How was this ref obtained?</summary>
	/// <returns>type of ref.</returns>
	/// <remarks>
	/// The current storage model of a Ref may influence how the ref must be
	/// updated or deleted from the repository.
	/// </remarks>
	IRef.Storage GetStorage();

	/// <summary>
	/// Indicator of the relative order between updates of a specific reference
	/// name. A number that increases when a reference is updated.
	/// </summary>
	/// <value>the update index (i.e. version) of this reference.</value>
	/// <exception cref="System.NotSupportedException">
	/// if the creator of the instance (e.g. <see cref="RefDatabase"/>)
	///             doesn't support versioning and doesn't override this method
	/// </exception>
	/// <remarks>
	/// <para>
	/// With symbolic references, the update index refers to updates of the
	/// symbolic reference itself. For example, if HEAD points to
	/// refs/heads/master, then the update index for exactRef("HEAD") will only
	/// increase when HEAD changes to point to another ref, regardless of how
	/// many times refs/heads/master is updated.
	/// </para><para>
	/// Should not be used unless the <c>RefDatabase</c> that instantiated the
	/// ref supports versioning (see <see cref="RefDatabase.HasVersioning"/>)</para>
	/// </remarks>
	long UpdateIndex {
		get {
			throw new System.NotSupportedException();
		}
	}
}
