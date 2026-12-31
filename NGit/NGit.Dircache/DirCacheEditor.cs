/*
 * Copyright (C) 2008, 2009, Google Inc.
 * Copyright (C) 2008, 2020 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Dircache;

using Sharpen;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using JGitText = NGit.Internal.JGitText;
using Paths = NGit.Util.Paths;

/// <summary>
/// Updates a <see cref="DirCache"/> by supplying discrete
/// edit commands.
/// </summary>
/// <seealso cref="DirCacheBuilder"/>
/// <remarks>
/// An editor updates a DirCache by taking a list of
/// <see cref="DirCacheEditor.PathEdit"/> commands and
/// executing them against the entries of the destination cache to produce a new
/// cache. This edit style allows applications to insert a few commands and then
/// have the editor compute the proper entry indexes necessary to perform an
/// efficient in-order update of the index records. This can be easier to use
/// than <see cref="DirCacheBuilder"/>.
/// </remarks>
public class DirCacheEditor : BaseDirCacheEditor {
	[Sharpen.JavaName("EDIT_CMP")] private static readonly Comparator<DirCacheEditor.PathEdit> EditCmp = new ComparatorLambda<DirCacheEditor.PathEdit>((o1, o2) => {
		byte[] a = o1.path;
		byte[] b = o2.path;
		return global::NGit.Dircache.DirCache.Cmp(a, a.Length, b, b.Length);
	});

	private readonly List<DirCacheEditor.PathEdit> edits;

	private int editIdx;

	/// <summary>Construct a new editor.</summary>
	/// <param name="dc">the cache this editor will eventually update.</param>
	/// <param name="ecnt">
	/// estimated number of entries the editor will have upon
	///            completion. This sizes the initial entry table.
	/// </param>
	protected internal DirCacheEditor(global::NGit.Dircache.DirCache dc, int ecnt) : base(dc, ecnt) {
		edits = new ArrayList<DirCacheEditor.PathEdit>();
	}

	/// <summary>Append one edit command to the list of commands to be applied.</summary>
	/// <param name="edit">another edit command.</param>
	/// <remarks>
	/// Edit commands may be added in any order chosen by the application. They
	/// are automatically rearranged by the builder to provide the most efficient
	/// update possible.
	/// </remarks>
	public virtual void Add(DirCacheEditor.PathEdit edit) {
		edits.Add(edit);
	}

	public override bool Commit() {
		if (edits.IsEmpty()) {
			// No changes? Don't rewrite the index.
			//
			cache.Unlock();
			return true;
		}
		return base.Commit();
	}

	public override void Finish() {
		if (!edits.IsEmpty()) {
			ApplyEdits();
			Replace();
		}
	}

	private void ApplyEdits() {
		Collections.Sort<DirCacheEditor.PathEdit>(edits, EditCmp);
		editIdx = 0;
		int maxIdx = cache.EntryCount;
		int lastIdx = 0;
		while (editIdx < edits.Size()) {
			DirCacheEditor.PathEdit e = edits.Get(editIdx++);
			int eIdx = cache.FindEntry(lastIdx, e.path, e.path.Length);
			bool missing = eIdx < 0;
			if (eIdx < 0) {
				eIdx = -(eIdx + 1);
			}
			int cnt = JavaMath.Min(eIdx, maxIdx) - lastIdx;
			if (cnt > 0) {
				FastKeep(lastIdx, cnt);
			}
			if (e is DirCacheEditor.DeletePath) {
				lastIdx = missing ? eIdx : cache.NextEntry(eIdx);
				continue;
			}
			if (e is DirCacheEditor.DeleteTree) {
				lastIdx = cache.NextEntry(e.path, e.path.Length, eIdx);
				continue;
			}
			if (missing) {
				DirCacheEntry ent = new DirCacheEntry(e.path);
				e.Apply(ent);
				if (ent.RawMode == 0) {
					throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().fileModeNotSetForPath, ent.PathString));
				}
				lastIdx = e.replace ? DeleteOverlappingSubtree(ent, eIdx) : eIdx;
				FastAdd(ent);
			}
			else {
				lastIdx = cache.NextEntry(eIdx);
				if (lastIdx > eIdx + 1) {
					// Apply to all entries of the current path (different
					// stages). If any apply() resets the stage to STAGE_0, take
					// only that entry and omit all others.
					DirCacheEntry[] tmp = new DirCacheEntry[lastIdx - eIdx];
					int n = 0;
					for (int i = eIdx; i < lastIdx; i++) {
						DirCacheEntry ent = cache.GetEntry(i);
						e.Apply(ent);
						if (ent.Stage == DirCacheEntry.Stage0) {
							FastAdd(ent);
							n = 0;
							break;
						}
						tmp[n++] = ent;
					}
					for (int i = 0; i < n; i++) {
						FastAdd(tmp[i]);
					}
				}
				else {
					DirCacheEntry ent = cache.GetEntry(eIdx);
					e.Apply(ent);
					FastAdd(ent);
				}
			}
		}
		int cnt_1 = maxIdx - lastIdx;
		if (cnt_1 > 0) {
			FastKeep(lastIdx, cnt_1);
		}
	}

	private int DeleteOverlappingSubtree(DirCacheEntry ent, int eIdx) {
		byte[] entPath = ent.path;
		int entLen = entPath.Length;
		// Delete any file that was previously processed and overlaps
		// the parent directory for the new entry. Since the editor
		// always processes entries in path order, binary search back
		// for the overlap for each parent directory.
		for (int p = Pdir(entPath, entLen); p > 0; p = Pdir(entPath, p)) {
			int i = FindEntry(entPath, p);
			if (i >= 0) {
				// A file does overlap, delete the file from the array.
				// No other parents can have overlaps as the file should
				// have taken care of that itself.
				int n = --entryCnt - i;
				JavaSystem.Arraycopy(entries, i + 1, entries, i, n);
				break;
			}
			// If at least one other entry already exists in this parent
			// directory there is no need to continue searching up the tree.
			i = -(i + 1);
			if (i < entryCnt && InDir(entries[i], entPath, p)) {
				break;
			}
		}
		int maxEnt = cache.EntryCount;
		if (eIdx >= maxEnt) {
			return maxEnt;
		}
		DirCacheEntry next = cache.GetEntry(eIdx);
		if (Paths.Compare(next.path, 0, next.path.Length, 0, entPath, 0, entLen, FileMode.TypeTree) < 0) {
			// Next DirCacheEntry sorts before new entry as tree. Defer a
			// DeleteTree command to delete any entries if they exist. This
			// case only happens for A, A.c, A/c type of conflicts (rare).
			InsertEdit(new DirCacheEditor.DeleteTree(entPath));
			return eIdx;
		}
		// Next entry may be contained by the entry-as-tree, skip if so.
		while (eIdx < maxEnt && InDir(cache.GetEntry(eIdx), entPath, entLen)) {
			eIdx++;
		}
		return eIdx;
	}

	private int FindEntry(byte[] p, int pLen) {
		int low = 0;
		int high = entryCnt;
		while (low < high) {
			int mid = (low + high) >>> 1;
			int cmp = global::NGit.Dircache.DirCache.Cmp(p, pLen, entries[mid]);
			if (cmp < 0) {
				high = mid;
			}
			else if (cmp == 0) {
				while (mid > 0 && global::NGit.Dircache.DirCache.Cmp(p, pLen, entries[mid - 1]) == 0) {
					mid--;
				}
				return mid;
			}
			else {
				low = mid + 1;
			}
		}
		return -(low + 1);
	}

	private void InsertEdit(DirCacheEditor.DeleteTree d) {
		for (int i = editIdx; i < edits.Size(); i++) {
			int cmp = EditCmp.Compare(d, edits.Get(i));
			if (cmp < 0) {
				edits.Add(i, d);
				return;
			}
			else if (cmp == 0) {
				return;
			}
		}
		edits.Add(d);
	}

	private static bool InDir(DirCacheEntry e, byte[] path, int pLen) {
		return e.path.Length > pLen && e.path[pLen] == '/' && DirCacheTree.Peq(path, e.path, pLen);
	}

	private static int Pdir(byte[] path, int e) {
		for (e--; e > 0; e--) {
			if (path[e] == '/') {
				return e;
			}
		}
		return 0;
	}

	/// <summary>Any index record update.</summary>
	/// <remarks>
	/// Applications should subclass and provide their own implementation for the
	/// <see cref="DirCacheEditor.PathEdit.Apply"/> method. The editor will invoke apply once
	/// for each record in the index which matches the path name. If there are
	/// multiple records (for example in stages 1, 2 and 3), the edit instance
	/// will be called multiple times, once for each stage. If any of these calls
	/// resets the stage to 0, only this entry will be taken and entries for
	/// other stages are discarded.
	/// </remarks>
	public abstract class PathEdit {
		internal readonly byte[] path;

		internal bool replace = true;

		/// <summary>Create a new update command by path name.</summary>
		/// <param name="entryPath">path of the file within the repository.</param>
		public PathEdit(string entryPath) {
			path = Constants.Encode(entryPath);
		}

		internal PathEdit(byte[] path) {
			this.path = path;
		}

		/// <summary>Create a new update command for an existing entry instance.</summary>
		/// <param name="ent">
		/// entry instance to match path of. Only the path of this
		///            entry is actually considered during command evaluation.
		/// </param>
		public PathEdit(DirCacheEntry ent) {
			path = ent.path;
		}

		/// <summary>Configure if a file can replace a directory (or vice versa).</summary>
		/// <param name="ok">
		/// if true a file can replace a directory, or a directory can
		///            replace a file.
		/// </param>
		/// <returns><c>this</c></returns>
		/// <remarks>Default is <c>true</c> as this is usually the desired behavior.</remarks>
		public virtual DirCacheEditor.PathEdit SetReplace(bool ok) {
			replace = ok;
			return this;
		}

		/// <summary>Apply the update to a single cache entry matching the path.</summary>
		/// <param name="ent">
		/// the entry being processed. All fields are zeroed out if
		///            the path is a new path in the index.
		/// </param>
		/// <remarks>
		/// After apply is invoked the entry is added to the output table, and
		/// will be included in the new index.
		/// </remarks>
		public abstract void Apply(DirCacheEntry ent);

		public override string ToString() {
			string p = DirCacheEntry.ToString(path);
			return this.GetType().GetSimpleName() + '[' + p + ']';
		}
	}

	/// <summary>Deletes a single file entry from the index.</summary>
	/// <seealso cref="DirCacheEditor.DeleteTree"/>
	/// <remarks>
	/// This deletion command removes only a single file at the given location,
	/// but removes multiple stages (if present) for that path. To remove a
	/// complete subtree use <see cref="DirCacheEditor.DeleteTree"/> instead.
	/// </remarks>
	public sealed class DeletePath : DirCacheEditor.PathEdit {
		/// <summary>Create a new deletion command by path name.</summary>
		/// <param name="entryPath">path of the file within the repository.</param>
		public DeletePath(string entryPath) : base(entryPath) {
		}

		/// <summary>Create a new deletion command for an existing entry instance.</summary>
		/// <param name="ent">
		/// entry instance to remove. Only the path of this entry is
		///            actually considered during command evaluation.
		/// </param>
		public DeletePath(DirCacheEntry ent) : base(ent) {
		}

		public override void Apply(DirCacheEntry ent) {
			throw new System.NotSupportedException(JGitText.Get().noApplyInDelete);
		}
	}

	/// <summary>Recursively deletes all paths under a subtree.</summary>
	/// <seealso cref="DirCacheEditor.DeletePath"/>
	/// <remarks>
	/// <para>
	/// This deletion command is more generic than <see cref="DirCacheEditor.DeletePath"/> as it can
	/// remove all records which appear recursively under the same subtree.
	/// Multiple stages are removed (if present) for any deleted entry.
	/// </para><para>
	/// This command will not remove a single file entry. To remove a single file
	/// use <see cref="DirCacheEditor.DeletePath"/>.</para>
	/// </remarks>
	public sealed class DeleteTree : DirCacheEditor.PathEdit {
		/// <summary>Create a new tree deletion command by path name.</summary>
		/// <param name="entryPath">
		/// path of the subtree within the repository. If the path
		///            does not end with "/" a "/" is implicitly added to ensure
		///            only the subtree's contents are matched by the command.
		///            The special case "" (not "/"!) deletes all entries.
		/// </param>
		public DeleteTree(string entryPath) : base(entryPath.IsEmpty() || entryPath[entryPath.Length - 1] == '/' ? entryPath : entryPath + '/') {
		}

		internal DeleteTree(byte[] path) : base(AppendSlash(path)) {
		}

		internal static byte[] AppendSlash(byte[] path) {
			int n = path.Length;
			if (n > 0 && path[n - 1] != '/') {
				byte[] r = new byte[n + 1];
				JavaSystem.Arraycopy(path, 0, r, 0, n);
				r[n] = unchecked((byte)('/'));
				return r;
			}
			return path;
		}

		public override void Apply(DirCacheEntry ent) {
			throw new System.NotSupportedException(JGitText.Get().noApplyInDelete);
		}
	}
}
