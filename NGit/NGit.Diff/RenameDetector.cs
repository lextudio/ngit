/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using CanceledException = NGit.Api.Errors.CanceledException;
using FileMode = NGit.FileMode;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using Repository = NGit.Repository;

/// <summary>Detect and resolve object renames.</summary>
public class RenameDetector {
	[Sharpen.JavaName("EXACT_RENAME_SCORE")] private const int ExactRenameScore = 100;

	internal sealed class Comparator_1 : Comparator<DiffEntry> {
		internal Comparator_1() {
		}

		public int Compare(DiffEntry a, DiffEntry b) {
			int cmp = NameOf(a).CompareToOrdinal(NameOf(b));
			if (cmp == 0) {
				cmp = SortOf(a.GetChangeType()) - SortOf(b.GetChangeType());
			}
			return cmp;
		}

		internal string NameOf(DiffEntry ent) {
			// Sort by the new name, unless the change is a delete. On
			// deletes the new name is /dev/null, so we sort instead by
			// the old name.
			//
			if (ent.changeType == DiffEntry.ChangeType.Delete) {
				return ent.oldPath;
			}
			return ent.newPath;
		}

		internal int SortOf(DiffEntry.ChangeType changeType) {
			// Sort deletes before adds so that a major type change for
			// a file path (such as symlink to regular file) will first
			// remove the path, then add it back with the new type.
			//
			switch (changeType.Ordinal()) {
			case 2 /* DELETE */:
				return 1;
			case 0 /* ADD */:
				return 2;
			default:
				return 10;
			}
		}
	}

	[Sharpen.JavaName("DIFF_COMPARATOR")] private static readonly Comparator<DiffEntry> DiffComparator = new Comparator_1();

	private List<DiffEntry> entries;

	private List<DiffEntry> deleted;

	private List<DiffEntry> added;

	private bool done;

	private readonly ObjectReader objectReader;

	/// <summary>Similarity score required to pair an add/delete as a rename.</summary>
	private int renameScore = 60;

	/// <summary>
	/// Similarity score required to keep modified file pairs together. Any
	/// modified file pairs with a similarity score below this will be broken
	/// apart.
	/// </summary>
	private int breakScore = -1;

	/// <summary>Limit in the number of files to consider for renames.</summary>
	private int renameLimit;

	/// <summary>
	/// File size threshold (in bytes) for detecting renames. Files larger
	/// than this size will not be processed for renames.
	/// </summary>
	private int bigFileThreshold = PackConfig.DefaultBigFileThreshold;

	/// <summary>
	/// Skip detecting content renames for binary files. Content renames are
	/// those that are not exact, that is with a slight content modification
	/// between the two files.
	/// </summary>
	private bool skipContentRenamesForBinaryFiles = false;

	/// <summary>Set if the number of adds or deletes was over the limit.</summary>
	private bool overRenameLimit;

	/// <summary>Create a new rename detector for the given repository</summary>
	/// <param name="repo">the repository to use for rename detection</param>
	public RenameDetector(Repository repo) : this(repo.NewObjectReader(), repo.GetConfig().Get<DiffConfig>(DiffConfig.Key)) {
	}

	/// <summary>Create a new rename detector with a specified reader and diff config.</summary>
	/// <param name="reader">reader to obtain objects from the repository with.</param>
	/// <param name="cfg">diff config specifying rename detection options.</param>
	public RenameDetector(ObjectReader reader, DiffConfig cfg) {
		objectReader = reader.NewReader();
		renameLimit = cfg.RenameLimit;
		Reset();
	}

	/// <summary>Get rename score</summary>
	/// <value>
	/// minimum score required to pair an add/delete as a rename. The
	///         score ranges are within the bounds of (0, 100).
	/// </value>
	public virtual int RenameScore {
		get {
			return renameScore;
		}
		set {
			if (value < 0 || value > 100) {
				throw new System.ArgumentException(JGitText.Get().similarityScoreMustBeWithinBounds);
			}
			renameScore = value;
		}
	}

