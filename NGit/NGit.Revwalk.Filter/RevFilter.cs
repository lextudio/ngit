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
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using StopWalkException = NGit.Errors.StopWalkException;

/// <summary>Selects interesting revisions during walking.</summary>
/// <remarks>
/// <para>
/// This is an abstract interface. Applications may implement a subclass, or use
/// one of the predefined implementations already available within this package.
/// Filters may be chained together using <c>AndRevFilter</c> and
/// <c>OrRevFilter</c> to create complex boolean expressions.
/// </para><para>
/// Applications should install the filter on a RevWalk by
/// <see cref="RevWalk.RevFilter"/> prior to
/// starting traversal.
/// </para><para>
/// Unless specifically noted otherwise a RevFilter implementation is not thread
/// safe and may not be shared by different RevWalk instances at the same time.
/// This restriction allows RevFilter implementations to cache state within their
/// instances during <see cref="RevFilter.Include"/> if it is beneficial to
/// their implementation. Deep clones created by <see cref="RevFilter.Clone"/> may be used to
/// construct a thread-safe copy of an existing filter.
///
/// </para><para>
/// Message filters:
/// </para><list type="bullet">
/// <item><description>Author name/email:
/// <see cref="AuthorRevFilter"/></description></item>
/// <item><description>Committer name/email:
/// <see cref="CommitterRevFilter"/></description></item>
/// <item><description>Message body:
/// <see cref="MessageRevFilter"/></description></item>
/// </list>
///
/// <para>
/// Merge filters:
/// </para><list type="bullet">
/// <item><description>Skip all merges: <see cref="RevFilter.NoMerges"/>.</description></item>
/// <item><description>Skip all non-merges: <see cref="RevFilter.OnlyMerges"/></description></item>
/// </list>
///
/// <para>
/// Boolean modifiers:
/// </para><list type="bullet">
/// <item><description>AND: <see cref="AndRevFilter"/></description></item>
/// <item><description>OR: <see cref="OrRevFilter"/></description></item>
/// <item><description>NOT: <see cref="NotRevFilter"/></description></item>
/// </list>
/// </remarks>
public abstract class RevFilter {
	/// <summary>Default filter that always returns true (thread safe).</summary>
	[Sharpen.JavaName("ALL")] public static readonly RevFilter All = new RevFilter.AllFilter();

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

	/// <summary>Default filter that always returns false (thread safe).</summary>
	[Sharpen.JavaName("NONE")] public static readonly RevFilter None = new RevFilter.NoneFilter();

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

	/// <summary>
	/// Filter including only merge commits, excluding all commits with less than
	/// two parents (thread safe).
	/// </summary>
	[Sharpen.JavaName("ONLY_MERGES")] public static readonly RevFilter OnlyMerges = new RevFilter.OnlyMergesFilter();

	internal sealed class OnlyMergesFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return c.ParentCount >= 2;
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

	/// <summary>Excludes commits with more than one parent (thread safe).</summary>
	[Sharpen.JavaName("NO_MERGES")] public static readonly RevFilter NoMerges = new RevFilter.NoMergesFilter();

	internal sealed class NoMergesFilter : RevFilter {
		public override bool Include(RevWalk walker, RevCommit c) {
			return c.ParentCount < 2;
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

	/// <summary>Selects only merge bases of the starting points (thread safe).</summary>
	/// <remarks>
	/// This is a special case filter that cannot be combined with any other
	/// filter. Its include method always throws an exception as context
	/// information beyond the arguments is necessary to determine if the
	/// supplied commit is a merge base.
	/// </remarks>
	[Sharpen.JavaName("MERGE_BASE")] public static readonly RevFilter MergeBase = new RevFilter.MergeBaseFilter();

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

	/// <summary>Create a new filter that does the opposite of this filter.</summary>
	/// <returns>a new filter that includes commits this filter rejects.</returns>
	public virtual RevFilter Negate() {
		return NotRevFilter.Create(this);
	}

	/// <summary>Whether the filter needs the commit body to be parsed.</summary>
	/// <returns>true if the filter needs the commit body to be parsed.</returns>
	public virtual bool RequiresCommitBody() {
		// Assume true to be backward compatible with prior behavior.
		return true;
	}

	/// <summary>Determine if the supplied commit should be included in results.</summary>
	/// <param name="walker">the active walker this filter is being invoked from within.</param>
	/// <param name="cmit">
	/// the commit currently being tested. The commit has been parsed
	///            and its body is available for inspection only if the filter
	///            returns true from <see cref="RevFilter.RequiresCommitBody"/>.
	/// </param>
	/// <returns>
	/// true to include this commit in the results; false to have this
	///         commit be omitted entirely from the results.
	/// </returns>
	/// <exception cref="StopWalkException">
	/// the filter knows for certain that no additional commits can
	///             ever match, and the current commit doesn't match either. The
	///             walk is halted and no more results are provided.
	/// </exception>
	/// <exception cref="MissingObjectException">
	/// an object the filter needs to consult to determine its answer
	///             does not exist in the Git repository the walker is operating
	///             on. Filtering this commit is impossible without the object.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// an object the filter needed to consult was not of the
	///             expected object type. This usually indicates a corrupt
	///             repository, as an object link is referencing the wrong type.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// a loose object or pack file could not be read to obtain data
	///             necessary for the filter to make its decision.
	/// </exception>
	public abstract bool Include(RevWalk walker, RevCommit cmit);

	/// <summary>Clone this revision filter, including its parameters.</summary>
	/// <remarks>
	/// This is a deep clone. If this filter embeds objects or other filters it
	/// must also clone those, to ensure the instances do not share mutable data.
	/// </remarks>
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
