/*
 * Copyright (C) 2010, Stefan Lay <stefan.lay@sap.com>
 * Copyright (C) 2010-2012, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using MergeChunk = NGit.Merge.MergeChunk;
using MergeStrategy = NGit.Merge.MergeStrategy;
using ObjectId = NGit.ObjectId;
using ResolveMerger = NGit.Merge.ResolveMerger;

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.MergeCommand}.
 */
public class MergeResult {
	/*
	 * The status the merge resulted in.
	 */
	public abstract class MergeStatus : Sharpen.Enum {
		internal sealed class MergeStatus_1 : MergeResult.MergeStatus {
			internal MergeStatus_1() {
			}

			public override string ToString() {
				return "Fast-forward";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merge is a fast-forward
		 */
		public static readonly MergeStatus FAST_FORWARD = (MergeStatus)new MergeStatus_1().Init("FAST_FORWARD", 0);

		internal sealed class MergeStatus_2 : MergeResult.MergeStatus {
			internal MergeStatus_2() {
			}

			public override string ToString() {
				return "Fast-forward-squashed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merge is a fast-forward, squashed
		 *
		 * @since 2.0
		 */
		public static readonly MergeStatus FAST_FORWARD_SQUASHED = (MergeStatus)new MergeStatus_2().Init("FAST_FORWARD_SQUASHED", 1);

		internal sealed class MergeStatus_3 : MergeResult.MergeStatus {
			internal MergeStatus_3() {
			}

			public override string ToString() {
				return "Already-up-to-date";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Already up to date, merge was a no-op
		 */
		public static readonly MergeStatus ALREADY_UP_TO_DATE = (MergeStatus)new MergeStatus_3().Init("ALREADY_UP_TO_DATE", 2);

		internal sealed class MergeStatus_4 : MergeResult.MergeStatus {
			internal MergeStatus_4() {
			}

			public override string ToString() {
				return "Failed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Merge failed
		 */
		public static readonly MergeStatus FAILED = (MergeStatus)new MergeStatus_4().Init("FAILED", 3);

		internal sealed class MergeStatus_5 : MergeResult.MergeStatus {
			internal MergeStatus_5() {
			}

			public override string ToString() {
				return "Merged";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merged
		 */
		public static readonly MergeStatus MERGED = (MergeStatus)new MergeStatus_5().Init("MERGED", 4);

		internal sealed class MergeStatus_6 : MergeResult.MergeStatus {
			internal MergeStatus_6() {
			}

			public override string ToString() {
				return "Merged-squashed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merged, squashed, not updating HEAD
		 *
		 * @since 2.0
		 */
		public static readonly MergeStatus MERGED_SQUASHED = (MergeStatus)new MergeStatus_6().Init("MERGED_SQUASHED", 5);

		internal sealed class MergeStatus_7 : MergeResult.MergeStatus {
			internal MergeStatus_7() {
			}

			public override string ToString() {
				return "Merged-squashed-not-committed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merged, squashed, not committed
		 *
		 * @since 3.0
		 */
		public static readonly MergeStatus MERGED_SQUASHED_NOT_COMMITTED = (MergeStatus)new MergeStatus_7().Init("MERGED_SQUASHED_NOT_COMMITTED", 6);

		internal sealed class MergeStatus_8 : MergeResult.MergeStatus {
			internal MergeStatus_8() {
			}

			public override string ToString() {
				return "Conflicting";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Merge raised conflicts to be resolved
		 */
		public static readonly MergeStatus CONFLICTING = (MergeStatus)new MergeStatus_8().Init("CONFLICTING", 7);

		internal sealed class MergeStatus_9 : MergeResult.MergeStatus {
			internal MergeStatus_9() {
			}

			public override string ToString() {
				return "Aborted";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Merge was aborted
		 *
		 * @since 2.2
		 */
		public static readonly MergeStatus ABORTED = (MergeStatus)new MergeStatus_9().Init("ABORTED", 8);

		internal sealed class MergeStatus_10 : MergeResult.MergeStatus {
			internal MergeStatus_10() {
			}

			public override string ToString() {
				return "Merged-not-committed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return true;
			}
		}

		/*
		 * Merged, not committed
		 *
		 * @since 3.0
		 **/
		public static readonly MergeStatus MERGED_NOT_COMMITTED = (MergeStatus)new MergeStatus_10().Init("MERGED_NOT_COMMITTED", 9);

		internal sealed class MergeStatus_11 : MergeResult.MergeStatus {
			internal MergeStatus_11() {
			}

			public override string ToString() {
				return "Not-yet-supported";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/* Not yet supported */
		public static readonly MergeStatus NOT_SUPPORTED = (MergeStatus)new MergeStatus_11().Init("NOT_SUPPORTED", 10);

		internal sealed class MergeStatus_12 : MergeResult.MergeStatus {
			internal MergeStatus_12() {
			}

			public override string ToString() {
				return "Checkout Conflict";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful() {
				return false;
			}
		}

		/*
		 * Status representing a checkout conflict, meaning that nothing could
		 * be merged, as the pre-scan for the trees already failed for certain
		 * files (i.e. local modifications prevent checkout of files).
		 */
		public static readonly MergeStatus CHECKOUT_CONFLICT = (MergeStatus)new MergeStatus_12().Init("CHECKOUT_CONFLICT", 11);

		private static readonly MergeStatus[] values_ = { FAST_FORWARD, FAST_FORWARD_SQUASHED, ALREADY_UP_TO_DATE, FAILED, MERGED, MERGED_SQUASHED, MERGED_SQUASHED_NOT_COMMITTED, CONFLICTING, ABORTED, MERGED_NOT_COMMITTED, NOT_SUPPORTED, CHECKOUT_CONFLICT };

		public static MergeStatus[] Values() {
			return (MergeStatus[])values_.Clone();
		}

		public static MergeStatus ValueOf(string name) {
			return (MergeStatus)Sharpen.Enum.ValueOf(typeof(MergeStatus), name);
		}

		/*
		 * Whether the merge was successful
		 *
		 * @return whether the status indicates a successful result
		 */
		public abstract bool IsSuccessful();
	}

	private ObjectId[] mergedCommits;

	private ObjectId @base;

	private ObjectId newHead;

	private Map<string, int[][]> conflicts;

	private MergeResult.MergeStatus mergeStatus;

	private string description;

	private MergeStrategy mergeStrategy;

	private Map<string, ResolveMerger.MergeFailureReason> failingPaths;

	private List<string> checkoutConflicts;

	/*
	 * Constructor for MergeResult.
	 *
	 * @param newHead
	 *            the object the head points at after the merge
	 * @param base
	 *            the common base which was used to produce a content-merge. May
	 *            be <code>null</code> if the merge-result was produced without
	 *            computing a common base
	 * @param mergedCommits
	 *            all the commits which have been merged together
	 * @param mergeStatus
	 *            the status the merge resulted in
	 * @param mergeStrategy
	 *            the used {@link org.eclipse.jgit.merge.MergeStrategy}
	 * @param lowLevelResults
	 *            merge results as returned by
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#getMergeResults()}
	 * @since 2.0
	 */
	public MergeResult(ObjectId newHead, ObjectId @base, ObjectId[] mergedCommits, MergeResult.MergeStatus mergeStatus, MergeStrategy mergeStrategy, Map<string, global::NGit.Merge.MergeResult> lowLevelResults) : this(newHead, @base, mergedCommits, mergeStatus, mergeStrategy, lowLevelResults, null) {
	}

	/*
	 * Constructor for MergeResult.
	 *
	 * @param newHead
	 *            the object the head points at after the merge
	 * @param base
	 *            the common base which was used to produce a content-merge. May
	 *            be <code>null</code> if the merge-result was produced without
	 *            computing a common base
	 * @param mergedCommits
	 *            all the commits which have been merged together
	 * @param mergeStatus
	 *            the status the merge resulted in
	 * @param mergeStrategy
	 *            the used {@link org.eclipse.jgit.merge.MergeStrategy}
	 * @param lowLevelResults
	 *            merge results as returned by
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#getMergeResults()}
	 * @param description
	 *            a user friendly description of the merge result
	 */
	public MergeResult(ObjectId newHead, ObjectId @base, ObjectId[] mergedCommits, MergeResult.MergeStatus mergeStatus, MergeStrategy mergeStrategy, Map<string, global::NGit.Merge.MergeResult> lowLevelResults, string description) : this(newHead, @base, mergedCommits, mergeStatus, mergeStrategy, lowLevelResults, null, description) {
	}

	/*
	 * Constructor for MergeResult.
	 *
	 * @param newHead
	 *            the object the head points at after the merge
	 * @param base
	 *            the common base which was used to produce a content-merge. May
	 *            be <code>null</code> if the merge-result was produced without
	 *            computing a common base
	 * @param mergedCommits
	 *            all the commits which have been merged together
	 * @param mergeStatus
	 *            the status the merge resulted in
	 * @param mergeStrategy
	 *            the used {@link org.eclipse.jgit.merge.MergeStrategy}
	 * @param lowLevelResults
	 *            merge results as returned by
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#getMergeResults()}
	 * @param failingPaths
	 *            list of paths causing this merge to fail as returned by
	 *            {@link org.eclipse.jgit.merge.ResolveMerger#getFailingPaths()}
	 * @param description
	 *            a user friendly description of the merge result
	 */
	public MergeResult(ObjectId newHead, ObjectId @base, ObjectId[] mergedCommits, MergeResult.MergeStatus mergeStatus, MergeStrategy mergeStrategy, Map<string, global::NGit.Merge.MergeResult> lowLevelResults, Map<string, ResolveMerger.MergeFailureReason> failingPaths, string description) {
		this.newHead = newHead;
		this.mergedCommits = mergedCommits;
		this.@base = @base;
		this.mergeStatus = mergeStatus;
		this.mergeStrategy = mergeStrategy;
		this.description = description;
		this.failingPaths = failingPaths;
		if (lowLevelResults != null) {
			foreach (Map.Entry<string, global::NGit.Merge.MergeResult> result in lowLevelResults.EntrySet()) {
				AddConflict(result.GetKey(), result.GetValue());
			}
		}
	}

	/*
	 * Creates a new result that represents a checkout conflict before the
	 * operation even started for real.
	 *
	 * @param checkoutConflicts
	 *            the conflicting files
	 */
	public MergeResult(List<string> checkoutConflicts) {
		this.checkoutConflicts = checkoutConflicts;
		this.mergeStatus = MergeResult.MergeStatus.CHECKOUT_CONFLICT;
	}

	/*
	 * Get the object the head points at after the merge
	 *
	 * @return the object the head points at after the merge
	 */
	public virtual ObjectId GetNewHead() {
		return newHead;
	}

	/*
	 * Get the merge status
	 *
	 * @return the status the merge resulted in
	 */
	public virtual MergeResult.MergeStatus GetMergeStatus() {
		return mergeStatus;
	}

	/*
	 * Get the commits which have been merged
	 *
	 * @return all the commits which have been merged together
	 */
	public virtual ObjectId[] GetMergedCommits() {
		return mergedCommits;
	}

	/*
	 * Get the common base
	 *
	 * @return base the common base which was used to produce a content-merge.
	 *         May be <code>null</code> if the merge-result was produced without
	 *         computing a common base
	 */
	public virtual ObjectId GetBase() {
		return @base;
	}

	public override string ToString() {
		bool first = true;
		StringBuilder commits = new StringBuilder();
		foreach (ObjectId commit in mergedCommits) {
			if (!first) {
				commits.Append(", ");
			}
			else {
				first = false;
			}
			commits.Append(ObjectId.ToString(commit));
		}
		return MessageFormat.Format(JGitText.Get().mergeUsingStrategyResultedInDescription, commits, ObjectId.ToString(@base), mergeStrategy.GetName(), mergeStatus, (description == null ? "" : ", " + description));
	}

	/*
	 * Set conflicts
	 *
	 * @param conflicts
	 *            the conflicts to set
	 */
	public virtual void SetConflicts(Map<string, int[][]> conflicts) {
		this.conflicts = conflicts;
	}

	/*
	 * Add a conflict
	 *
	 * @param path
	 *            path of the file to add a conflict for
	 * @param conflictingRanges
	 *            the conflicts to set
	 */
	public virtual void AddConflict(string path, int[][] conflictingRanges) {
		if (conflicts == null) {
			conflicts = new HashMap<string, int[][]>();
		}
		conflicts.Put(path, conflictingRanges);
	}

	/*
	 * Add a conflict
	 *
	 * @param path
	 *            path of the file to add a conflict for
	 * @param lowLevelResult
	 *            a {@link org.eclipse.jgit.merge.MergeResult}
	 */
	public virtual void AddConflict(string path, global::NGit.Merge.MergeResult lowLevelResult) {
		if (!lowLevelResult.ContainsConflicts()) {
			return;
		}
		if (conflicts == null) {
			conflicts = new HashMap<string, int[][]>();
		}
		int nrOfConflicts = 0;
		// just counting
		foreach (MergeChunk mergeChunk in lowLevelResult) {
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.FIRST_CONFLICTING_RANGE)) {
				nrOfConflicts++;
			}
		}
		int currentConflict = -1;
		int[][] ret = Arrays.New<int>(nrOfConflicts, mergedCommits.Length + 1);
		foreach (MergeChunk mergeChunk in lowLevelResult) {
			// to store the end of this chunk (end of the last conflicting range)
			int endOfChunk = 0;
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.FIRST_CONFLICTING_RANGE)) {
				if (currentConflict > -1) {
					// there was a previous conflicting range for which the end
					// is not set yet - set it!
					ret[currentConflict][mergedCommits.Length] = endOfChunk;
				}
				currentConflict++;
				endOfChunk = mergeChunk.GetEnd();
				ret[currentConflict][mergeChunk.GetSequenceIndex()] = mergeChunk.GetBegin();
			}
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.NEXT_CONFLICTING_RANGE)) {
				if (mergeChunk.GetEnd() > endOfChunk) {
					endOfChunk = mergeChunk.GetEnd();
				}
				ret[currentConflict][mergeChunk.GetSequenceIndex()] = mergeChunk.GetBegin();
			}
		}
		conflicts.Put(path, ret);
	}

	/*
	 * Returns information about the conflicts which occurred during a
	 * {@link org.eclipse.jgit.api.MergeCommand}. The returned value maps the
	 * path of a conflicting file to a two-dimensional int-array of line-numbers
	 * telling where in the file conflict markers for which merged commit can be
	 * found.
	 * <p>
	 * If the returned value contains a mapping "path"-&gt;[x][y]=z then this
	 * means
	 * <ul>
	 * <li>the file with path "path" contains conflicts</li>
	 * <li>if y &lt; "number of merged commits": for conflict number x in this
	 * file the chunk which was copied from commit number y starts on line
	 * number z. All numberings and line numbers start with 0.</li>
	 * <li>if y == "number of merged commits": the first non-conflicting line
	 * after conflict number x starts at line number z</li>
	 * </ul>
	 * <p>
	 * Example code how to parse this data:
	 *
	 * <pre>
	 * MergeResult m=...;
	 * Map&lt;String, int[][]&gt; allConflicts = m.getConflicts();
	 * for (String path : allConflicts.keySet()) {
	 * 	int[][] c = allConflicts.get(path);
	 * 	System.out.println("Conflicts in file " + path);
	 * 	for (int i = 0; i &lt; c.length; ++i) {
	 * 		System.out.println("  Conflict #" + i);
	 * 		for (int j = 0; j &lt; (c[i].length) - 1; ++j) {
	 * 			if (c[i][j] &gt;= 0)
	 * 				System.out.println("    Chunk for "
	 * 						+ m.getMergedCommits()[j] + " starts on line #"
	 * 						+ c[i][j]);
	 * 		}
	 * 	}
	 * }
	 * </pre>
	 *
	 * @return the conflicts or <code>null</code> if no conflict occurred
	 */
	public virtual Map<string, int[][]> GetConflicts() {
		return conflicts;
	}

	/*
	 * Returns a list of paths causing this merge to fail as returned by
	 * {@link org.eclipse.jgit.merge.ResolveMerger#getFailingPaths()}
	 *
	 * @return the list of paths causing this merge to fail or <code>null</code>
	 *         if no failure occurred
	 */
	public virtual Map<string, ResolveMerger.MergeFailureReason> GetFailingPaths() {
		return failingPaths;
	}

	/*
	 * Returns a list of paths that cause a checkout conflict. These paths
	 * prevent the operation from even starting.
	 *
	 * @return the list of files that caused the checkout conflict.
	 */
	public virtual List<string> GetCheckoutConflicts() {
		return checkoutConflicts;
	}
}