	/// <summary>Get break score</summary>
	/// <value>
	/// the similarity score required to keep modified file pairs
	///         together. Any modify pairs that score below this will be broken
	///         apart into separate add/deletes. Values less than or equal to
	///         zero indicate that no modifies will be broken apart. Values over
	///         100 cause all modify pairs to be broken.
	/// </value>
	public virtual int BreakScore {
		get {
			return breakScore;
		}
		set {
			this.breakScore = value;
		}
	}

	/// <summary>Get rename limit</summary>
	/// <value>limit on number of paths to perform inexact rename detection</value>
	public virtual int RenameLimit {
		get {
			return renameLimit;
		}
		set {
			renameLimit = value;
		}
	}

	/// <summary>
	/// Get file size threshold for detecting renames. Files larger
	/// than this size will not be processed for rename detection.
	/// </summary>
	/// <value>threshold in bytes of the file size.</value>
	public virtual int BigFileThreshold {
		get {
			return bigFileThreshold;
		}
		set {
			this.bigFileThreshold = value;
		}
	}

	/// <summary>Get skipping detecting content renames for binary files.</summary>
	/// <value>true if content renames should be skipped for binary files, false otherwise.</value>
	public virtual bool SkipContentRenamesForBinaryFiles {
		get {
			return skipContentRenamesForBinaryFiles;
		}
		set {
			this.skipContentRenamesForBinaryFiles = value;
		}
	}

	/// <summary>Check if the detector is over the rename limit.</summary>
	/// <returns>
	/// true if the detector has more file additions or removals than the
	///         rename limit is currently set to. In such configurations the
	///         detector will skip expensive computation.
	/// </returns>
	/// <remarks>
	/// This method can be invoked either before or after <c>getEntries</c> has
	/// been used to perform rename detection.
	/// </remarks>
	public virtual bool IsOverRenameLimit() {
		if (done) {
			return overRenameLimit;
		}
		int cnt = JavaMath.Max(added.Size(), deleted.Size());
		return RenameLimit != 0 && RenameLimit < cnt;
	}

	/// <summary>Add entries to be considered for rename detection.</summary>
	/// <param name="entriesToAdd">one or more entries to add.</param>
	/// <exception cref="System.InvalidOperationException">if <c>getEntries</c> was already invoked.</exception>
	public virtual void AddAll(Collection<DiffEntry> entriesToAdd) {
		if (done) {
			throw new System.InvalidOperationException(JGitText.Get().renamesAlreadyFound);
		}
		foreach (DiffEntry entry in entriesToAdd) {
			switch (entry.GetChangeType().Ordinal()) {
			case 0 /* ADD */:
				added.Add(entry);
				break;
			case 2 /* DELETE */:
				deleted.Add(entry);
				break;
			case 1 /* MODIFY */:
				if (SameType(entry.OldMode, entry.NewMode)) {
					entries.Add(entry);
				}
				else {
					List<DiffEntry> tmp = DiffEntry.BreakModify(entry);
					deleted.Add(tmp.Get(0));
					added.Add(tmp.Get(1));
				}
				break;
			case 4 /* COPY */:
			case 3 /* RENAME */:
			default:
				entries.Add(entry);
				break;
			}
		}
	}

	/// <summary>Add an entry to be considered for rename detection.</summary>
	/// <param name="entry">to add.</param>
	/// <exception cref="System.InvalidOperationException">if <c>getEntries</c> was already invoked.</exception>
	public virtual void Add(DiffEntry entry) {
		AddAll(Collections.SingletonList<DiffEntry>(entry));
	}

	/// <summary>Detect renames in the current file set.</summary>
	/// <returns>
	/// an unmodifiable list of <see cref="DiffEntry"/>s
	///         representing all files that have been changed.
	/// </returns>
	/// <exception cref="System.IO.IOException">file contents cannot be read from the repository.</exception>
	/// <remarks>This convenience function runs without a progress monitor.</remarks>
	public virtual List<DiffEntry> Compute() {
		try {
			return Compute(NullProgressMonitor.Instance);
		}
		catch (CanceledException e) {
			// Won't happen with a NullProgressMonitor
			return Collections.EmptyList<DiffEntry>();
		}
	}

