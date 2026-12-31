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

/// <summary>Encapsulates the result of a <see cref="MergeCommand"/>.</summary>
public class MergeResult {
	/// <summary>The status the merge resulted in.</summary>
	public abstract class MergeStatus : Sharpen.Enum {
		internal sealed class MergeStatus_1 : MergeResult.MergeStatus {
			internal MergeStatus_1() {
			}

			public override string ToString() {
				return "Fast-forward";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merge is a fast-forward</summary>
		[Sharpen.JavaName("FAST_FORWARD")] public static readonly MergeStatus FastForward = (MergeStatus)new MergeStatus_1().Init("FAST_FORWARD", 0);

		internal sealed class MergeStatus_2 : MergeResult.MergeStatus {
			internal MergeStatus_2() {
			}

			public override string ToString() {
				return "Fast-forward-squashed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merge is a fast-forward, squashed</summary>
		[Sharpen.JavaName("FAST_FORWARD_SQUASHED")] public static readonly MergeStatus FastForwardSquashed = (MergeStatus)new MergeStatus_2().Init("FAST_FORWARD_SQUASHED", 1);

		internal sealed class MergeStatus_3 : MergeResult.MergeStatus {
			internal MergeStatus_3() {
			}

			public override string ToString() {
				return "Already-up-to-date";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Already up to date, merge was a no-op</summary>
		[Sharpen.JavaName("ALREADY_UP_TO_DATE")] public static readonly MergeStatus AlreadyUpToDate = (MergeStatus)new MergeStatus_3().Init("ALREADY_UP_TO_DATE", 2);

		internal sealed class MergeStatus_4 : MergeResult.MergeStatus {
			internal MergeStatus_4() {
			}

			public override string ToString() {
				return "Failed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Merge failed</summary>
		[Sharpen.JavaName("FAILED")] public static readonly MergeStatus Failed = (MergeStatus)new MergeStatus_4().Init("FAILED", 3);

		internal sealed class MergeStatus_5 : MergeResult.MergeStatus {
			internal MergeStatus_5() {
			}

			public override string ToString() {
				return "Merged";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merged</summary>
		[Sharpen.JavaName("MERGED")] public static readonly MergeStatus Merged = (MergeStatus)new MergeStatus_5().Init("MERGED", 4);

		internal sealed class MergeStatus_6 : MergeResult.MergeStatus {
			internal MergeStatus_6() {
			}

			public override string ToString() {
				return "Merged-squashed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merged, squashed, not updating HEAD</summary>
		[Sharpen.JavaName("MERGED_SQUASHED")] public static readonly MergeStatus MergedSquashed = (MergeStatus)new MergeStatus_6().Init("MERGED_SQUASHED", 5);

		internal sealed class MergeStatus_7 : MergeResult.MergeStatus {
			internal MergeStatus_7() {
			}

			public override string ToString() {
				return "Merged-squashed-not-committed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merged, squashed, not committed</summary>
		[Sharpen.JavaName("MERGED_SQUASHED_NOT_COMMITTED")] public static readonly MergeStatus MergedSquashedNotCommitted = (MergeStatus)new MergeStatus_7().Init("MERGED_SQUASHED_NOT_COMMITTED", 6);

		internal sealed class MergeStatus_8 : MergeResult.MergeStatus {
			internal MergeStatus_8() {
			}

			public override string ToString() {
				return "Conflicting";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Merge raised conflicts to be resolved</summary>
		[Sharpen.JavaName("CONFLICTING")] public static readonly MergeStatus Conflicting = (MergeStatus)new MergeStatus_8().Init("CONFLICTING", 7);

		internal sealed class MergeStatus_9 : MergeResult.MergeStatus {
			internal MergeStatus_9() {
			}

			public override string ToString() {
				return "Aborted";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Merge was aborted</summary>
		[Sharpen.JavaName("ABORTED")] public static readonly MergeStatus Aborted = (MergeStatus)new MergeStatus_9().Init("ABORTED", 8);

		internal sealed class MergeStatus_10 : MergeResult.MergeStatus {
			internal MergeStatus_10() {
			}

			public override string ToString() {
				return "Merged-not-committed";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => true;
		}

		/// <summary>Merged, not committed</summary>
		[Sharpen.JavaName("MERGED_NOT_COMMITTED")] public static readonly MergeStatus MergedNotCommitted = (MergeStatus)new MergeStatus_10().Init("MERGED_NOT_COMMITTED", 9);

		internal sealed class MergeStatus_11 : MergeResult.MergeStatus {
			internal MergeStatus_11() {
			}

			public override string ToString() {
				return "Not-yet-supported";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>Not yet supported</summary>
		[Sharpen.JavaName("NOT_SUPPORTED")] public static readonly MergeStatus NotSupported = (MergeStatus)new MergeStatus_11().Init("NOT_SUPPORTED", 10);

		internal sealed class MergeStatus_12 : MergeResult.MergeStatus {
			internal MergeStatus_12() {
			}

			public override string ToString() {
				return "Checkout Conflict";
				//$NON-NLS-1$
			}

			public override bool IsSuccessful => false;
		}

		/// <summary>
		/// Status representing a checkout conflict, meaning that nothing could
		/// be merged, as the pre-scan for the trees already failed for certain
		/// files (i.e. local modifications prevent checkout of files).
		/// </summary>
		[Sharpen.JavaName("CHECKOUT_CONFLICT")] public static readonly MergeStatus CheckoutConflict = (MergeStatus)new MergeStatus_12().Init("CHECKOUT_CONFLICT", 11);

		private static readonly MergeStatus[] values_ = { FastForward, FastForwardSquashed, AlreadyUpToDate, Failed, Merged, MergedSquashed, MergedSquashedNotCommitted, Conflicting, Aborted, MergedNotCommitted, NotSupported, CheckoutConflict };

		public static MergeStatus[] Values() {
			return (MergeStatus[])values_.Clone();
		}

		public static MergeStatus ValueOf(string name) {
			return (MergeStatus)Sharpen.Enum.ValueOf(typeof(MergeStatus), name);
		}

		/// <summary>Whether the merge was successful</summary>
		/// <value>whether the status indicates a successful result</value>
		public abstract bool IsSuccessful { get; }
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

	/// <summary>Constructor for MergeResult.</summary>
	/// <param name="newHead">the object the head points at after the merge</param>
	/// <param name="base">
	/// the common base which was used to produce a content-merge. May
	///            be <c>null</c> if the merge-result was produced without
	///            computing a common base
	/// </param>
	/// <param name="mergedCommits">all the commits which have been merged together</param>
	/// <param name="mergeStatus">the status the merge resulted in</param>
	/// <param name="mergeStrategy">the used <see cref="MergeStrategy"/></param>
	/// <param name="lowLevelResults">
	/// merge results as returned by
	///            <see cref="ResolveMerger.MergeResults"/>
	/// </param>
	public MergeResult(ObjectId newHead, ObjectId @base, ObjectId[] mergedCommits, MergeResult.MergeStatus mergeStatus, MergeStrategy mergeStrategy, Map<string, global::NGit.Merge.MergeResult> lowLevelResults) : this(newHead, @base, mergedCommits, mergeStatus, mergeStrategy, lowLevelResults, null) {
	}

	/// <summary>Constructor for MergeResult.</summary>
	/// <param name="newHead">the object the head points at after the merge</param>
	/// <param name="base">
	/// the common base which was used to produce a content-merge. May
	///            be <c>null</c> if the merge-result was produced without
	///            computing a common base
	/// </param>
	/// <param name="mergedCommits">all the commits which have been merged together</param>
	/// <param name="mergeStatus">the status the merge resulted in</param>
	/// <param name="mergeStrategy">the used <see cref="MergeStrategy"/></param>
	/// <param name="lowLevelResults">
	/// merge results as returned by
	///            <see cref="ResolveMerger.MergeResults"/>
	/// </param>
	/// <param name="description">a user friendly description of the merge result</param>
	public MergeResult(ObjectId newHead, ObjectId @base, ObjectId[] mergedCommits, MergeResult.MergeStatus mergeStatus, MergeStrategy mergeStrategy, Map<string, global::NGit.Merge.MergeResult> lowLevelResults, string description) : this(newHead, @base, mergedCommits, mergeStatus, mergeStrategy, lowLevelResults, null, description) {
	}

	/// <summary>Constructor for MergeResult.</summary>
	/// <param name="newHead">the object the head points at after the merge</param>
	/// <param name="base">
	/// the common base which was used to produce a content-merge. May
	///            be <c>null</c> if the merge-result was produced without
	///            computing a common base
	/// </param>
	/// <param name="mergedCommits">all the commits which have been merged together</param>
	/// <param name="mergeStatus">the status the merge resulted in</param>
	/// <param name="mergeStrategy">the used <see cref="MergeStrategy"/></param>
	/// <param name="lowLevelResults">
	/// merge results as returned by
	///            <see cref="ResolveMerger.MergeResults"/>
	/// </param>
	/// <param name="failingPaths">
	/// list of paths causing this merge to fail as returned by
	///            <see cref="ResolveMerger.GetFailingPaths"/>
	/// </param>
	/// <param name="description">a user friendly description of the merge result</param>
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

	/// <summary>
	/// Creates a new result that represents a checkout conflict before the
	/// operation even started for real.
	/// </summary>
	/// <param name="checkoutConflicts">the conflicting files</param>
	public MergeResult(List<string> checkoutConflicts) {
		this.checkoutConflicts = checkoutConflicts;
		this.mergeStatus = MergeResult.MergeStatus.CheckoutConflict;
	}

	/// <summary>Get the object the head points at after the merge</summary>
	/// <value>the object the head points at after the merge</value>
	public virtual ObjectId NewHead => newHead;

	/// <summary>Get the merge status</summary>
	/// <returns>the status the merge resulted in</returns>
	public virtual MergeResult.MergeStatus GetMergeStatus() {
		return mergeStatus;
	}

	/// <summary>Get the commits which have been merged</summary>
	/// <value>all the commits which have been merged together</value>
	public virtual ObjectId[] MergedCommits => mergedCommits;

	/// <summary>Get the common base</summary>
	/// <value>
	/// base the common base which was used to produce a content-merge.
	///         May be <c>null</c> if the merge-result was produced without
	///         computing a common base
	/// </value>
	public virtual ObjectId Base => @base;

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
		return MessageFormat.Format(JGitText.Get().mergeUsingStrategyResultedInDescription, commits, ObjectId.ToString(@base), mergeStrategy.Name, mergeStatus, (description == null ? "" : ", " + description));
	}

	/// <summary>
	/// Returns information about the conflicts which occurred during a
	/// <see cref="MergeCommand"/>. The returned value maps the
	/// path of a conflicting file to a two-dimensional int-array of line-numbers
	/// telling where in the file conflict markers for which merged commit can be
	/// found.
	/// </summary>
	/// <value>the conflicts or <c>null</c> if no conflict occurred</value>
	/// <remarks>
	/// <para>
	/// If the returned value contains a mapping "path"-&gt;[x][y]=z then this
	/// means
	/// </para><list type="bullet">
	/// <item><description>the file with path "path" contains conflicts</description></item>
	/// <item><description>if y &lt; "number of merged commits": for conflict number x in this
	/// file the chunk which was copied from commit number y starts on line
	/// number z. All numberings and line numbers start with 0.</description></item>
	/// <item><description>if y == "number of merged commits": the first non-conflicting line
	/// after conflict number x starts at line number z</description></item>
	/// </list>
	/// <para>
	/// Example code how to parse this data:
	///
	/// <code>
	/// MergeResult m=...;
	/// Map&lt;String, int[][]&gt; allConflicts = m.getConflicts();
	/// for (String path : allConflicts.keySet()) {
	/// 	int[][] c = allConflicts.get(path);
	/// 	System.out.println("Conflicts in file " + path);
	/// 	for (int i = 0; i &lt; c.length; ++i) {
	/// 		System.out.println("  Conflict #" + i);
	/// 		for (int j = 0; j &lt; (c[i].length) - 1; ++j) {
	/// 			if (c[i][j] &gt;= 0)
	/// 				System.out.println("    Chunk for "
	/// 						+ m.getMergedCommits()[j] + " starts on line #"
	/// 						+ c[i][j]);
	/// 		}
	/// 	}
	/// }
	/// </code></para>
	/// </remarks>
	public virtual Map<string, int[][]> Conflicts {
		get {
			return conflicts;
		}
		set {
			this.conflicts = value;
		}
	}

	/// <summary>Add a conflict</summary>
	/// <param name="path">path of the file to add a conflict for</param>
	/// <param name="conflictingRanges">the conflicts to set</param>
	public virtual void AddConflict(string path, int[][] conflictingRanges) {
		if (conflicts == null) {
			conflicts = new HashMap<string, int[][]>();
		}
		conflicts.Put(path, conflictingRanges);
	}

	/// <summary>Add a conflict</summary>
	/// <param name="path">path of the file to add a conflict for</param>
	/// <param name="lowLevelResult">a <see cref="global::NGit.Merge.MergeResult"/></param>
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
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.FirstConflictingRange)) {
				nrOfConflicts++;
			}
		}
		int currentConflict = -1;
		int[][] ret = Arrays.New<int>(nrOfConflicts, mergedCommits.Length + 1);
		foreach (MergeChunk mergeChunk in lowLevelResult) {
			// to store the end of this chunk (end of the last conflicting range)
			int endOfChunk = 0;
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.FirstConflictingRange)) {
				if (currentConflict > -1) {
					// there was a previous conflicting range for which the end
					// is not set yet - set it!
					ret[currentConflict][mergedCommits.Length] = endOfChunk;
				}
				currentConflict++;
				endOfChunk = mergeChunk.End;
				ret[currentConflict][mergeChunk.SequenceIndex] = mergeChunk.Begin;
			}
			if (mergeChunk.GetConflictState().Equals(MergeChunk.ConflictState.NextConflictingRange)) {
				if (mergeChunk.End > endOfChunk) {
					endOfChunk = mergeChunk.End;
				}
				ret[currentConflict][mergeChunk.SequenceIndex] = mergeChunk.Begin;
			}
		}
		conflicts.Put(path, ret);
	}

	/// <summary>
	/// Returns a list of paths causing this merge to fail as returned by
	/// <see cref="ResolveMerger.GetFailingPaths"/>
	/// </summary>
	/// <value>
	/// the list of paths causing this merge to fail or <c>null</c>
	///         if no failure occurred
	/// </value>
	public virtual Map<string, ResolveMerger.MergeFailureReason> FailingPaths => failingPaths;

	/// <summary>
	/// Returns a list of paths that cause a checkout conflict. These paths
	/// prevent the operation from even starting.
	/// </summary>
	/// <value>the list of files that caused the checkout conflict.</value>
	public virtual List<string> CheckoutConflicts => checkoutConflicts;
}
