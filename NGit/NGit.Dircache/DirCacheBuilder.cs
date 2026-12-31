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
using AnyObjectId = NGit.AnyObjectId;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using FileMode = NGit.FileMode;
using JGitText = NGit.Internal.JGitText;
using ObjectReader = NGit.ObjectReader;

/// <summary>
/// Updates a <see cref="DirCache"/> by adding individual
/// <see cref="DirCacheEntry"/>s.
/// </summary>
/// <seealso cref="DirCacheEditor"/>
/// <remarks>
/// <para>
/// A builder always starts from a clean slate and appends in every single
/// <c>DirCacheEntry</c> which the final updated index must have to reflect
/// its new content.
/// </para><para>
/// For maximum performance applications should add entries in path name order.
/// Adding entries out of order is permitted, however a final sorting pass will
/// be implicitly performed during <see cref="DirCacheBuilder.Finish"/> to correct any out-of-order
/// entries. Duplicate detection is also delayed until the sorting is complete.</para>
/// </remarks>
public class DirCacheBuilder : BaseDirCacheEditor {
	private bool sorted;

	/// <summary>Construct a new builder.</summary>
	/// <param name="dc">the cache this builder will eventually update.</param>
	/// <param name="ecnt">
	/// estimated number of entries the builder will have upon
	///            completion. This sizes the initial entry table.
	/// </param>
	protected internal DirCacheBuilder(global::NGit.Dircache.DirCache dc, int ecnt) : base(dc, ecnt) {
	}