	/// <summary>Detect renames in the current file set.</summary>
	/// <param name="pm">report progress during the detection phases.</param>
	/// <returns>
	/// an unmodifiable list of <see cref="DiffEntry"/>s
	///         representing all files that have been changed.
	/// </returns>
	/// <exception cref="System.IO.IOException">file contents cannot be read from the repository.</exception>
	/// <exception cref="CanceledException">if rename detection was cancelled</exception>
	public virtual List<DiffEntry> Compute(IProgressMonitor pm) {
		if (!done) {
			try {
				return Compute(objectReader, pm);
			}
			finally {
				objectReader.Close();
			}
		}
		return Collections.UnmodifiableList<DiffEntry>(entries);
	}

	/// <summary>Detect renames in the current file set.</summary>
	/// <param name="reader">reader to obtain objects from the repository with.</param>
	/// <param name="pm">report progress during the detection phases.</param>
	/// <returns>
	/// an unmodifiable list of <see cref="DiffEntry"/>s
	///         representing all files that have been changed.
	/// </returns>
	/// <exception cref="System.IO.IOException">file contents cannot be read from the repository.</exception>
	/// <exception cref="CanceledException">if rename detection was cancelled</exception>
	public virtual List<DiffEntry> Compute(ObjectReader reader, IProgressMonitor pm) {
		ContentSource cs = ContentSource.Create(reader);
		return Compute(new ContentSource.Pair(cs, cs), pm);
	}

	/// <summary>Detect renames in the current file set.</summary>
	/// <param name="reader">reader to obtain objects from the repository with.</param>
	/// <param name="pm">report progress during the detection phases.</param>
	/// <returns>
	/// an unmodifiable list of <see cref="DiffEntry"/>s
	///         representing all files that have been changed.
	/// </returns>
	/// <exception cref="System.IO.IOException">file contents cannot be read from the repository.</exception>
	/// <exception cref="CanceledException">if rename detection was cancelled</exception>
	public virtual List<DiffEntry> Compute(ContentSource.Pair reader, IProgressMonitor pm) {
		if (!done) {
			done = true;
			if (pm == null) {
				pm = NullProgressMonitor.Instance;
			}
			if (0 < breakScore) {
				BreakModifies(reader, pm);
			}
			if (!added.IsEmpty() && !deleted.IsEmpty()) {
				FindExactRenames(pm);
			}
			if (!added.IsEmpty() && !deleted.IsEmpty()) {
				FindContentRenames(reader, pm);
			}
			if (0 < breakScore && !added.IsEmpty() && !deleted.IsEmpty()) {
				RejoinModifies(pm);
			}
			entries.AddAll(added);
			added = null;
			entries.AddAll(deleted);
			deleted = null;
			Collections.Sort<DiffEntry>(entries, DiffComparator);
		}
		return Collections.UnmodifiableList<DiffEntry>(entries);
	}

	/// <summary>Reset this rename detector for another rename detection pass.</summary>
	public virtual void Reset() {
		entries = new ArrayList<DiffEntry>();
		deleted = new ArrayList<DiffEntry>();
		added = new ArrayList<DiffEntry>();
		done = false;
	}

	private void AdvanceOrCancel(IProgressMonitor pm) {
		if (pm.IsCancelled) {
			throw new CanceledException(JGitText.Get().renameCancelled);
		}
		pm.Update(1);
	}

