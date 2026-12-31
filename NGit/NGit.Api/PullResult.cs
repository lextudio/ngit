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

/*
 * Encapsulates the result of a {@link org.eclipse.jgit.api.PullCommand}
 */
public class PullResult {
	private readonly global::NGit.Transport.FetchResult fetchResult;

	private readonly global::NGit.Api.MergeResult mergeResult;

	private readonly global::NGit.Api.RebaseResult rebaseResult;

	private readonly string fetchedFrom;

	internal PullResult(global::NGit.Transport.FetchResult fetchResult, string fetchedFrom, global::NGit.Api.MergeResult mergeResult) {
		this.fetchResult = fetchResult;
		this.fetchedFrom = fetchedFrom;
		this.mergeResult = mergeResult;
		this.rebaseResult = null;
	}

	internal PullResult(global::NGit.Transport.FetchResult fetchResult, string fetchedFrom, global::NGit.Api.RebaseResult rebaseResult) {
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
	public virtual global::NGit.Transport.FetchResult FetchResult => this.fetchResult;

	/*
	 * Get merge result
	 *
	 * @return the merge result, or <code>null</code>
	 */
	public virtual global::NGit.Api.MergeResult MergeResult => this.mergeResult;

	/*
	 * Get rebase result
	 *
	 * @return the rebase result, or <code>null</code>
	 */
	public virtual global::NGit.Api.RebaseResult RebaseResult => this.rebaseResult;

	/*
	 * Get name of the remote configuration from which fetch was tried
	 *
	 * @return the name of the remote configuration from which fetch was tried,
	 *         or <code>null</code>
	 */
	public virtual string FetchedFrom => this.fetchedFrom;

	/*
	 * Whether the pull was successful
	 *
	 * @return whether the pull was successful
	 */
	public virtual bool IsSuccessful {
		get {
			if (mergeResult != null) {
				return mergeResult.GetMergeStatus().IsSuccessful;
			}
			else if (rebaseResult != null) {
				return rebaseResult.GetStatus().IsSuccessful;
			}
			return true;
		}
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
