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
using Repository = NGit.Repository;

/*
 * Blame command for building a {@link org.eclipse.jgit.blame.BlameResult} for a
 * file path.
 */
public class BlameCommand : GitCommand<BlameResult> {
	private string path;

	private DiffAlgorithm diffAlgorithm;

	private RawTextComparator textComparator;

	private ObjectId startCommit;

	private Collection<ObjectId> reverseEndCommits;

	private bool? followFileRenames;

	/*
	 * Constructor for BlameCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public BlameCommand(Repository repo) : base(repo) {
	}

	/*
	 * Set file path.
	 *
	 * @param filePath
	 *            file path (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual BlameCommand SetFilePath(string filePath) {
		this.path = filePath;
		return this;
	}

	/*
	 * Set diff algorithm
	 *
	 * @param diffAlgorithm
	 *            a {@link org.eclipse.jgit.diff.DiffAlgorithm} object.
	 * @return this command
	 */
	public virtual BlameCommand SetDiffAlgorithm(DiffAlgorithm diffAlgorithm) {
		this.diffAlgorithm = diffAlgorithm;
		return this;
	}

	/*
	 * Set raw text comparator
	 *
	 * @param textComparator
	 *            a {@link org.eclipse.jgit.diff.RawTextComparator}
	 * @return this command
	 */
	public virtual BlameCommand SetTextComparator(RawTextComparator textComparator) {
		this.textComparator = textComparator;
		return this;
	}

	/*
	 * Set start commit id
	 *
	 * @param commit
	 *            id of a commit
	 * @return this command
	 */
	public virtual BlameCommand SetStartCommit(AnyObjectId commit) {
		this.startCommit = commit.ToObjectId();
		return this;
	}

	/*
	 * Enable (or disable) following file renames.
	 * <p>
	 * If true renames are followed using the standard FollowFilter behavior
	 * used by RevWalk (which matches {@code git log --follow} in the C
	 * implementation). This is not the same as copy/move detection as
	 * implemented by the C implementation's of {@code git blame -M -C}.
	 *
	 * @param follow
	 *            enable following.
	 * @return {@code this}
	 */
	public virtual BlameCommand SetFollowFileRenames(bool follow) {
		followFileRenames = Boolean.ValueOf(follow);
		return this;
	}

	/*
	 * Configure the command to compute reverse blame (history of deletes).
	 *
	 * @param start
	 *            oldest commit to traverse from. The result file will be loaded
	 *            from this commit's tree.
	 * @param end
	 *            most recent commit to stop traversal at. Usually an active
	 *            branch tip, tag, or HEAD.
	 * @return {@code this}
	 * @throws java.io.IOException
	 *             the repository cannot be read.
	 */
	public virtual BlameCommand Reverse(AnyObjectId start, AnyObjectId end) {
		return Reverse(start, Collections.Singleton<ObjectId>(end.ToObjectId()));
	}

	/*
	 * Configure the generator to compute reverse blame (history of deletes).
	 *
	 * @param start
	 *            oldest commit to traverse from. The result file will be loaded
	 *            from this commit's tree.
	 * @param end
	 *            most recent commits to stop traversal at. Usually an active
	 *            branch tip, tag, or HEAD.
	 * @return {@code this}
	 * @throws java.io.IOException
	 *             the repository cannot be read.
	 */
	public virtual BlameCommand Reverse(AnyObjectId start, Collection<ObjectId> end) {
		startCommit = start.ToObjectId();
		reverseEndCommits = new ArrayList<ObjectId>(end);
		return this;
	}

	private Collection<ObjectId> ignoreRevs;

	/*
	 * Set revisions to ignore during blame.
	 *
	 * @param revs
	 *            collection of commit {@link org.eclipse.jgit.lib.ObjectId}s to
	 *            ignore.
	 * @return this command
	 * @since 7.8
	 */
	public virtual BlameCommand SetIgnoreRevs<T0_>(Collection<T0_> revs) where T0_ : ObjectId {
		this.ignoreRevs = Collections.ListOf<ObjectId>(revs);
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Generate a list of lines with information about when the lines were
	 * introduced into the file path.
	 */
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
