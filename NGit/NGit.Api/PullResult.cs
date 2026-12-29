/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using FetchResult = NGit.Transport.FetchResult;

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.PullCommand}
 */
public class PullResult {
	private readonly FetchResult fetchResult;

	private readonly MergeResult mergeResult;

	private readonly RebaseResult rebaseResult;

	private readonly string fetchedFrom;

	internal PullResult(FetchResult fetchResult, string fetchedFrom, MergeResult mergeResult) {
		this.fetchResult = fetchResult;
		this.fetchedFrom = fetchedFrom;
		this.mergeResult = mergeResult;
		this.rebaseResult = null;
	}

	internal PullResult(FetchResult fetchResult, string fetchedFrom, RebaseResult rebaseResult) {
		this.fetchResult = fetchResult;
		this.fetchedFrom = fetchedFrom;
		this.mergeResult = null;
		this.rebaseResult = rebaseResult;
	}

	/*
	 * Get fetch result
	 *
	 * @return the fetch result, or <code>null</code>
	 */
	public virtual FetchResult GetFetchResult() {
		return this.fetchResult;
	}

	/*
	 * Get merge result
	 *
	 * @return the merge result, or <code>null</code>
	 */
	public virtual MergeResult GetMergeResult() {
		return this.mergeResult;
	}

	/*
	 * Get rebase result
	 *
	 * @return the rebase result, or <code>null</code>
	 */
	public virtual RebaseResult GetRebaseResult() {
		return this.rebaseResult;
	}

	/*
	 * Get name of the remote configuration from which fetch was tried
	 *
	 * @return the name of the remote configuration from which fetch was tried,
	 *         or <code>null</code>
	 */
	public virtual string GetFetchedFrom() {
		return this.fetchedFrom;
	}

	/*
	 * Whether the pull was successful
	 *
	 * @return whether the pull was successful
	 */
	public virtual bool IsSuccessful() {
		if (mergeResult != null) {
			return mergeResult.GetMergeStatus().IsSuccessful();
		}
		else if (rebaseResult != null) {
			return rebaseResult.GetStatus().IsSuccessful();
		}
		return true;
	}

	public override string ToString() {
		StringBuilder sb = new StringBuilder();
		if (fetchResult != null) {
			sb.Append(fetchResult.ToString());
		}
		else {
			sb.Append("No fetch result");
		}
		sb.Append("\n");
		if (mergeResult != null) {
			sb.Append(mergeResult.ToString());
		}
		else if (rebaseResult != null) {
			sb.Append(rebaseResult.ToString());
		}
		else {
			sb.Append("No update result");
		}
		return sb.ToString();
	}
}
