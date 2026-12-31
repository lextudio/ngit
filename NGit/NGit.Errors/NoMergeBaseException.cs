/*
 * Copyright (C) 2013, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RecursiveMerger = NGit.Merge.RecursiveMerger;

/// <summary>Exception thrown if a merge fails because no merge base could be determined.</summary>
public class NoMergeBaseException : System.IO.IOException {
	private NoMergeBaseException.MergeBaseFailureReason reason;

	/// <summary>
	/// An enum listing the different reason why no merge base could be
	/// determined.
	/// </summary>
	public class MergeBaseFailureReason : Sharpen.Enum {
		/// <summary>
		/// Multiple merge bases have been found (e.g. the commits to be merged
		/// have multiple common predecessors) but the merge strategy doesn't
		/// support this (e.g. ResolveMerge)
		/// </summary>
		[Sharpen.JavaName("MULTIPLE_MERGE_BASES_NOT_SUPPORTED")] public static readonly MergeBaseFailureReason MultipleMergeBasesNotSupported = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("MULTIPLE_MERGE_BASES_NOT_SUPPORTED", 0);

		/// <summary>The number of merge bases exceeds <see cref="RecursiveMerger.MAX_BASES"/></summary>
		[Sharpen.JavaName("TOO_MANY_MERGE_BASES")] public static readonly MergeBaseFailureReason TooManyMergeBases = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("TOO_MANY_MERGE_BASES", 1);

		/// <summary>
		/// In order to find a single merge base it may required to merge
		/// together multiple common predecessors. If during these merges
		/// conflicts occur the merge fails with this reason
		/// </summary>
		[Sharpen.JavaName("CONFLICTS_DURING_MERGE_BASE_CALCULATION")] public static readonly MergeBaseFailureReason ConflictsDuringMergeBaseCalculation = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("CONFLICTS_DURING_MERGE_BASE_CALCULATION", 2);

		private static readonly MergeBaseFailureReason[] values_ = { MultipleMergeBasesNotSupported, TooManyMergeBases, ConflictsDuringMergeBaseCalculation };

		public static MergeBaseFailureReason[] Values() {
			return (MergeBaseFailureReason[])values_.Clone();
		}

		public static MergeBaseFailureReason ValueOf(string name) {
			return (MergeBaseFailureReason)Sharpen.Enum.ValueOf(typeof(MergeBaseFailureReason), name);
		}
	}

	/// <summary>Construct a NoMergeBase exception</summary>
	/// <param name="reason">the reason why no merge base could be found</param>
	/// <param name="message">a text describing the problem</param>
	public NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason reason, string message) : base(MessageFormat.Format(JGitText.Get().noMergeBase, reason.ToString(), message)) {
		this.reason = reason;
	}

	/// <summary>Construct a NoMergeBase exception</summary>
	/// <param name="reason">the reason why no merge base could be found</param>
	/// <param name="message">a text describing the problem</param>
	/// <param name="why">an exception causing this error</param>
	public NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason reason, string message, System.Exception why) : base(MessageFormat.Format(JGitText.Get().noMergeBase, reason.ToString(), message)) {
		this.reason = reason;
		this.InitCause(why);
	}

	/// <summary>Get the reason why no merge base could be found</summary>
	/// <value>the reason why no merge base could be found</value>
	public virtual NoMergeBaseException.MergeBaseFailureReason Reason => reason;
}
