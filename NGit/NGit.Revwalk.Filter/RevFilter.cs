/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk.Filter;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;

/*
 * Selects interesting revisions during walking.
 * <p>
 * This is an abstract interface. Applications may implement a subclass, or use
 * one of the predefined implementations already available within this package.
 * Filters may be chained together using <code>AndRevFilter</code> and
 * <code>OrRevFilter</code> to create complex boolean expressions.
 * <p>
 * Applications should install the filter on a RevWalk by
 * {@link org.eclipse.jgit.revwalk.RevWalk#setRevFilter(RevFilter)} prior to
 * starting traversal.
 * <p>
 * Unless specifically noted otherwise a RevFilter implementation is not thread
 * safe and may not be shared by different RevWalk instances at the same time.
 * This restriction allows RevFilter implementations to cache state within their
 * instances during {@link #include(RevWalk, RevCommit)} if it is beneficial to
 * their implementation. Deep clones created by {@link #clone()} may be used to
 * construct a thread-safe copy of an existing filter.
 *
 * <p>
 * <b>Message filters:</b>
 * <ul>
 * <li>Author name/email:
 * {@link org.eclipse.jgit.revwalk.filter.AuthorRevFilter}</li>
 * <li>Committer name/email:
 * {@link org.eclipse.jgit.revwalk.filter.CommitterRevFilter}</li>
 * <li>Message body:
 * {@link org.eclipse.jgit.revwalk.filter.MessageRevFilter}</li>
 * </ul>
 *
 * <p>
 * <b>Merge filters:</b>
 * <ul>
 * <li>Skip all merges: {@link #NO_MERGES}.</li>
 * <li>Skip all non-merges: {@link #ONLY_MERGES}</li>
 * </ul>
 *
 * <p>
 * <b>Boolean modifiers:</b>
 * <ul>
 * <li>AND: {@link org.eclipse.jgit.revwalk.filter.AndRevFilter}</li>
 * <li>OR: {@link org.eclipse.jgit.revwalk.filter.OrRevFilter}</li>
 * <li>NOT: {@link org.eclipse.jgit.revwalk.filter.NotRevFilter}</li>
 * </ul>
 */
public abstract class RevFilter {
	/* Default filter that always returns true (thread safe). */
	public static readonly RevFilter ALL = new RevFilter.AllFilter();

	internal sealed class AllFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return true;
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		public override string ToString() {
			return "ALL";
			//$NON-NLS-1$
		}
	}

	/* Default filter that always returns false (thread safe). */
	public static readonly RevFilter NONE = new RevFilter.NoneFilter();

	internal sealed class NoneFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return false;
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		public override string ToString() {
			return "NONE";
			//$NON-NLS-1$
		}
	}

	/*
	 * Filter including only merge commits, excluding all commits with less than
	 * two parents (thread safe).
	 *
	 * @since 4.4
	 */
	public static readonly RevFilter ONLY_MERGES = new RevFilter.OnlyMergesFilter();

	internal sealed class OnlyMergesFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return c.GetParentCount() >= 2;
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		public override string ToString() {
			return "ONLY_MERGES";
			//$NON-NLS-1$
		}
	}

	/* Excludes commits with more than one parent (thread safe). */
	public static readonly RevFilter NO_MERGES = new RevFilter.NoMergesFilter();

	internal sealed class NoMergesFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return c.GetParentCount() < 2;
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		public override string ToString() {
			return "NO_MERGES";
			//$NON-NLS-1$
		}
	}

	/*
	 * Selects only merge bases of the starting points (thread safe).
	 * <p>
	 * This is a special case filter that cannot be combined with any other
	 * filter. Its include method always throws an exception as context
	 * information beyond the arguments is necessary to determine if the
	 * supplied commit is a merge base.
	 */
	public static readonly RevFilter MERGE_BASE = new RevFilter.MergeBaseFilter();

	internal sealed class MergeBaseFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			throw new System.NotSupportedException(JGitText.Get().cannotBeCombined);
		}

		public override RevFilter Clone() {
			return this;
		}

		public override bool RequiresCommitBody() {
			return false;
		}

		public override string ToString() {
			return "MERGE_BASE";
			//$NON-NLS-1$
		}
	}

	/*
	 * Create a new filter that does the opposite of this filter.
	 *
	 * @return a new filter that includes commits this filter rejects.
	 */
	public virtual RevFilter Negate() {
		return NotRevFilter.Create(this);
	}

	/*
	 * Whether the filter needs the commit body to be parsed.
	 *
	 * @return true if the filter needs the commit body to be parsed.
	 */
	public virtual bool RequiresCommitBody() {
		// Assume true to be backward compatible with prior behavior.
		return true;
	}

	/*
	 * Determine if the supplied commit should be included in results.
	 *
	 * @param walker
	 *            the active walker this filter is being invoked from within.
	 * @param cmit
	 *            the commit currently being tested. The commit has been parsed
	 *            and its body is available for inspection only if the filter
	 *            returns true from {@link #requiresCommitBody()}.
	 * @return true to include this commit in the results; false to have this
	 *         commit be omitted entirely from the results.
	 * @throws org.eclipse.jgit.errors.StopWalkException
	 *             the filter knows for certain that no additional commits can
	 *             ever match, and the current commit doesn't match either. The
	 *             walk is halted and no more results are provided.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             an object the filter needs to consult to determine its answer
	 *             does not exist in the Git repository the walker is operating
	 *             on. Filtering this commit is impossible without the object.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             an object the filter needed to consult was not of the
	 *             expected object type. This usually indicates a corrupt
	 *             repository, as an object link is referencing the wrong type.
	 * @throws java.io.IOException
	 *             a loose object or pack file could not be read to obtain data
	 *             necessary for the filter to make its decision.
	 */
	public abstract bool Include(RevWalk walker, RevCommit cmit);

	/*
	 * {@inheritDoc}
	 * <p>
	 * Clone this revision filter, including its parameters.
	 * <p>
	 * This is a deep clone. If this filter embeds objects or other filters it
	 * must also clone those, to ensure the instances do not share mutable data.
	 */
	public abstract RevFilter Clone();

	public override string ToString() {
		string n = this.GetType().GetName();
		int lastDot = n.LastIndexOfOrdinal('.');
		if (lastDot >= 0) {
			n = n.Substring(lastDot + 1);
		}
		return n.Replace('$', '.');
	}
}
