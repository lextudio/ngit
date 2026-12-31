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
using CommitCommand = NGit.Api.CommitCommand;
using IReferences = NGit.Util.IReferences;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>
/// Mutable builder to construct a commit recording the state of a project.
///
/// Applications should use this object when they need to manually construct a
/// commit and want precise control over its fields. For a higher level interface
/// see <see cref="CommitCommand"/>.
///
/// To read a commit object, construct a <see cref="RevWalk"/>
/// and obtain a <see cref="RevCommit"/> instance by calling
/// <see cref="RevWalk.ParseCommit"/>.
/// </summary>
public class CommitBuilder : ObjectBuilder {
	[Sharpen.JavaName("EMPTY_OBJECTID_LIST")] private static readonly ObjectId[] EmptyObjectidList = new ObjectId[0];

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

	/// <summary>Initialize an empty commit.</summary>
	public CommitBuilder() {
		parentIds = EmptyObjectidList;
	}

	/// <summary>Get id of the root tree listing this commit's snapshot.</summary>
	/// <value>id of the root tree listing this commit's snapshot.</value>
	public virtual ObjectId TreeId => treeId;

	/// <summary>Set the tree id for this commit object.</summary>
	/// <param name="id">the tree identity.</param>
	public virtual void SetTreeId(AnyObjectId id) {
		treeId = id.Copy();
	}

	/// <summary>Get the author of this commit (who wrote it).</summary>
	/// <value>the author of this commit (who wrote it).</value>
	public override PersonIdent Author {
		get {
			return base.Author;
		}
		set {
			base.Author = value;
		}
	}

	/// <summary>Get the committer and commit time for this object.</summary>
	/// <value>the committer and commit time for this object.</value>
	public virtual PersonIdent Committer {
		get {
			return committer;
		}
		set {
			committer = value;
		}
	}

	/// <summary>Get the ancestors of this commit.</summary>
	/// <value>the ancestors of this commit. Never null.</value>
	public virtual ObjectId[] ParentIds => parentIds;

	/// <summary>Set the parent of this commit.</summary>
	/// <param name="newParent">the single parent for the commit.</param>
	public virtual void SetParentId(AnyObjectId newParent) {
		parentIds = new ObjectId[] { newParent.Copy() };
	}

	/// <summary>Set the parents of this commit.</summary>
	/// <param name="parent1">
	/// the first parent of this commit. Typically this is the current
	///            value of the <c>HEAD</c> reference and is thus the current
	///            branch's position in history.
	/// </param>
	/// <param name="parent2">
	/// the second parent of this merge commit. Usually this is the
	///            branch being merged into the current branch.
	/// </param>
	public virtual void SetParentIds(AnyObjectId parent1, AnyObjectId parent2) {
		parentIds = new ObjectId[] { parent1.Copy(), parent2.Copy() };
	}

	/// <summary>Set the parents of this commit.</summary>
	/// <param name="newParents">the entire list of parents for this commit.</param>
	public virtual void SetParentIds(params ObjectId[] newParents) {
		parentIds = new ObjectId[newParents.Length];
		for (int i = 0; i < newParents.Length; i++) {
			parentIds[i] = newParents[i].Copy();
		}
	}

	/// <summary>Set the parents of this commit.</summary>
	/// <param name="newParents">the entire list of parents for this commit.</param>
	public virtual void SetParentIds<T0_>(List<T0_> newParents) where T0_ : AnyObjectId {
		parentIds = new ObjectId[newParents.Size()];
		for (int i = 0; i < newParents.Size(); i++) {
			parentIds[i] = newParents.Get(i).Copy();
		}
	}

	/// <summary>Add a parent onto the end of the parent list.</summary>
	/// <param name="additionalParent">new parent to add onto the end of the current parent list.</param>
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
		OutputStreamWriter w = new OutputStreamWriter(os, Encoding);
		try {
			os.Write(htree);
			os.Write(' ');
			TreeId.CopyTo(os);
			os.Write('\n');
			foreach (ObjectId p in ParentIds) {
				os.Write(hparent);
				os.Write(' ');
				p.CopyTo(os);
				os.Write('\n');
			}
			os.Write(hauthor);
			os.Write(' ');
			w.Write(Author.ToExternalString());
			w.Flush();
			os.Write('\n');
			os.Write(hcommitter);
			os.Write(' ');
			w.Write(Committer.ToExternalString());
			w.Flush();
			os.Write('\n');
			global::NGit.GpgSignature signature = GpgSignature;
			if (signature != null) {
				os.Write(hgpgsig);
				os.Write(' ');
				ObjectBuilder.WriteMultiLineHeader(signature.ToExternalString(), os, true);
				os.Write('\n');
			}
			ObjectBuilder.WriteEncoding(Encoding, os);
			os.Write('\n');
			if (Message != null) {
				w.Write(Message);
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

	/// <summary>Format this builder's state as a commit object.</summary>
	/// <returns>
	/// this object in the canonical commit format, suitable for storage
	///         in a repository.
	/// </returns>
	/// <remarks>
	/// Throws <c>java.io.UnsupportedEncodingException</c> the encoding specified by <see cref="ObjectBuilder.Encoding"/> is not
	///             supported by this Java runtime.
	/// </remarks>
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
		r.Append(Author != null ? Author.ToString() : "NOT_SET");
		r.Append("\n");
		r.Append("committer ");
		r.Append(committer != null ? committer.ToString() : "NOT_SET");
		r.Append("\n");
		r.Append("gpgSignature ");
		global::NGit.GpgSignature signature = GpgSignature;
		r.Append(signature != null ? signature.ToString() : "NOT_SET");
		r.Append("\n");
		Charset encoding = Encoding;
		if (!IReferences.IsSameObject<Charset>(encoding, StandardCharsets.UTF_8)) {
			r.Append("encoding ");
			r.Append(encoding.Name());
			r.Append("\n");
		}
		r.Append("\n");
		r.Append(Message != null ? Message : "");
		r.Append("}");
		return r.ToString();
	}
}
