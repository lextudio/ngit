/*
 * Copyright (C) 2008, Charles O'Farrell <charleso@charleso.org>
 * Copyright (C) 2009-2010, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 * Copyright (C) 2026, Nvidia
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;

/// <summary>
/// Writes out refs to <see cref="Constants.PackedRefs"/> file by
/// computing and applying all the missing traits for optimized reads.
/// </summary>
public abstract class PackedRefsWriter {
	/// <summary>Refs to be written.</summary>
	protected internal Collection<IRef> refs;

	/// <summary>Traits that are applicable to the refs.</summary>
	protected internal readonly EnumSet<PackedRefsTrait> traits;

	/// <summary>Constructor for PackedRefsWriter.</summary>
	/// <param name="refs">
	/// the complete set of references. This should have been computed
	///            by applying updates to the advertised refs already discovered.
	/// </param>
	/// <param name="traits">
	/// traits that are applicable to the refs. If any traits are
	///            missing, they would be applied before writing, but the
	///            specified traits are not re-computed/checked.
	/// </param>
	/// <param name="refDb">refDb where the packed-refs file should be written.</param>
	/// <exception cref="System.IO.IOException">if it is not able to peel any of the tags.</exception>
	public PackedRefsWriter(Collection<IRef> refs, EnumSet<PackedRefsTrait> traits, RefDatabase refDb) : this(refs, traits) {
		ApplyMissingTraits(refDb);
	}

	/// <summary>Constructor for PackedRefsWriter.</summary>
	/// <param name="refs">
	/// the complete set of references. This should have been computed
	///            by applying updates to the advertised refs already discovered.
	/// </param>
	/// <param name="traits">traits that are applicable to the refs.</param>
	/// <remarks>
	/// Stores the provided refs and traits without applying any missing traits.
	/// Intended for use by subclasses that manage trait application themselves.
	/// </remarks>
	protected internal PackedRefsWriter(Collection<IRef> refs, EnumSet<PackedRefsTrait> traits) {
		this.refs = refs;
		this.traits = traits;
	}

	/// <summary>Rebuild the <see cref="Constants.InfoRefs"/>.</summary>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>
	/// This method rebuilds the contents of the
	/// <see cref="Constants.InfoRefs"/> file to match the passed
	/// list of references.
	/// </remarks>
	public virtual void WriteInfoRefs() {
		StringWriter w = new StringWriter();
		char[] tmp = new char[Constants.ObjectIdStringLength];
		foreach (IRef r in refs) {
			if (Constants.Head.Equals(r.Name)) {
				// Historically HEAD has never been published through
				// the INFO_REFS file. This is a mistake, but its the
				// way things are.
				//
				continue;
			}
			ObjectId objectId = r.ObjectId;
			if (objectId == null) {
				// Symrefs to unborn branches aren't advertised in the info/refs
				// file.
				continue;
			}
			objectId.CopyTo(tmp, w);
			w.Write('\t');
			w.Write(r.Name);
			w.Write('\n');
			ObjectId peeledObjectId = r.PeeledObjectId;
			if (peeledObjectId != null) {
				peeledObjectId.CopyTo(tmp, w);
				w.Write('\t');
				w.Write(r.Name);
				w.Write("^{}\n");
				//$NON-NLS-1$
			}
		}
		WriteFile(Constants.InfoRefs, Constants.Encode(w.ToString()));
	}

	/// <summary>Rebuild the <see cref="Constants.PackedRefs"/> file.</summary>
	/// <exception cref="System.IO.IOException">
	/// writing is not supported, or attempting to write the file
	///             failed, possibly due to permissions or remote disk full, etc.
	/// </exception>
	/// <remarks>
	/// This method rebuilds the contents of the
	/// <see cref="Constants.PackedRefs"/> file to match the
	/// passed list of references, including only those refs that have a storage
	/// type of <see cref="IRef.Storage.Packed"/>.
	/// </remarks>
	public virtual void WritePackedRefs() {
		StringWriter w = new StringWriter();
		w.Write(RefDirectory.PackedRefsHeader);
		foreach (PackedRefsTrait t in traits) {
			w.Write(t.Value());
		}
		w.Write('\n');
		char[] tmp = new char[Constants.ObjectIdStringLength];
		foreach (IRef r in refs) {
			if (r.GetStorage() != IRef.Storage.Packed) {
				continue;
			}
			ObjectId objectId = r.ObjectId;
			if (objectId == null) {
				// A packed ref cannot be a symref, let alone a symref
				// to an unborn branch.
				throw new System.NullReferenceException();
			}
			objectId.CopyTo(tmp, w);
			w.Write(' ');
			w.Write(r.Name);
			w.Write('\n');
			ObjectId peeledObjectId = r.PeeledObjectId;
			if (peeledObjectId != null) {
				w.Write('^');
				peeledObjectId.CopyTo(tmp, w);
				w.Write('\n');
			}
		}
		WriteFile(Constants.PackedRefs, Constants.Encode(w.ToString()));
	}

	/// <summary>Access the new refs after all the necessary traits were applied.</summary>
	/// <returns>refs with all the traits applied</returns>
	public virtual global::NGit.Util.RefList<IRef> AsRefList() {
		global::NGit.Util.RefList.Builder<IRef> builder = new global::NGit.Util.RefList.Builder<IRef>(this.refs.Size());
		foreach (IRef each in refs) {
			builder.Add(each);
		}
		return builder.ToRefList();
	}

	/// <summary>
	/// Handles actual writing of ref files to the git repository, which may
	/// differ slightly depending on the destination and transport.
	/// </summary>
	/// <param name="file">path to ref file.</param>
	/// <param name="content">byte content of file to be written.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal abstract void WriteFile(string file, byte[] content);

	private void ApplyMissingTraits(RefDatabase refDb) {
		if (!traits.Contains(PackedRefsTrait.Sorted)) {
			refs = RefComparator.Sort(refs);
			traits.Add(PackedRefsTrait.Sorted);
		}
		if (traits.Contains(PackedRefsTrait.FullyPeeled)) {
			// fully-peeled implies peeled.
			traits.Add(PackedRefsTrait.Peeled);
			return;
		}
		Collection<IRef> peeledRefs = new ArrayList<IRef>();
		foreach (IRef @ref in refs) {
			if (@ref.IsPeeled || (traits.Contains(PackedRefsTrait.Peeled) && @ref.Name.StartsWithOrdinal(Constants.RTags))) {
				// trust refs/tags/... when caller provides peeled trait.
				peeledRefs.Add(@ref);
			}
			else {
				peeledRefs.Add(refDb.Peel(@ref));
			}
		}
		refs = peeledRefs;
		traits.Add(PackedRefsTrait.Peeled);
		traits.Add(PackedRefsTrait.FullyPeeled);
	}
}