	private void BreakModifies(ContentSource.Pair reader, IProgressMonitor pm) {
		ArrayList<DiffEntry> newEntries = new ArrayList<DiffEntry>(entries.Size());
		pm.BeginTask(JGitText.Get().renamesBreakingModifies, entries.Size());
		for (int i = 0; i < entries.Size(); i++) {
			DiffEntry e = entries.Get(i);
			if (e.GetChangeType() == DiffEntry.ChangeType.Modify) {
				int score = CalculateModifyScore(reader, e);
				if (score < breakScore) {
					List<DiffEntry> tmp = DiffEntry.BreakModify(e);
					DiffEntry del = tmp.Get(0);
					del.score = score;
					deleted.Add(del);
					added.Add(tmp.Get(1));
				}
				else {
					newEntries.Add(e);
				}
			}
			else {
				newEntries.Add(e);
			}
			AdvanceOrCancel(pm);
		}
		entries = newEntries;
	}

	private void RejoinModifies(IProgressMonitor pm) {
		HashMap<string, DiffEntry> nameMap = new HashMap<string, DiffEntry>();
		ArrayList<DiffEntry> newAdded = new ArrayList<DiffEntry>(added.Size());
		pm.BeginTask(JGitText.Get().renamesRejoiningModifies, added.Size() + deleted.Size());
		foreach (DiffEntry src in deleted) {
			nameMap.Put(src.oldPath, src);
			AdvanceOrCancel(pm);
		}
		foreach (DiffEntry dst in added) {
			DiffEntry src = nameMap.Remove(dst.newPath);
			if (src != null) {
				if (SameType(src.oldMode, dst.newMode)) {
					entries.Add(DiffEntry.Pair(DiffEntry.ChangeType.Modify, src, dst, src.score));
				}
				else {
					nameMap.Put(src.oldPath, src);
					newAdded.Add(dst);
				}
			}
			else {
				newAdded.Add(dst);
			}
			AdvanceOrCancel(pm);
		}
		added = newAdded;
		deleted = new ArrayList<DiffEntry>(nameMap.Values());
	}

	private int CalculateModifyScore(ContentSource.Pair reader, DiffEntry d) {
		try {
			SimilarityIndex src = new SimilarityIndex();
			src.Hash(reader.Open(DiffEntry.Side.Old, d));
			src.Sort();
			SimilarityIndex dst = new SimilarityIndex();
			dst.Hash(reader.Open(DiffEntry.Side.New, d));
			dst.Sort();
			return src.Score(dst, 100);
		}
		catch (SimilarityIndex.TableFullException tableFull) {
			// If either table overflowed while being constructed, don't allow
			// the pair to be broken. Returning 1 higher than breakScore will
			// ensure its not similar, but not quite dissimilar enough to break.
			//
			overRenameLimit = true;
			return breakScore + 1;
		}
	}

	private void FindContentRenames(ContentSource.Pair reader, IProgressMonitor pm) {
		int cnt = JavaMath.Max(added.Size(), deleted.Size());
		if (RenameLimit == 0 || cnt <= RenameLimit) {
			SimilarityRenameDetector d;
			d = new SimilarityRenameDetector(reader, deleted, added);
			d.SetRenameScore(RenameScore);
			d.SetBigFileThreshold(BigFileThreshold);
			d.SetSkipBinaryFiles(SkipContentRenamesForBinaryFiles);
			d.Compute(pm);
			overRenameLimit |= d.IsTableOverflow;
			deleted = d.LeftOverSources;
			added = d.LeftOverDestinations;
			entries.AddAll(d.Matches);
		}
		else {
			overRenameLimit = true;
		}
	}

