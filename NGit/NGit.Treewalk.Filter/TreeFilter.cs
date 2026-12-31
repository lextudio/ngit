/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk.Filter;

using Sharpen;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>Selects interesting tree entries during walking.</summary>
/// <remarks>
/// <para>
/// This is an abstract interface. Applications may implement a subclass, or use
/// one of the predefined implementations already available within this package.
/// </para><para>
/// Unless specifically noted otherwise a TreeFilter implementation is not thread
/// safe and may not be shared by different TreeWalk instances at the same time.
/// This restriction allows TreeFilter implementations to cache state within
/// their instances during <see cref="TreeFilter.Include"/> if it is beneficial to
/// their implementation. Deep clones created by <see cref="TreeFilter.Clone"/> may be used to
/// construct a thread-safe copy of an existing filter.
///
/// </para><para>
/// Path filters:
/// </para><list type="bullet">
/// <item><description>Matching pathname:
/// <see cref="PathFilter"/></description></item>
/// </list>
///
/// <para>
/// Difference filters:
/// </para><list type="bullet">
/// <item><description>Only select differences: <see cref="TreeFilter.AnyDiff"/>.</description></item>
/// </list>
///
/// <para>
/// Boolean modifiers:
/// </para><list type="bullet">
/// <item><description>AND: <see cref="AndTreeFilter"/></description></item>
/// <item><description>OR: <see cref="OrTreeFilter"/></description></item>
/// <item><description>NOT: <see cref="NotTreeFilter"/></description></item>
/// </list>
/// </remarks>
public abstract class TreeFilter {
	/// <summary>Selects all tree entries.</summary>
	[Sharpen.JavaName("ALL")] public static readonly TreeFilter All = new TreeFilter.AllFilter();

	internal sealed class AllFilter : TreeFilter {
		public override bool Include(TreeWalk walker) {
			return true;
		}

		public override bool ShouldBeRecursive() {
			return false;
		}

		public override TreeFilter Clone() {
			return this;
		}

		public override string ToString() {
			return "ALL";
			//$NON-NLS-1$
		}
	}

	/// <summary>Selects only tree entries which differ between at least 2 trees.</summary>
	/// <remarks>
	/// <para>
	/// This filter also prevents a TreeWalk from recursing into a subtree if all
	/// parent trees have the identical subtree at the same path. This
	/// dramatically improves walk performance as only the changed subtrees are
	/// entered into.
	/// </para><para>
	/// If this filter is applied to a walker with only one tree it behaves like
	/// <see cref="TreeFilter.All"/>, or as though the walker was matching a virtual empty tree
	/// against the single tree it was actually given. Applications may wish to
	/// treat such a difference as "all names added".
	/// </para><para>
	/// When comparing <see cref="WorkingTreeIterator"/> and <see cref="DirCacheIterator"/>
	/// applications should use <see cref="IndexDiffFilter"/>.</para>
	/// </remarks>
	[Sharpen.JavaName("ANY_DIFF")] public static readonly TreeFilter AnyDiff = new TreeFilter.AnyDiffFilter();

	internal sealed class AnyDiffFilter : TreeFilter {
		internal const int baseTree = 0;

		public override bool Include(TreeWalk walker) {
			int n = walker.TreeCount;
			if (n == 1) {
				return true;
			}
			int m = walker.GetRawMode(baseTree);
			for (int i = 1; i < n; i++) {
				if (walker.GetRawMode(i) != m || !walker.IdEqual(i, baseTree)) {
					return true;
				}
			}
			return false;
		}

		public override bool ShouldBeRecursive() {
			return false;
		}

		public override TreeFilter Clone() {
			return this;
		}

		public override string ToString() {
			return "ANY_DIFF";
			//$NON-NLS-1$
		}
	}

	/// <summary>Create a new filter that does the opposite of this filter.</summary>
	/// <returns>a new filter that includes tree entries this filter rejects.</returns>
	public virtual TreeFilter Negate() {
		return NotTreeFilter.Create(this);
	}

	/// <summary>Determine if the current entry is interesting to report.</summary>
	/// <param name="walker">the walker the filter needs to examine.</param>
	/// <returns>
	/// true if the current entry should be seen by the application;
	///         false to hide the entry.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// an object the filter needs to consult to determine its answer
	///             does not exist in the Git repository the walker is operating
	///             on. Filtering this current walker entry is impossible without
	///             the object.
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
	/// <remarks>
	/// This method is consulted for subtree entries even if
	/// <see cref="TreeWalk.IsRecursive"/> is enabled. The
	/// consultation allows the filter to bypass subtree recursion on a
	/// case-by-case basis, even when recursion is enabled at the application
	/// level.
	/// </remarks>
	public abstract bool Include(TreeWalk walker);

