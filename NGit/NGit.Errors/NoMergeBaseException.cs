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

/*
 * Exception thrown if a merge fails because no merge base could be determined.
 *
 * @since 3.0
 */
public class NoMergeBaseException : System.IO.IOException {
	private NoMergeBaseException.MergeBaseFailureReason reason;

	/*
	 * An enum listing the different reason why no merge base could be
	 * determined.
	 */
	public class MergeBaseFailureReason : Sharpen.Enum {
		/*
		 * Multiple merge bases have been found (e.g. the commits to be merged
		 * have multiple common predecessors) but the merge strategy doesn't
		 * support this (e.g. ResolveMerge)
		 */
		public static readonly MergeBaseFailureReason MULTIPLE_MERGE_BASES_NOT_SUPPORTED = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("MULTIPLE_MERGE_BASES_NOT_SUPPORTED", 0);

		/*
		 * The number of merge bases exceeds {@link RecursiveMerger#MAX_BASES}
		 */
		public static readonly MergeBaseFailureReason TOO_MANY_MERGE_BASES = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("TOO_MANY_MERGE_BASES", 1);

		/*
		 * In order to find a single merge base it may required to merge
		 * together multiple common predecessors. If during these merges
		 * conflicts occur the merge fails with this reason
		 */
		public static readonly MergeBaseFailureReason CONFLICTS_DURING_MERGE_BASE_CALCULATION = (MergeBaseFailureReason)new MergeBaseFailureReason().Init("CONFLICTS_DURING_MERGE_BASE_CALCULATION", 2);

		private static readonly MergeBaseFailureReason[] values_ = { MULTIPLE_MERGE_BASES_NOT_SUPPORTED, TOO_MANY_MERGE_BASES, CONFLICTS_DURING_MERGE_BASE_CALCULATION };

		public static MergeBaseFailureReason[] Values() {
			return (MergeBaseFailureReason[])values_.Clone();
		}

		public static MergeBaseFailureReason ValueOf(string name) {
			return (MergeBaseFailureReason)Sharpen.Enum.ValueOf(typeof(MergeBaseFailureReason), name);
		}
	}

	/*
	 * Construct a NoMergeBase exception
	 *
	 * @param reason
	 *            the reason why no merge base could be found
	 * @param message
	 *            a text describing the problem
	 */
	public NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason reason, string message) : base(MessageFormat.Format(JGitText.Get().noMergeBase, reason.ToString(), message)) {
		this.reason = reason;
	}

	/*
	 * Construct a NoMergeBase exception
	 *
	 * @param reason
	 *            the reason why no merge base could be found
	 * @param message
	 *            a text describing the problem
	 * @param why
	 *            an exception causing this error
	 */
	public NoMergeBaseException(NoMergeBaseException.MergeBaseFailureReason reason, string message, System.Exception why) : base(MessageFormat.Format(JGitText.Get().noMergeBase, reason.ToString(), message)) {
		this.reason = reason;
		this.InitCause(why);
	}

	/*
	 * Get the reason why no merge base could be found
	 *
	 * @return the reason why no merge base could be found
	 */
	public virtual NoMergeBaseException.MergeBaseFailureReason GetReason() {
		return reason;
	}
}
