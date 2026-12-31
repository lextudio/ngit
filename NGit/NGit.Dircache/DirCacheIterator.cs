/*
 * Copyright (C) 2008-2009, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AttributesNode = NGit.Attributes.AttributesNode;
using AttributesRule = NGit.Attributes.AttributesRule;
using Constants = NGit.Constants;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using FileMode = NGit.FileMode;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using RawParseUtils = NGit.Util.RawParseUtils;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// Iterate a <see cref="DirCache"/> as part of a
/// <c>TreeWalk</c>.
/// </summary>
/// <seealso cref="TreeWalk"/>
/// <remarks>
/// This is an iterator to adapt a loaded <c>DirCache</c> instance (such as
/// read from an existing <c>.git/index</c> file) to the tree structure
/// used by a <c>TreeWalk</c>, making it possible for applications to walk
/// over any combination of tree objects already in the object database, index
/// files, or working directories.
/// </remarks>
public class DirCacheIterator : AbstractTreeIterator {
	/// <summary>Byte array holding ".gitattributes" string</summary>
	[Sharpen.JavaName("DOT_GIT_ATTRIBUTES_BYTES")] private static readonly byte[] DotGitAttributesBytes = Constants.DotGitAttributes.GetBytes(StandardCharsets.UTF_8);

	/// <summary>The cache this iterator was created to walk.</summary>
	protected internal readonly DirCache cache;

	/// <summary>The tree this iterator is walking.</summary>
	private readonly DirCacheTree tree;

	/// <summary>First position in this tree.</summary>
	private readonly int treeStart;

	/// <summary>Last position in this tree.</summary>
	private readonly int treeEnd;

	/// <summary>Special buffer to hold the ObjectId of <see cref="DirCacheIterator.currentSubtree"/>.</summary>
	private readonly byte[] subtreeId;

	/// <summary>Index of entry within <see cref="DirCacheIterator.cache"/>.</summary>
	protected internal int ptr;

	/// <summary>Next subtree to consider within <c>tree</c>.</summary>
	private int nextSubtreePos;

	/// <summary>The current file entry from <see cref="DirCacheIterator.cache"/>.</summary>
	protected internal global::NGit.Dircache.DirCacheEntry currentEntry;

	/// <summary>The subtree containing <see cref="DirCacheIterator.currentEntry"/> if this is first entry.</summary>
	protected internal DirCacheTree currentSubtree;

	/// <summary>Create a new iterator for an already loaded DirCache instance.</summary>
	/// <param name="dc">the cache to walk. It must be already loaded into memory.</param>
	/// <remarks>
	/// The iterator implementation may copy part of the cache's data during
	/// construction, so the cache must be read in prior to creating the
	/// iterator.
	/// </remarks>
	public DirCacheIterator(DirCache dc) {
		cache = dc;
		tree = dc.GetCacheTree(true);
		treeStart = 0;
		treeEnd = tree.EntrySpan;
		subtreeId = new byte[Constants.ObjectIdLength];
		if (!Eof()) {
			ParseEntry();
		}
	}

	internal DirCacheIterator(DirCacheIterator p, DirCacheTree dct) : base(p, p.path, p.pathLen + 1) {
		cache = p.cache;
		tree = dct;
		treeStart = p.ptr;
		treeEnd = treeStart + tree.EntrySpan;
		subtreeId = p.subtreeId;
		ptr = p.ptr;
		ParseEntry();
	}

	public override AbstractTreeIterator CreateSubtreeIterator(ObjectReader reader) {
		if (currentSubtree == null) {
			throw new IncorrectObjectTypeException(GetEntryObjectId(), Constants.TypeTree);
		}
		return new DirCacheIterator(this, currentSubtree);
	}

	public override EmptyTreeIterator CreateEmptyTreeIterator() {
		byte[] n = new byte[JavaMath.Max(pathLen + 1, AbstractTreeIterator.DefaultPathSize)];
		JavaSystem.Arraycopy(path, 0, n, 0, pathLen);
		n[pathLen] = unchecked((byte)('/'));
		return new EmptyTreeIterator(this, n, pathLen + 1);
	}

	public override bool HasId() {
		if (currentSubtree != null) {
			return currentSubtree.IsValid;
		}
		return currentEntry != null;
	}

	public override byte[] IdBuffer() {
		if (currentSubtree != null) {
			return currentSubtree.IsValid ? subtreeId : AbstractTreeIterator.zeroid;
		}
		if (currentEntry != null) {
			return currentEntry.IdBuffer();
		}
		return AbstractTreeIterator.zeroid;
	}

	public override int IdOffset() {
		if (currentSubtree != null) {
			return 0;
		}
		if (currentEntry != null) {
			return currentEntry.IdOffset();
		}
		return 0;
	}

	public override void Reset() {
		if (!First()) {
			ptr = treeStart;
			nextSubtreePos = 0;
			currentEntry = null;
			currentSubtree = null;
			if (!Eof()) {
				ParseEntry();
			}
		}
	}

	public override bool First() {
		return ptr == treeStart;
	}

	public override bool Eof() {
		return ptr == treeEnd;
	}

	public override void Next(int delta) {
		while (--delta >= 0) {
			if (currentSubtree != null) {
				ptr += currentSubtree.EntrySpan;
			}
			else {
				ptr++;
			}
			if (Eof()) {
				break;
			}
			ParseEntry();
		}
	}

	public override void Back(int delta) {
		while (--delta >= 0) {
			if (currentSubtree != null) {
				nextSubtreePos--;
			}
			ptr--;
			ParseEntry(false);
			if (currentSubtree != null) {
				ptr -= currentSubtree.EntrySpan - 1;
			}
		}
	}

	private void ParseEntry() {
		ParseEntry(true);
	}

	private void ParseEntry(bool forward) {
		currentEntry = cache.GetEntry(ptr);
		byte[] cep = currentEntry.path;
		if (!forward) {
			if (nextSubtreePos > 0) {
				DirCacheTree p = tree.GetChild(nextSubtreePos - 1);
				if (p.Contains(cep, pathOffset, cep.Length)) {
					nextSubtreePos--;
					currentSubtree = p;
				}
			}
		}
		if (nextSubtreePos != tree.ChildCount) {
			DirCacheTree s = tree.GetChild(nextSubtreePos);
			if (s.Contains(cep, pathOffset, cep.Length)) {
				// The current position is the first file of this subtree.
				// Use the subtree instead as the current position.
				//
				currentSubtree = s;
				nextSubtreePos++;
				if (s.IsValid) {
					s.ObjectId.CopyRawTo(subtreeId, 0);
				}
				mode = FileMode.Tree.Bits;
				path = cep;
				pathLen = pathOffset + s.NameLength();
				return;
			}
		}
		// The current position is a file/symlink/gitlink so we
		// do not have a subtree located here.
		//
		mode = currentEntry.RawMode;
		path = cep;
		pathLen = cep.Length;
		currentSubtree = null;
		// Checks if this entry is a .gitattributes file
		if (RawParseUtils.Match(path, pathOffset, DotGitAttributesBytes) == path.Length) {
			attributesNode = new DirCacheIterator.LazyLoadingAttributesNode(currentEntry.ObjectId);
		}
	}

	/// <summary>Get the DirCacheEntry for the current file.</summary>
	/// <value>
	/// the current cache entry, if this iterator is positioned on a
	///         non-tree.
	/// </value>
	public virtual global::NGit.Dircache.DirCacheEntry DirCacheEntry => currentSubtree == null ? currentEntry : null;

	/// <summary>
	/// Retrieves the <see cref="AttributesNode"/> for the
	/// current entry.
	/// </summary>
	/// <param name="reader">
	/// <see cref="ObjectReader"/> used to parse the
	///            .gitattributes entry.
	/// </param>
	/// <returns>
	/// <see cref="AttributesNode"/> for the
	///         current entry.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual AttributesNode GetEntryAttributesNode(ObjectReader reader) {
		if (attributesNode is DirCacheIterator.LazyLoadingAttributesNode) {
			attributesNode = ((DirCacheIterator.LazyLoadingAttributesNode)attributesNode).Load(reader);
		}
		return attributesNode;
	}

	/// <summary>
	/// <see cref="AttributesNode"/> implementation that provides lazy loading
	/// facilities.
	/// </summary>
	internal class LazyLoadingAttributesNode : AttributesNode {
		internal readonly ObjectId objectId;

		internal LazyLoadingAttributesNode(ObjectId objectId) : base(Collections.EmptyList<AttributesRule>()) {
			this.objectId = objectId;
		}

		internal virtual AttributesNode Load(ObjectReader reader) {
			AttributesNode r = new AttributesNode();
			ObjectLoader loader = reader.Open(objectId);
			if (loader != null) {
				using (InputStream @in = loader.OpenStream())
				{
					r.Parse(@in);
				}
			}
			return r.Rules.IsEmpty() ? null : r;
		}
	}
}