	/// <summary>Determine if the current entry is a parent, a match, or no match.</summary>
	/// <param name="walker">the walker the filter needs to examine.</param>
	/// <returns>
	/// -1 if the current entry is a parent of the filter but no exact
	///         match has been made; 0 if the current entry should be seen by the
	///         application; 1 if it should be hidden.
	/// </returns>
	/// <exception cref="MissingObjectException">as thrown by <see cref="TreeFilter.Include"/></exception>
	/// <exception cref="IncorrectObjectTypeException">as thrown by <see cref="TreeFilter.Include"/></exception>
	/// <exception cref="System.IO.IOException">as thrown by <see cref="TreeFilter.Include"/></exception>
	/// <remarks>
	/// This method extends the result returned by <see cref="TreeFilter.Include"/>
	/// with a third option (-1), splitting the value true. This gives the
	/// application a possibility to distinguish between an exact match and the
	/// case when a subtree to the current entry might be a match.
	/// </remarks>
	public virtual int MatchFilter(TreeWalk walker) {
		return Include(walker) ? 0 : 1;
	}

	/// <summary>Does this tree filter require a recursive walk to match everything?</summary>
	/// <returns>
	/// true if the filter would like to have the walker recurse into
	///         subtrees to make sure it matches everything correctly; false if
	///         the filter does not require entering subtrees.
	/// </returns>
	/// <remarks>
	/// If this tree filter is matching on full entry path names and its pattern
	/// is looking for a '/' then the filter would require a recursive TreeWalk
	/// to accurately make its decisions. The walker is not required to enable
	/// recursive behavior for any particular filter, this is only a hint.
	/// </remarks>
	public abstract bool ShouldBeRecursive();

	/// <summary>
	/// Return true if the tree entries within this commit require
	/// <see cref="TreeFilter.Include"/> to correctly determine whether they are
	/// interesting to report.
	/// </summary>
	/// <param name="c">the commit being considered by the TreeFilter.</param>
	/// <param name="rw">the RevWalk used in retrieving relevant commit data.</param>
	/// <param name="cpfUsed">
	/// if not null, it reports if the changedPathFilter was used in
	///            this method
	/// </param>
	/// <returns>
	/// True if the tree entries within c require
	///         <see cref="TreeFilter.Include"/>.
	/// </returns>
	/// <remarks>
	/// Otherwise, all tree entries within this commit are UNINTERESTING for this
	/// tree filter.
	/// </remarks>
	public virtual bool ShouldTreeWalk(RevCommit c, RevWalk rw, TreeFilter.MutableBoolean cpfUsed) {
		return true;
	}

	/// <summary>
	/// If this filter checks that a specific set of paths have all been
	/// modified, returns that set of paths to be checked against a changed path
	/// filter. Otherwise, returns empty.
	/// </summary>
	/// <value>a set of paths, or empty</value>
	/// <remarks>Deprecated. use <c>shouldTreeWalk</c> instead.</remarks>
	public virtual Optional<Set<byte[]>> PathsBestEffort => Optional.Empty<Set<byte[]>>();

	/// <summary>Clone this tree filter, including its parameters.</summary>
	/// <remarks>
	/// This is a deep clone. If this filter embeds objects or other filters it
	/// must also clone those, to ensure the instances do not share mutable data.
	/// </remarks>
	public abstract TreeFilter Clone();

	public override string ToString() {
		string n = this.GetType().GetName();
		int lastDot = n.LastIndexOfOrdinal('.');
		if (lastDot >= 0) {
			n = n.Substring(lastDot + 1);
		}
		return n.Replace('$', '.');
	}

	/// <summary>Mutable wrapper to return a boolean in a function parameter.</summary>
	public class MutableBoolean {
		internal bool value;

		/// <summary>Return the boolean value.</summary>
		/// <returns>The state of the internal boolean value.</returns>
		public virtual bool Get() {
			return value;
		}

		internal virtual void OrValue(bool v) {
			value = value || v;
		}

		/// <summary>Reset the boolean value.</summary>
		public virtual void Reset() {
			value = false;
		}
	}
}
