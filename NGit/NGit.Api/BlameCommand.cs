/*
 * Copyright (C) 2011, 2019 GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BlameGenerator = NGit.Blame.BlameGenerator;
using BlameResult = NGit.Blame.BlameResult;
using DiffAlgorithm = NGit.Diff.DiffAlgorithm;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using ObjectId = NGit.ObjectId;
using RawTextComparator = NGit.Diff.RawTextComparator;

/// <summary>
/// Blame command for building a <see cref="BlameResult"/> for a
/// file path.
/// </summary>
public class BlameCommand : GitCommand<BlameResult> {
	private string path;

	private DiffAlgorithm diffAlgorithm;

	private RawTextComparator textComparator;

	private ObjectId startCommit;

	private Collection<ObjectId> reverseEndCommits;

	private bool? followFileRenames;

	/// <summary>Constructor for BlameCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public BlameCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Set file path.</summary>
	/// <param name="filePath">file path (with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
	public virtual BlameCommand SetFilePath(string filePath) {
		this.path = filePath;
		return this;
	}

	/// <summary>Set diff algorithm</summary>
	/// <param name="diffAlgorithm">a <see cref="DiffAlgorithm"/> object.</param>
	/// <returns>this command</returns>
	public virtual BlameCommand SetDiffAlgorithm(DiffAlgorithm diffAlgorithm) {
		this.diffAlgorithm = diffAlgorithm;
		return this;
	}

	/// <summary>Set raw text comparator</summary>
	/// <param name="textComparator">a <see cref="RawTextComparator"/></param>
	/// <returns>this command</returns>
	public virtual BlameCommand SetTextComparator(RawTextComparator textComparator) {
		this.textComparator = textComparator;
		return this;
	}

	/// <summary>Set start commit id</summary>
	/// <param name="commit">id of a commit</param>
	/// <returns>this command</returns>
	public virtual BlameCommand SetStartCommit(AnyObjectId commit) {
		this.startCommit = commit.ToObjectId();
		return this;
	}

	/// <summary>Enable (or disable) following file renames.</summary>
	/// <param name="follow">enable following.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If true renames are followed using the standard FollowFilter behavior
	/// used by RevWalk (which matches <c>git log --follow</c> in the C
	/// implementation). This is not the same as copy/move detection as
	/// implemented by the C implementation's of <c>git blame -M -C</c>.
	/// </remarks>
	public virtual BlameCommand SetFollowFileRenames(bool follow) {
		followFileRenames = Boolean.ValueOf(follow);
		return this;
	}

	/// <summary>Configure the command to compute reverse blame (history of deletes).</summary>
	/// <param name="start">
	/// oldest commit to traverse from. The result file will be loaded
	///            from this commit's tree.
	/// </param>
	/// <param name="end">
	/// most recent commit to stop traversal at. Usually an active
	///            branch tip, tag, or HEAD.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public virtual BlameCommand Reverse(AnyObjectId start, AnyObjectId end) {
		return Reverse(start, Collections.Singleton<ObjectId>(end.ToObjectId()));
	}

	/// <summary>Configure the generator to compute reverse blame (history of deletes).</summary>
	/// <param name="start">
	/// oldest commit to traverse from. The result file will be loaded
	///            from this commit's tree.
	/// </param>
	/// <param name="end">
	/// most recent commits to stop traversal at. Usually an active
	///            branch tip, tag, or HEAD.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public virtual BlameCommand Reverse(AnyObjectId start, Collection<ObjectId> end) {
		startCommit = start.ToObjectId();
		reverseEndCommits = new ArrayList<ObjectId>(end);
		return this;
	}

	private Collection<ObjectId> ignoreRevs;

	/// <summary>Set revisions to ignore during blame.</summary>
	/// <param name="revs">
	/// collection of commit <see cref="ObjectId"/>s to
	///            ignore.
	/// </param>
	/// <returns>this command</returns>
	public virtual BlameCommand SetIgnoreRevs<T0_>(Collection<T0_> revs) where T0_ : ObjectId {
		this.ignoreRevs = Collections.ListOf<ObjectId>(revs);
		return this;
	}

	/// <summary>
	/// Generate a list of lines with information about when the lines were
	/// introduced into the file path.
	/// </summary>
	public override BlameResult Call() {
		CheckCallable();
		try {
			using (BlameGenerator gen = new BlameGenerator(repo, path))
			{
				if (diffAlgorithm != null) {
					gen.SetDiffAlgorithm(diffAlgorithm);
				}
				if (textComparator != null) {
					gen.SetTextComparator(textComparator);
				}
				if (followFileRenames != null) {
					gen.SetFollowFileRenames(followFileRenames.BooleanValue());
				}
				if (ignoreRevs != null) {
					gen.SetIgnoreRevs(ignoreRevs);
				}
				if (reverseEndCommits != null) {
					gen.Reverse(startCommit, reverseEndCommits);
				}
				else if (startCommit != null) {
					gen.Push(null, startCommit);
				}
				else {
					gen.PrepareHead();
				}
				return gen.ComputeBlameResult();
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}
}