	private void FindExactRenames(IProgressMonitor pm) {
		pm.BeginTask(JGitText.Get().renamesFindingExact, added.Size() + added.Size() + deleted.Size() + added.Size() * deleted.Size());
		HashMap<AbbreviatedObjectId, object> deletedMap = PopulateMap(deleted, pm);
		HashMap<AbbreviatedObjectId, object> addedMap = PopulateMap(added, pm);
		ArrayList<DiffEntry> uniqueAdds = new ArrayList<DiffEntry>(added.Size());
		ArrayList<List<DiffEntry>> nonUniqueAdds = new ArrayList<List<DiffEntry>>();
		foreach (object o in addedMap.Values()) {
			if (o is DiffEntry) {
				uniqueAdds.Add((DiffEntry)o);
			}
			else {
				nonUniqueAdds.Add((List<DiffEntry>)(object)o);
			}
		}
		ArrayList<DiffEntry> left = new ArrayList<DiffEntry>(added.Size());
		foreach (DiffEntry a in uniqueAdds) {
			object del = deletedMap.Get(a.newId);
			if (del is DiffEntry) {
				// We have one add to one delete: pair them if they are the same
				// type
				DiffEntry e = (DiffEntry)del;
				if (SameType(e.oldMode, a.newMode)) {
					e.changeType = DiffEntry.ChangeType.Rename;
					entries.Add(ExactRename(e, a));
				}
				else {
					left.Add(a);
				}
			}
			else if (del != null) {
				// We have one add to many deletes: find the delete with the
				// same type and closest name to the add, then pair them
				List<DiffEntry> list = (List<DiffEntry>)(object)del;
				DiffEntry best = BestPathMatch(a, list);
				if (best != null) {
					best.changeType = DiffEntry.ChangeType.Rename;
					entries.Add(ExactRename(best, a));
				}
				else {
					left.Add(a);
				}
			}
			else {
				left.Add(a);
			}
			AdvanceOrCancel(pm);
		}
		foreach (List<DiffEntry> adds in nonUniqueAdds) {
			object o = deletedMap.Get(adds.Get(0).newId);
			if (o is DiffEntry) {
				// We have many adds to one delete: find the add with the same
				// type and closest name to the delete, then pair them. Mark the
				// rest as copies of the delete.
				DiffEntry d = (DiffEntry)o;
				DiffEntry best = BestPathMatch(d, adds);
				if (best != null) {
					d.changeType = DiffEntry.ChangeType.Rename;
					entries.Add(ExactRename(d, best));
					foreach (DiffEntry a in adds) {
						if (a != best) {
							if (SameType(d.oldMode, a.newMode)) {
								entries.Add(ExactCopy(d, a));
							}
							else {
								left.Add(a);
							}
						}
					}
				}
				else {
					left.AddAll(adds);
				}
			}
			else if (o != null) {
				// We have many adds to many deletes: score all the adds against
				// all the deletes by path name, take the best matches, pair
				// them as renames, then call the rest copies
				List<DiffEntry> dels = (List<DiffEntry>)(object)o;
				long[] matrix = new long[dels.Size() * adds.Size()];
				int mNext = 0;
				for (int delIdx = 0; delIdx < dels.Size(); delIdx++) {
					string deletedName = dels.Get(delIdx).oldPath;
					for (int addIdx = 0; addIdx < adds.Size(); addIdx++) {
						string addedName = adds.Get(addIdx).newPath;
						int score = SimilarityRenameDetector.NameScore(addedName, deletedName);
						matrix[mNext] = SimilarityRenameDetector.Encode(score, delIdx, addIdx);
						mNext++;
						if (pm.IsCancelled) {
							throw new CanceledException(JGitText.Get().renameCancelled);
						}
					}
				}
				Arrays.Sort(matrix);
				for (--mNext; mNext >= 0; mNext--) {
					long ent = matrix[mNext];
					int delIdx = SimilarityRenameDetector.SrcFile(ent);
					int addIdx = SimilarityRenameDetector.DstFile(ent);
					DiffEntry d = dels.Get(delIdx);
					DiffEntry a = adds.Get(addIdx);
					if (a == null) {
						AdvanceOrCancel(pm);
						continue;
						// was already matched earlier
					}
					DiffEntry.ChangeType type;
					if (d.changeType == DiffEntry.ChangeType.Delete) {
						// First use of this source file. Tag it as a rename so we
						// later know it is already been used as a rename, other
						// matches (if any) will claim themselves as copies instead.
						//
						d.changeType = DiffEntry.ChangeType.Rename;
						type = DiffEntry.ChangeType.Rename;
					}
					else {
						type = DiffEntry.ChangeType.Copy;
					}
					entries.Add(DiffEntry.Pair(type, d, a, 100));
					adds.Set(addIdx, null);
					// Claim the destination was matched.
					AdvanceOrCancel(pm);
				}
			}
			else {
				left.AddAll(adds);
			}
			AdvanceOrCancel(pm);
		}
		added = left;
		deleted = new ArrayList<DiffEntry>(deletedMap.Size());
		foreach (object o in deletedMap.Values()) {
			if (o is DiffEntry) {
				DiffEntry e = (DiffEntry)o;
				if (e.changeType == DiffEntry.ChangeType.Delete) {
					deleted.Add(e);
				}
			}
			else {
				List<DiffEntry> list = (List<DiffEntry>)(object)o;
				foreach (DiffEntry e in list) {
					if (e.changeType == DiffEntry.ChangeType.Delete) {
						deleted.Add(e);
					}
				}
			}
		}
		pm.EndTask();
	}

