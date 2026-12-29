/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2006, 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, 2020, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using References = NGit.Util.References;

/*
 * Mutable builder to construct a commit recording the state of a project.
 *
 * Applications should use this object when they need to manually construct a
 * commit and want precise control over its fields. For a higher level interface
 * see {@link org.eclipse.jgit.api.CommitCommand}.
 *
 * To read a commit object, construct a {@link org.eclipse.jgit.revwalk.RevWalk}
 * and obtain a {@link org.eclipse.jgit.revwalk.RevCommit} instance by calling
 * {@link org.eclipse.jgit.revwalk.RevWalk#parseCommit(AnyObjectId)}.
 */
public class CommitBuilder : ObjectBuilder {
	private static readonly ObjectId[] EMPTY_OBJECTID_LIST = new ObjectId[0];

	private static readonly byte[] htree = Constants.EncodeASCII("tree");

	//$NON-NLS-1$
	private static readonly byte[] hparent = Constants.EncodeASCII("parent");

	//$NON-NLS-1$
	private static readonly byte[] hauthor = Constants.EncodeASCII("author");

	//$NON-NLS-1$
	private static readonly byte[] hcommitter = Constants.EncodeASCII("committer");

	//$NON-NLS-1$
	private static readonly byte[] hgpgsig = Constants.EncodeASCII("gpgsig");

	//$NON-NLS-1$
	private ObjectId treeId;

	private ObjectId[] parentIds;

	private PersonIdent committer;

	/*
	 * Initialize an empty commit.
	 */
	public CommitBuilder() {
		parentIds = EMPTY_OBJECTID_LIST;
	}

	/*
	 * Get id of the root tree listing this commit's snapshot.
	 *
	 * @return id of the root tree listing this commit's snapshot.
	 */
	public virtual ObjectId GetTreeId() {
		return treeId;
	}

	/*
	 * Set the tree id for this commit object.
	 *
	 * @param id
	 *            the tree identity.
	 */
	public virtual void SetTreeId(AnyObjectId id) {
		treeId = id.Copy();
	}

	/*
	 * Get the author of this commit (who wrote it).
	 *
	 * @return the author of this commit (who wrote it).
	 */
	public override PersonIdent GetAuthor() {
		return base.GetAuthor();
	}

	/*
	 * Set the author (name, email address, and date) of who wrote the commit.
	 *
	 * @param newAuthor
	 *            the new author. Should not be null.
	 */
	public override void SetAuthor(PersonIdent newAuthor) {
		base.SetAuthor(newAuthor);
	}

	/*
	 * Get the committer and commit time for this object.
	 *
	 * @return the committer and commit time for this object.
	 */
	public virtual PersonIdent GetCommitter() {
		return committer;
	}

	/*
	 * Set the committer and commit time for this object.
	 *
	 * @param newCommitter
	 *            the committer information. Should not be null.
	 */
	public virtual void SetCommitter(PersonIdent newCommitter) {
		committer = newCommitter;
	}

	/*
	 * Get the ancestors of this commit.
	 *
	 * @return the ancestors of this commit. Never null.
	 */
	public virtual ObjectId[] GetParentIds() {
		return parentIds;
	}

	/*
	 * Set the parent of this commit.
	 *
	 * @param newParent
	 *            the single parent for the commit.
	 */
	public virtual void SetParentId(AnyObjectId newParent) {
		parentIds = new ObjectId[] { newParent.Copy() };
	}

	/*
	 * Set the parents of this commit.
	 *
	 * @param parent1
	 *            the first parent of this commit. Typically this is the current
	 *            value of the {@code HEAD} reference and is thus the current
	 *            branch's position in history.
	 * @param parent2
	 *            the second parent of this merge commit. Usually this is the
	 *            branch being merged into the current branch.
	 */
	public virtual void SetParentIds(AnyObjectId parent1, AnyObjectId parent2) {
		parentIds = new ObjectId[] { parent1.Copy(), parent2.Copy() };
	}

	/*
	 * Set the parents of this commit.
	 *
	 * @param newParents
	 *            the entire list of parents for this commit.
	 */
	public virtual void SetParentIds(params ObjectId[] newParents) {
		parentIds = new ObjectId[newParents.Length];
		for (int i = 0; i < newParents.Length; i++) {
			parentIds[i] = newParents[i].Copy();
		}
	}

