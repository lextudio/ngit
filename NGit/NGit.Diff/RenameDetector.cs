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
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;

/*
 * Detect and resolve object renames.
 */
public class RenameDetector {
	private const int EXACT_RENAME_SCORE = 100;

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
			if (ent.changeType == DiffEntry.ChangeType.DELETE) {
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

	private static readonly Comparator<DiffEntry> DIFF_COMPARATOR = new Comparator_1();

	private List<DiffEntry> entries;

	private List<DiffEntry> deleted;

	private List<DiffEntry> added;

	private bool done;

	private readonly ObjectReader objectReader;

	/* Similarity score required to pair an add/delete as a rename. */
	private int renameScore = 60;

	/*
	 * Similarity score required to keep modified file pairs together. Any
	 * modified file pairs with a similarity score below this will be broken
	 * apart.
	 */
	private int breakScore = -1;

	/* Limit in the number of files to consider for renames. */
	private int renameLimit;

	/*
	 * File size threshold (in bytes) for detecting renames. Files larger
	 * than this size will not be processed for renames.
	 */
	private int bigFileThreshold = PackConfig.DEFAULT_BIG_FILE_THRESHOLD;

	/*
	 * Skip detecting content renames for binary files. Content renames are
	 * those that are not exact, that is with a slight content modification
	 * between the two files.
	 */
	private bool skipContentRenamesForBinaryFiles = false;

	/* Set if the number of adds or deletes was over the limit. */
	private bool overRenameLimit;

	/*
	 * Create a new rename detector for the given repository
	 *
	 * @param repo
	 *            the repository to use for rename detection
	 */
	public RenameDetector(Repository repo) : this(repo.NewObjectReader(), repo.GetConfig().Get<DiffConfig>(DiffConfig.KEY)) {
	}

	/*
	 * Create a new rename detector with a specified reader and diff config.
	 *
	 * @param reader
	 *            reader to obtain objects from the repository with.
	 * @param cfg
	 *            diff config specifying rename detection options.
	 * @since 3.0
	 */
	public RenameDetector(ObjectReader reader, DiffConfig cfg) {
		objectReader = reader.NewReader();
		renameLimit = cfg.GetRenameLimit();
		Reset();
	}

	/*
	 * Get rename score
	 *
	 * @return minimum score required to pair an add/delete as a rename. The
	 *         score ranges are within the bounds of (0, 100).
	 */
	public virtual int GetRenameScore() {
		return renameScore;
	}

	/*
	 * Set the minimum score required to pair an add/delete as a rename.
	 * <p>
	 * When comparing two files together their score must be greater than or
	 * equal to the rename score for them to be considered a rename match. The
	 * score is computed based on content similarity, so a score of 60 implies
	 * that approximately 60% of the bytes in the files are identical.
	 *
	 * @param score
	 *            new rename score, must be within [0, 100].
	 * @throws java.lang.IllegalArgumentException
	 *             the score was not within [0, 100].
	 */
	public virtual void SetRenameScore(int score) {
		if (score < 0 || score > 100) {
			throw new System.ArgumentException(JGitText.Get().similarityScoreMustBeWithinBounds);
		}
		renameScore = score;
	}

	/*
	 * Get break score
	 *
	 * @return the similarity score required to keep modified file pairs
	 *         together. Any modify pairs that score below this will be broken
	 *         apart into separate add/deletes. Values less than or equal to
	 *         zero indicate that no modifies will be broken apart. Values over
	 *         100 cause all modify pairs to be broken.
	 */
	public virtual int GetBreakScore() {
		return breakScore;
	}

	/*
	 * Set break score
	 *
	 * @param breakScore
	 *            the similarity score required to keep modified file pairs
	 *            together. Any modify pairs that score below this will be
	 *            broken apart into separate add/deletes. Values less than or
	 *            equal to zero indicate that no modifies will be broken apart.
	 *            Values over 100 cause all modify pairs to be broken.
	 */
	public virtual void SetBreakScore(int breakScore) {
		this.breakScore = breakScore;
	}

	/*
	 * Get rename limit
	 *
	 * @return limit on number of paths to perform inexact rename detection
	 */
	public virtual int GetRenameLimit() {
		return renameLimit;
	}

	/*
	 * Set the limit on the number of files to perform inexact rename detection.
	 * <p>
	 * The rename detector has to build a square matrix of the rename limit on
	 * each side, then perform that many file compares to determine similarity.
	 * If 1000 files are added, and 1000 files are deleted, a 1000*1000 matrix
	 * must be allocated, and 1,000,000 file compares may need to be performed.
	 *
	 * @param limit
	 *            new file limit. 0 means no limit; a negative number means no
	 *            inexact rename detection will be performed, only exact rename
	 *            detection.
	 */
	public virtual void SetRenameLimit(int limit) {
		renameLimit = limit;
	}

	/*
	 * Get file size threshold for detecting renames. Files larger
	 * than this size will not be processed for rename detection.
	 *
	 * @return threshold in bytes of the file size.
	 * @since 5.12
	 */
	public virtual int GetBigFileThreshold() {
		return bigFileThreshold;
	}

	/*
	 * Set the file size threshold for detecting renames. Files larger than this
	 * threshold will be skipped during rename detection computation.
	 *
	 * @param threshold file size threshold in bytes.
	 * @since 5.12
	 */
	public virtual void SetBigFileThreshold(int threshold) {
		this.bigFileThreshold = threshold;
	}

	/*
	 * Get skipping detecting content renames for binary files.
	 *
	 * @return true if content renames should be skipped for binary files, false otherwise.
	 * @since 5.12
	 */
	public virtual bool GetSkipContentRenamesForBinaryFiles() {
		return skipContentRenamesForBinaryFiles;
	}

	/*
	 * Sets skipping detecting content renames for binary files.
	 *
	 * @param value true if content renames should be skipped for binary files, false otherwise.
	 * @since 5.12
	 */
	public virtual void SetSkipContentRenamesForBinaryFiles(bool value) {
		this.skipContentRenamesForBinaryFiles = value;
	}

	/*
	 * Check if the detector is over the rename limit.
	 * <p>
	 * This method can be invoked either before or after {@code getEntries} has
	 * been used to perform rename detection.
	 *
	 * @return true if the detector has more file additions or removals than the
	 *         rename limit is currently set to. In such configurations the
	 *         detector will skip expensive computation.
	 */
	public virtual bool IsOverRenameLimit() {
		if (done) {
			return overRenameLimit;
		}
		int cnt = JavaMath.Max(added.Size(), deleted.Size());
		return GetRenameLimit() != 0 && GetRenameLimit() < cnt;
	}

	/*
	 * Add entries to be considered for rename detection.
	 *
	 * @param entriesToAdd
	 *            one or more entries to add.
	 * @throws java.lang.IllegalStateException
	 *             if {@code getEntries} was already invoked.
	 */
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
				if (SameType(entry.GetOldMode(), entry.GetNewMode())) {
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

	/*
	 * Add an entry to be considered for rename detection.
	 *
	 * @param entry
	 *            to add.
	 * @throws java.lang.IllegalStateException
	 *             if {@code getEntries} was already invoked.
	 */
	public virtual void Add(DiffEntry entry) {
		AddAll(Collections.SingletonList<DiffEntry>(entry));
	}

	/*
	 * Detect renames in the current file set.
	 * <p>
	 * This convenience function runs without a progress monitor.
	 * </p>
	 *
	 * @return an unmodifiable list of {@link org.eclipse.jgit.diff.DiffEntry}s
	 *         representing all files that have been changed.
	 * @throws java.io.IOException
	 *             file contents cannot be read from the repository.
	 */
	public virtual List<DiffEntry> Compute() {
		try {
			return Compute(NullProgressMonitor.INSTANCE);
		}
		catch (CanceledException e) {
			// Won't happen with a NullProgressMonitor
			return Collections.EmptyList<DiffEntry>();
		}
	}

	/*
	 * Detect renames in the current file set.
	 *
	 * @param pm
	 *            report progress during the detection phases.
	 * @return an unmodifiable list of {@link org.eclipse.jgit.diff.DiffEntry}s
	 *         representing all files that have been changed.
	 * @throws java.io.IOException
	 *             file contents cannot be read from the repository.
	 * @throws CanceledException
	 *             if rename detection was cancelled
	 */
	public virtual List<DiffEntry> Compute(ProgressMonitor pm) {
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

	/*
	 * Detect renames in the current file set.
	 *
	 * @param reader
	 *            reader to obtain objects from the repository with.
	 * @param pm
	 *            report progress during the detection phases.
	 * @return an unmodifiable list of {@link org.eclipse.jgit.diff.DiffEntry}s
	 *         representing all files that have been changed.
	 * @throws java.io.IOException
	 *             file contents cannot be read from the repository.
	 * @throws CanceledException
	 *             if rename detection was cancelled
	 */
	public virtual List<DiffEntry> Compute(ObjectReader reader, ProgressMonitor pm) {
		ContentSource cs = ContentSource.Create(reader);
		return Compute(new ContentSource.Pair(cs, cs), pm);
	}

	/*
	 * Detect renames in the current file set.
	 *
	 * @param reader
	 *            reader to obtain objects from the repository with.
	 * @param pm
	 *            report progress during the detection phases.
	 * @return an unmodifiable list of {@link org.eclipse.jgit.diff.DiffEntry}s
	 *         representing all files that have been changed.
	 * @throws java.io.IOException
	 *             file contents cannot be read from the repository.
	 * @throws CanceledException
	 *             if rename detection was cancelled
	 */
	public virtual List<DiffEntry> Compute(ContentSource.Pair reader, ProgressMonitor pm) {
		if (!done) {
			done = true;
			if (pm == null) {
				pm = NullProgressMonitor.INSTANCE;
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
			Collections.Sort<DiffEntry>(entries, DIFF_COMPARATOR);
		}
		return Collections.UnmodifiableList<DiffEntry>(entries);
	}

	/*
	 * Reset this rename detector for another rename detection pass.
	 */
	public virtual void Reset() {
		entries = new ArrayList<DiffEntry>();
		deleted = new ArrayList<DiffEntry>();
		added = new ArrayList<DiffEntry>();
		done = false;
	}

	private void AdvanceOrCancel(ProgressMonitor pm) {
		if (pm.IsCancelled()) {
			throw new CanceledException(JGitText.Get().renameCancelled);
		}
		pm.Update(1);
	}

	private void BreakModifies(ContentSource.Pair reader, ProgressMonitor pm) {
		ArrayList<DiffEntry> newEntries = new ArrayList<DiffEntry>(entries.Size());
		pm.BeginTask(JGitText.Get().renamesBreakingModifies, entries.Size());
		for (int i = 0; i < entries.Size(); i++) {
			DiffEntry e = entries.Get(i);
			if (e.GetChangeType() == DiffEntry.ChangeType.MODIFY) {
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

	private void RejoinModifies(ProgressMonitor pm) {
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
					entries.Add(DiffEntry.Pair(DiffEntry.ChangeType.MODIFY, src, dst, src.score));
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
			src.Hash(reader.Open(DiffEntry.Side.OLD, d));
			src.Sort();
			SimilarityIndex dst = new SimilarityIndex();
			dst.Hash(reader.Open(DiffEntry.Side.NEW, d));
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

	private void FindContentRenames(ContentSource.Pair reader, ProgressMonitor pm) {
		int cnt = JavaMath.Max(added.Size(), deleted.Size());
		if (GetRenameLimit() == 0 || cnt <= GetRenameLimit()) {
			SimilarityRenameDetector d;
			d = new SimilarityRenameDetector(reader, deleted, added);
			d.SetRenameScore(GetRenameScore());
			d.SetBigFileThreshold(GetBigFileThreshold());
			d.SetSkipBinaryFiles(GetSkipContentRenamesForBinaryFiles());
			d.Compute(pm);
			overRenameLimit |= d.IsTableOverflow();
			deleted = d.GetLeftOverSources();
			added = d.GetLeftOverDestinations();
			entries.AddAll(d.GetMatches());
		}
		else {
			overRenameLimit = true;
		}
	}

	private void FindExactRenames(ProgressMonitor pm) {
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
					e.changeType = DiffEntry.ChangeType.RENAME;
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
					best.changeType = DiffEntry.ChangeType.RENAME;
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
					d.changeType = DiffEntry.ChangeType.RENAME;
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
						if (pm.IsCancelled()) {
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
					if (d.changeType == DiffEntry.ChangeType.DELETE) {
						// First use of this source file. Tag it as a rename so we
						// later know it is already been used as a rename, other
						// matches (if any) will claim themselves as copies instead.
						//
						d.changeType = DiffEntry.ChangeType.RENAME;
						type = DiffEntry.ChangeType.RENAME;
					}
					else {
						type = DiffEntry.ChangeType.COPY;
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
				if (e.changeType == DiffEntry.ChangeType.DELETE) {
					deleted.Add(e);
				}
			}
			else {
				List<DiffEntry> list = (List<DiffEntry>)(object)o;
				foreach (DiffEntry e in list) {
					if (e.changeType == DiffEntry.ChangeType.DELETE) {
						deleted.Add(e);
					}
				}
			}
		}
		pm.EndTask();
	}

	/*
	 * Find the best match by file path for a given DiffEntry from a list of
	 * DiffEntrys. The returned DiffEntry will be of the same type as
	 * &lt;src&gt;. If no DiffEntry can be found that has the same type, this
	 * method will return null.
	 *
	 * @param src
	 *            the DiffEntry to try to find a match for
	 * @param list
	 *            a list of DiffEntrys to search through
	 * @return the DiffEntry from &lt;list&gt; who's file path best matches
	 *         &lt;src&gt;
	 */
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

	private HashMap<AbbreviatedObjectId, object> PopulateMap(List<DiffEntry> diffEntries, ProgressMonitor pm) {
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
		return de.changeType == DiffEntry.ChangeType.DELETE ? de.oldPath : de.newPath;
	}

	private static FileMode Mode(DiffEntry de) {
		return de.changeType == DiffEntry.ChangeType.DELETE ? de.oldMode : de.newMode;
	}

	private static AbbreviatedObjectId Id(DiffEntry de) {
		return de.changeType == DiffEntry.ChangeType.DELETE ? de.oldId : de.newId;
	}

	internal static bool SameType(FileMode a, FileMode b) {
		// Files have to be of the same type in order to rename them.
		// We would never want to rename a file to a gitlink, or a
		// symlink to a file.
		//
		int aType = a.GetBits() & FileMode.TYPE_MASK;
		int bType = b.GetBits() & FileMode.TYPE_MASK;
		return aType == bType;
	}

	private static DiffEntry ExactRename(DiffEntry src, DiffEntry dst) {
		return DiffEntry.Pair(DiffEntry.ChangeType.RENAME, src, dst, EXACT_RENAME_SCORE);
	}

	private static DiffEntry ExactCopy(DiffEntry src, DiffEntry dst) {
		return DiffEntry.Pair(DiffEntry.ChangeType.COPY, src, dst, EXACT_RENAME_SCORE);
	}
}