	/// <summary>Append one entry into the resulting entry list.</summary>
	/// <param name="newEntry">the new entry to add.</param>
	/// <exception cref="System.ArgumentException">If the FileMode of the entry was not set by the caller.</exception>
	/// <remarks>
	/// <para>
	/// The entry is placed at the end of the entry list. If the entry causes the
	/// list to now be incorrectly sorted a final sorting phase will be
	/// automatically enabled within <see cref="DirCacheBuilder.Finish"/>.
	/// </para><para>
	/// The internal entry table is automatically expanded if there is
	/// insufficient space for the new addition.</para>
	/// </remarks>
	public virtual void Add(DirCacheEntry newEntry) {
		if (newEntry.RawMode == 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().fileModeNotSetForPath, newEntry.PathString));
		}
		BeforeAdd(newEntry);
		FastAdd(newEntry);
	}

	/// <summary>Add a range of existing entries from the destination cache.</summary>
	/// <param name="pos">first entry to copy from the destination cache.</param>
	/// <param name="cnt">number of entries to copy.</param>
	/// <remarks>
	/// <para>
	/// The entries are placed at the end of the entry list. If any of the
	/// entries causes the list to now be incorrectly sorted a final sorting
	/// phase will be automatically enabled within <see cref="DirCacheBuilder.Finish"/>.
	/// </para><para>
	/// This method copies from the destination cache, which has not yet been
	/// updated with this editor's new table. So all offsets into the destination
	/// cache are not affected by any updates that may be currently taking place
	/// in this editor.
	/// </para><para>
	/// The internal entry table is automatically expanded if there is
	/// insufficient space for the new additions.</para>
	/// </remarks>
	public virtual void Keep(int pos, int cnt) {
		BeforeAdd(cache.GetEntry(pos));
		FastKeep(pos, cnt);
	}

	/// <summary>Recursively add an entire tree into this builder.</summary>
	/// <param name="pathPrefix">
	/// UTF-8 encoded prefix to mount the tree's entries at. If the
	///            path does not end with '/' one will be automatically inserted
	///            as necessary.
	/// </param>
	/// <param name="stage">stage of the entries when adding them.</param>
	/// <param name="reader">
	/// reader the tree(s) will be read from during recursive
	///            traversal. This must be the same repository that the resulting
	///            DirCache would be written out to (or used in) otherwise the
	///            caller is simply asking for deferred MissingObjectExceptions.
	///            Caller is responsible for releasing this reader when done.
	/// </param>
	/// <param name="tree">
	/// the tree to recursively add. This tree's contents will appear
	///            under <c>pathPrefix</c>. The ObjectId must be that of a
	///            tree; the caller is responsible for dereferencing a tag or
	///            commit (if necessary).
	/// </param>
	/// <exception cref="System.IO.IOException">a tree cannot be read to iterate through its entries.</exception>
	/// <remarks>
	/// <para>
	/// If pathPrefix is "a/b" and the tree contains file "c" then the resulting
	/// DirCacheEntry will have the path "a/b/c".
	/// </para><para>
	/// All entries are inserted at stage 0, therefore assuming that the
	/// application will not insert any other paths with the same pathPrefix.</para>
	/// </remarks>
	public virtual void AddTree(byte[] pathPrefix, int stage, ObjectReader reader, AnyObjectId tree) {
		CanonicalTreeParser p = CreateTreeParser(pathPrefix, reader, tree);
		while (!p.Eof()) {
			if (IsTree(p)) {
				p = EnterTree(p, reader);
				continue;
			}
			DirCacheEntry first = ToEntry(stage, p);
			BeforeAdd(first);
			FastAdd(first);
			p = p.Next();
			break;
		}
		// Rest of tree entries are correctly sorted; use fastAdd().
		while (!p.Eof()) {
			if (IsTree(p)) {
				p = EnterTree(p, reader);
			}
			else {
				FastAdd(ToEntry(stage, p));
				p = p.Next();
			}
		}
	}

	private static CanonicalTreeParser CreateTreeParser(byte[] pathPrefix, ObjectReader reader, AnyObjectId tree) {
		return new CanonicalTreeParser(pathPrefix, reader, tree);
	}

	private static bool IsTree(CanonicalTreeParser p) {
		return (p.EntryRawMode & FileMode.TYPE_MASK) == FileMode.TYPE_TREE;
	}

	private static CanonicalTreeParser EnterTree(CanonicalTreeParser p, ObjectReader reader) {
		p = p.CreateSubtreeIterator(reader);
		return p.Eof() ? p.Next() : p;
	}

	private static DirCacheEntry ToEntry(int stage, CanonicalTreeParser i) {
		byte[] buf = i.EntryPathBuffer;
		int len = i.EntryPathLength;
		byte[] path = new byte[len];
		JavaSystem.Arraycopy(buf, 0, path, 0, len);
		DirCacheEntry e = new DirCacheEntry(path, stage);
		e.SetFileMode(i.EntryRawMode);
		e.SetObjectIdFromRaw(i.IdBuffer(), i.IdOffset());
		return e;
	}

	public override void Finish() {
		if (!sorted) {
			Resort();
		}
		Replace();
	}

	private void BeforeAdd(DirCacheEntry newEntry) {
		if (sorted && entryCnt > 0) {
			DirCacheEntry lastEntry = entries[entryCnt - 1];
			int cr = global::NGit.Dircache.DirCache.Cmp(lastEntry, newEntry);
			if (cr > 0) {
				// The new entry sorts before the old entry; we are
				// no longer sorted correctly. We'll need to redo
				// the sorting before we can close out the build.
				//
				sorted = false;
			}
			else if (cr == 0) {
				// Same file path; we can only insert this if the
				// stages won't be violated.
				//
				int peStage = lastEntry.Stage;
				int dceStage = newEntry.Stage;
				if (peStage == dceStage) {
					throw Bad(newEntry, JGitText.Get().duplicateStagesNotAllowed);
				}
				if (peStage == 0 || dceStage == 0) {
					throw Bad(newEntry, JGitText.Get().mixedStagesNotAllowed);
				}
				if (peStage > dceStage) {
					sorted = false;
				}
			}
		}
	}

	private void Resort() {
		Arrays.Sort<DirCacheEntry>(entries, 0, entryCnt, global::NGit.Dircache.DirCache.ENT_CMP);
		for (int entryIdx = 1; entryIdx < entryCnt; entryIdx++) {
			DirCacheEntry pe = entries[entryIdx - 1];
			DirCacheEntry ce = entries[entryIdx];
			int cr = global::NGit.Dircache.DirCache.Cmp(pe, ce);
			if (cr == 0) {
				// Same file path; we can only allow this if the stages
				// are 1-3 and no 0 exists.
				//
				int peStage = pe.Stage;
				int ceStage = ce.Stage;
				if (peStage == ceStage) {
					throw Bad(ce, JGitText.Get().duplicateStagesNotAllowed);
				}
				if (peStage == 0 || ceStage == 0) {
					throw Bad(ce, JGitText.Get().mixedStagesNotAllowed);
				}
			}
		}
		sorted = true;
	}

	private static System.InvalidOperationException Bad(DirCacheEntry a, string msg) {
		return new System.InvalidOperationException(Strings.Format("%s: %d %s", msg, Integer.ValueOf(a.Stage), a.PathString));
	}
}