	/// <summary>
	/// Find the best match by file path for a given DiffEntry from a list of
	/// DiffEntrys. The returned DiffEntry will be of the same type as
	/// &lt;src&gt;. If no DiffEntry can be found that has the same type, this
	/// method will return null.
	/// </summary>
	/// <param name="src">the DiffEntry to try to find a match for</param>
	/// <param name="list">a list of DiffEntrys to search through</param>
	/// <returns>
	/// the DiffEntry from &lt;list&gt; who's file path best matches
	///         &lt;src&gt;
	/// </returns>
	private static DiffEntry BestPathMatch(DiffEntry src, List<DiffEntry> list) {
		DiffEntry best = null;
		int score = -1;
		foreach (DiffEntry d in list) {
			if (SameType(Mode(d), Mode(src))) {
				int tmp = SimilarityRenameDetector.NameScore(Path(d), Path(src));
				if (tmp > score) {
					best = d;
					score = tmp;
				}
			}
		}
		return best;
	}

	private HashMap<AbbreviatedObjectId, object> PopulateMap(List<DiffEntry> diffEntries, IProgressMonitor pm) {
		HashMap<AbbreviatedObjectId, object> map = new HashMap<AbbreviatedObjectId, object>();
		foreach (DiffEntry de in diffEntries) {
			object old = map.Put(Id(de), de);
			if (old is DiffEntry) {
				ArrayList<DiffEntry> list = new ArrayList<DiffEntry>(2);
				list.Add((DiffEntry)old);
				list.Add(de);
				map.Put(Id(de), list);
			}
			else if (old != null) {
				// Must be a list of DiffEntries
				((List<DiffEntry>)(object)old).Add(de);
				map.Put(Id(de), old);
			}
			AdvanceOrCancel(pm);
		}
		return map;
	}

	private static string Path(DiffEntry de) {
		return de.changeType == DiffEntry.ChangeType.Delete ? de.oldPath : de.newPath;
	}

	private static FileMode Mode(DiffEntry de) {
		return de.changeType == DiffEntry.ChangeType.Delete ? de.oldMode : de.newMode;
	}

	private static AbbreviatedObjectId Id(DiffEntry de) {
		return de.changeType == DiffEntry.ChangeType.Delete ? de.oldId : de.newId;
	}

	internal static bool SameType(FileMode a, FileMode b) {
		// Files have to be of the same type in order to rename them.
		// We would never want to rename a file to a gitlink, or a
		// symlink to a file.
		//
		int aType = a.Bits & FileMode.TypeMask;
		int bType = b.Bits & FileMode.TypeMask;
		return aType == bType;
	}

	private static DiffEntry ExactRename(DiffEntry src, DiffEntry dst) {
		return DiffEntry.Pair(DiffEntry.ChangeType.Rename, src, dst, ExactRenameScore);
	}

	private static DiffEntry ExactCopy(DiffEntry src, DiffEntry dst) {
		return DiffEntry.Pair(DiffEntry.ChangeType.Copy, src, dst, ExactRenameScore);
	}
}
