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

/*
 * Writes out refs to {@link org.eclipse.jgit.lib.Constants#PACKED_REFS} file by
 * computing and applying all the missing traits for optimized reads.
 *
 * @since 7.7
 */
public abstract class PackedRefsWriter {
	/* Refs to be written. */
	protected internal Collection<Ref> refs;

	/* Traits that are applicable to the refs. */
	protected internal readonly EnumSet<PackedRefsTrait> traits;

	/*
	 * <p>
	 * Constructor for PackedRefsWriter.
	 * </p>
	 *
	 * @param refs
	 *            the complete set of references. This should have been computed
	 *            by applying updates to the advertised refs already discovered.
	 * @param traits
	 *            traits that are applicable to the refs. If any traits are
	 *            missing, they would be applied before writing, but the
	 *            specified traits are not re-computed/checked.
	 * @param refDb
	 *            refDb where the packed-refs file should be written.
	 *
	 * @throws IOException
	 *             if it is not able to peel any of the tags.
	 * @since 7.7
	 */
	public PackedRefsWriter(Collection<Ref> refs, EnumSet<PackedRefsTrait> traits, RefDatabase refDb) : this(refs, traits) {
		ApplyMissingTraits(refDb);
	}

	/*
	 * <p>
	 * Constructor for PackedRefsWriter.
	 * </p>
	 *
	 * <p>
	 * Stores the provided refs and traits without applying any missing traits.
	 * Intended for use by subclasses that manage trait application themselves.
	 * </p>
	 *
	 * @param refs
	 *            the complete set of references. This should have been computed
	 *            by applying updates to the advertised refs already discovered.
	 * @param traits
	 *            traits that are applicable to the refs.
	 */
	protected internal PackedRefsWriter(Collection<Ref> refs, EnumSet<PackedRefsTrait> traits) {
		this.refs = refs;
		this.traits = traits;
	}

	/*
	 * Rebuild the {@link org.eclipse.jgit.lib.Constants#INFO_REFS}.
	 * <p>
	 * This method rebuilds the contents of the
	 * {@link org.eclipse.jgit.lib.Constants#INFO_REFS} file to match the passed
	 * list of references.
	 *
	 * @throws java.io.IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	public virtual void WriteInfoRefs() {
		StringWriter w = new StringWriter();
		char[] tmp = new char[Constants.OBJECT_ID_STRING_LENGTH];
		foreach (Ref r in refs) {
			if (Constants.HEAD.Equals(r.GetName())) {
				// Historically HEAD has never been published through
				// the INFO_REFS file. This is a mistake, but its the
				// way things are.
				//
				continue;
			}
			ObjectId objectId = r.GetObjectId();
			if (objectId == null) {
				// Symrefs to unborn branches aren't advertised in the info/refs
				// file.
				continue;
			}
			objectId.CopyTo(tmp, w);
			w.Write('\t');
			w.Write(r.GetName());
			w.Write('\n');
			ObjectId peeledObjectId = r.GetPeeledObjectId();
			if (peeledObjectId != null) {
				peeledObjectId.CopyTo(tmp, w);
				w.Write('\t');
				w.Write(r.GetName());
				w.Write("^{}\n");
				//$NON-NLS-1$
			}
		}
		WriteFile(Constants.INFO_REFS, Constants.Encode(w.ToString()));
	}

	/*
	 * Rebuild the {@link org.eclipse.jgit.lib.Constants#PACKED_REFS} file.
	 * <p>
	 * This method rebuilds the contents of the
	 * {@link org.eclipse.jgit.lib.Constants#PACKED_REFS} file to match the
	 * passed list of references, including only those refs that have a storage
	 * type of {@link org.eclipse.jgit.lib.Ref.Storage#PACKED}.
	 *
	 * @throws java.io.IOException
	 *             writing is not supported, or attempting to write the file
	 *             failed, possibly due to permissions or remote disk full, etc.
	 */
	public virtual void WritePackedRefs() {
		StringWriter w = new StringWriter();
		w.Write(RefDirectory.PACKED_REFS_HEADER);
		foreach (PackedRefsTrait t in traits) {
			w.Write(t.Value());
		}
		w.Write('\n');
		char[] tmp = new char[Constants.OBJECT_ID_STRING_LENGTH];
		foreach (Ref r in refs) {
			if (r.GetStorage() != Ref.Storage.PACKED) {
				continue;
			}
			ObjectId objectId = r.GetObjectId();
			if (objectId == null) {
				// A packed ref cannot be a symref, let alone a symref
				// to an unborn branch.
				throw new System.NullReferenceException();
			}
			objectId.CopyTo(tmp, w);
			w.Write(' ');
			w.Write(r.GetName());
			w.Write('\n');
			ObjectId peeledObjectId = r.GetPeeledObjectId();
			if (peeledObjectId != null) {
				w.Write('^');
				peeledObjectId.CopyTo(tmp, w);
				w.Write('\n');
			}
		}
		WriteFile(Constants.PACKED_REFS, Constants.Encode(w.ToString()));
	}

	/*
	 * Access the new refs after all the necessary traits were applied.
	 *
	 * @return refs with all the traits applied
	 */
	public virtual global::NGit.Util.RefList<Ref> AsRefList() {
		global::NGit.Util.RefList.Builder<Ref> builder = new global::NGit.Util.RefList.Builder<Ref>(this.refs.Size());
		foreach (Ref each in refs) {
			builder.Add(each);
		}
		return builder.ToRefList();
	}

	/*
	 * Handles actual writing of ref files to the git repository, which may
	 * differ slightly depending on the destination and transport.
	 *
	 * @param file
	 *            path to ref file.
	 * @param content
	 *            byte content of file to be written.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal abstract void WriteFile(string file, byte[] content);

	private void ApplyMissingTraits(RefDatabase refDb) {
		if (!traits.Contains(PackedRefsTrait.SORTED)) {
			refs = RefComparator.Sort(refs);
			traits.Add(PackedRefsTrait.SORTED);
		}
		if (traits.Contains(PackedRefsTrait.FULLY_PEELED)) {
			// fully-peeled implies peeled.
			traits.Add(PackedRefsTrait.PEELED);
			return;
		}
		Collection<Ref> peeledRefs = new ArrayList<Ref>();
		foreach (Ref @ref in refs) {
			if (@ref.IsPeeled() || (traits.Contains(PackedRefsTrait.PEELED) && @ref.GetName().StartsWithOrdinal(Constants.R_TAGS))) {
				// trust refs/tags/... when caller provides peeled trait.
				peeledRefs.Add(@ref);
			}
			else {
				peeledRefs.Add(refDb.Peel(@ref));
			}
		}
		refs = peeledRefs;
		traits.Add(PackedRefsTrait.PEELED);
		traits.Add(PackedRefsTrait.FULLY_PEELED);
	}
}