	/*
	 * Set the parents of this commit.
	 *
	 * @param newParents
	 *            the entire list of parents for this commit.
	 */
	public virtual void SetParentIds<T0_>(List<T0_> newParents) where T0_ : AnyObjectId {
		parentIds = new ObjectId[newParents.Size()];
		for (int i = 0; i < newParents.Size(); i++) {
			parentIds[i] = newParents.Get(i).Copy();
		}
	}

	/*
	 * Add a parent onto the end of the parent list.
	 *
	 * @param additionalParent
	 *            new parent to add onto the end of the current parent list.
	 */
	public virtual void AddParentId(AnyObjectId additionalParent) {
		if (parentIds.Length == 0) {
			SetParentId(additionalParent);
		}
		else {
			ObjectId[] newParents = new ObjectId[parentIds.Length + 1];
			JavaSystem.Arraycopy(parentIds, 0, newParents, 0, parentIds.Length);
			newParents[parentIds.Length] = additionalParent.Copy();
			parentIds = newParents;
		}
	}

	public override byte[] Build() {
		ByteArrayOutputStream os = new ByteArrayOutputStream();
		OutputStreamWriter w = new OutputStreamWriter(os, GetEncoding());
		try {
			os.Write(htree);
			os.Write(' ');
			GetTreeId().CopyTo(os);
			os.Write('\n');
			foreach (ObjectId p in GetParentIds()) {
				os.Write(hparent);
				os.Write(' ');
				p.CopyTo(os);
				os.Write('\n');
			}
			os.Write(hauthor);
			os.Write(' ');
			w.Write(GetAuthor().ToExternalString());
			w.Flush();
			os.Write('\n');
			os.Write(hcommitter);
			os.Write(' ');
			w.Write(GetCommitter().ToExternalString());
			w.Flush();
			os.Write('\n');
			GpgSignature signature = GetGpgSignature();
			if (signature != null) {
				os.Write(hgpgsig);
				os.Write(' ');
				ObjectBuilder.WriteMultiLineHeader(signature.ToExternalString(), os, true);
				os.Write('\n');
			}
			ObjectBuilder.WriteEncoding(GetEncoding(), os);
			os.Write('\n');
			if (GetMessage() != null) {
				w.Write(GetMessage());
				w.Flush();
			}
		}
		catch (System.IO.IOException err) {
			// This should never occur, the only way to get it above is
			// for the ByteArrayOutputStream to throw, but it doesn't.
			//
			throw new Sharpen.RuntimeException(Throwables.TextOf(err), err);
		}
		return os.ToByteArray();
	}

	/*
	 * Format this builder's state as a commit object.
	 *
	 * @return this object in the canonical commit format, suitable for storage
	 *         in a repository.
	 * @throws java.io.UnsupportedEncodingException
	 *             the encoding specified by {@link #getEncoding()} is not
	 *             supported by this Java runtime.
	 */
	public virtual byte[] ToByteArray() {
		return Build();
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("Commit");
		r.Append("={\n");
		r.Append("tree ");
		r.Append(treeId != null ? treeId.Name() : "NOT_SET");
		r.Append("\n");
		foreach (ObjectId p in parentIds) {
			r.Append("parent ");
			r.Append(p.Name());
			r.Append("\n");
		}
		r.Append("author ");
		r.Append(GetAuthor() != null ? GetAuthor().ToString() : "NOT_SET");
		r.Append("\n");
		r.Append("committer ");
		r.Append(committer != null ? committer.ToString() : "NOT_SET");
		r.Append("\n");
		r.Append("gpgSignature ");
		GpgSignature signature = GetGpgSignature();
		r.Append(signature != null ? signature.ToString() : "NOT_SET");
		r.Append("\n");
		Charset encoding = GetEncoding();
		if (!References.IsSameObject<Charset>(encoding, StandardCharsets.UTF_8)) {
			r.Append("encoding ");
			r.Append(encoding.Name());
			r.Append("\n");
		}
		r.Append("\n");
		r.Append(GetMessage() != null ? GetMessage() : "");
		r.Append("}");
		return r.ToString();
	}
}
