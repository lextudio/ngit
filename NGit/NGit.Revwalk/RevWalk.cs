/*
 * Copyright (C) 2007, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2014, Gustaf Lundh <gustaf.lundh@sonymobile.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revwalk;

using Sharpen;
using AndRevFilter = NGit.Revwalk.Filter.AndRevFilter;
using AnyObjectId = NGit.AnyObjectId;
using CancelledException = NGit.Errors.CancelledException;
using Constants = NGit.Constants;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using OrRevFilter = NGit.Revwalk.Filter.OrRevFilter;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using References = NGit.Util.References;
using Repository = NGit.Repository;
using RevWalkException = NGit.Errors.RevWalkException;
using SystemReader = NGit.Util.SystemReader;

/// <summary>Walks a commit graph and produces the matching commits in order.</summary>
/// <remarks>
/// <para>
/// A RevWalk instance can only be used once to generate results. Running a
/// second time requires creating a new RevWalk instance, or invoking
/// <see cref="RevWalk.Reset"/> before starting again. Resetting an existing instance may be
/// faster for some applications as commit body parsing can be avoided on the
/// later invocations.
/// </para><para>
/// RevWalk instances are not thread-safe. Applications must either restrict
/// usage of a RevWalk instance to a single thread, or implement their own
/// synchronization at a higher level.
/// </para><para>
/// Multiple simultaneous RevWalk instances per
/// <see cref="Repository"/> are permitted, even from concurrent
/// threads. Equality of <see cref="RevCommit"/>s from two
/// different RevWalk instances is never true, even if their
/// <see cref="ObjectId"/>s are equal (and thus they describe the
/// same commit).
/// </para><para>
/// The offered iterator is over the list of RevCommits described by the
/// configuration of this instance. Applications should restrict themselves to
/// using either the provided Iterator or <see cref="RevWalk.Next"/>, but never use both on
/// the same RevWalk at the same time. The Iterator may buffer RevCommits, while
/// <see cref="RevWalk.Next"/> does not.</para>
/// </remarks>
public class RevWalk : Iterable<RevCommit>, AutoCloseable {
	[Sharpen.JavaName("MB")] private const int Mb = 1 << 20;

	/// <summary>Set on objects whose important header data has been loaded.</summary>
	/// <remarks>
	/// <para>
	/// For a RevCommit this indicates we have pulled apart the tree and parent
	/// references from the raw bytes available in the repository and translated
	/// those to our own local RevTree and RevCommit instances. The raw buffer is
	/// also available for message and other header filtering.
	/// </para><para>
	/// For a RevTag this indicates we have pulled part the tag references to
	/// find out who the tag refers to, and what that object's type is.</para>
	/// </remarks>
	[Sharpen.JavaName("PARSED")] internal const int Parsed = 1 << 0;

	/// <summary>Set on RevCommit instances added to our <c>pending</c> queue.</summary>
	/// <remarks>
	/// We use this flag to avoid adding the same commit instance twice to our
	/// queue, especially if we reached it by more than one path.
	/// </remarks>
	[Sharpen.JavaName("SEEN")] internal const int Seen = 1 << 1;

	/// <summary>Set on RevCommit instances the caller does not want output.</summary>
	/// <remarks>
	/// We flag commits as uninteresting if the caller does not want commits
	/// reachable from a commit given to <see cref="RevWalk.MarkUninteresting"/>.
	/// This flag is always carried into the commit's parents and is a key part
	/// of the "rev-list B --not A" feature; A is marked UNINTERESTING.
	/// </remarks>
	[Sharpen.JavaName("UNINTERESTING")] internal const int Uninteresting = 1 << 2;

	/// <summary>Set on a RevCommit that can collapse out of the history.</summary>
	/// <seealso cref="RewriteGenerator"/>
	/// <remarks>
	/// If the <c>treeFilter</c> concluded that this commit matches his
	/// parents' for all of the paths that the filter is interested in then we
	/// mark the commit REWRITE. Later we can rewrite the parents of a REWRITE
	/// child to remove chains of REWRITE commits before we produce the child to
	/// the application.
	/// </remarks>
	[Sharpen.JavaName("REWRITE")] internal const int Rewrite = 1 << 3;

	/// <summary>Temporary mark for use within generators or filters.</summary>
	/// <remarks>
	/// This mark is only for local use within a single scope. If someone sets
	/// the mark they must unset it before any other code can see the mark.
	/// </remarks>
	[Sharpen.JavaName("TEMP_MARK")] internal const int TempMark = 1 << 4;

	/// <summary>Temporary mark for use within <see cref="TopoSortGenerator"/>.</summary>
	/// <remarks>
	/// This mark indicates the commit could not produce when it wanted to, as at
	/// least one child was behind it. Commits with this flag are delayed until
	/// all children have been output first.
	/// </remarks>
	[Sharpen.JavaName("TOPO_DELAY")] internal const int TopoDelay = 1 << 5;

	/// <summary>Temporary mark for use within <see cref="TopoNonIntermixSortGenerator"/>.</summary>
	/// <remarks>
	/// This mark indicates the commit has been queued for emission in
	/// <see cref="TopoSortGenerator"/> and can be produced. This mark is removed when
	/// the commit has been produced.
	/// </remarks>
	[Sharpen.JavaName("TOPO_QUEUED")] internal const int TopoQueued = 1 << 6;

	/// <summary>Set on a RevCommit when a <see cref="TreeRevFilter"/> has been applied.</summary>
	/// <seealso cref="TreeRevFilter"/>
	/// <seealso cref="RewriteGenerator"/>
	/// <remarks>
	/// This flag is processed by the <see cref="RewriteGenerator"/> to check if a
	/// <see cref="TreeRevFilter"/> has been applied.
	/// </remarks>
	[Sharpen.JavaName("TREE_REV_FILTER_APPLIED")] internal const int TreeRevFilterApplied = 1 << 7;

	/// <summary>Set on a RevObject marked for being unshallowed.</summary>
	/// <seealso cref="DepthGenerator"/>
	/// <remarks>
	/// This flag is used by the RevWalk's generators for keeping track
	/// that some objects have been marked uninteresting, however, they
	/// need to allow the navigation to continue for managing the unshallow
	/// of a shallow clone.
	/// </remarks>
	[Sharpen.JavaName("UNSHALLOW")] internal const int Unshallow = 1 << 8;

	/// <summary>Number of flag bits we keep internal for our own use. See above flags.</summary>
	[Sharpen.JavaName("RESERVED_FLAGS")] internal const int ReservedFlags = 9;

	[Sharpen.JavaName("APP_FLAGS")] internal const int AppFlags = -1 & ~((1 << ReservedFlags) - 1);

	internal readonly global::NGit.ObjectReader reader;

	private readonly bool closeReader;

	internal readonly MutableObjectId idBuffer;

	internal global::NGit.ObjectIdOwnerMap<RevObject> objects;

	internal int freeFlags = AppFlags;

	private int delayFreeFlags;

	private int retainOnReset;

	internal int carryFlags = Uninteresting;

	internal readonly ArrayList<RevCommit> roots;

	internal AbstractRevQueue queue;

	internal Generator pending;

	private readonly EnumSet<global::NGit.Revwalk.RevSort> sorting;

	private global::NGit.Revwalk.Filter.RevFilter filter;

	private global::NGit.Treewalk.Filter.TreeFilter treeFilter;

	private global::NGit.Internal.Storage.Commitgraph.CommitGraph commitGraph;

	private bool retainBody = true;

	private bool rewriteParents = true;

	private bool firstParent;

	private RevWalk.RevFilterStats revFilterStats;

	internal bool shallowCommitsInitialized;

	private ProgressMonitor monitor = NullProgressMonitor.Instance;

	internal class GetMergedIntoStrategy : Sharpen.Enum {
		[Sharpen.JavaName("RETURN_ON_FIRST_FOUND")] public static readonly GetMergedIntoStrategy ReturnOnFirstFound = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("RETURN_ON_FIRST_FOUND", 0);

		[Sharpen.JavaName("RETURN_ON_FIRST_NOT_FOUND")] public static readonly GetMergedIntoStrategy ReturnOnFirstNotFound = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("RETURN_ON_FIRST_NOT_FOUND", 1);

		[Sharpen.JavaName("EVALUATE_ALL")] public static readonly GetMergedIntoStrategy EvaluateAll = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("EVALUATE_ALL", 2);

		private static readonly GetMergedIntoStrategy[] values_ = { ReturnOnFirstFound, ReturnOnFirstNotFound, EvaluateAll };

		public static GetMergedIntoStrategy[] Values() {
			return (GetMergedIntoStrategy[])values_.Clone();
		}

		public static GetMergedIntoStrategy ValueOf(string name) {
			return (GetMergedIntoStrategy)Sharpen.Enum.ValueOf(typeof(GetMergedIntoStrategy), name);
		}
	}

	/// <summary>Create a new revision walker for a given repository.</summary>
	/// <param name="repo">
	/// the repository the walker will obtain data from. An
	///            ObjectReader will be created by the walker, and will be closed
	///            when the walker is closed.
	/// </param>
	public RevWalk(Repository repo) : this(repo.NewObjectReader(), true) {
	}

	/// <summary>Create a new revision walker for a given repository.</summary>
	/// <param name="or">
	/// the reader the walker will obtain data from. The reader is not
	///            closed when the walker is closed (but is closed by
	///            <see cref="RevWalk.DoDispose"/>.
	/// </param>
	public RevWalk(global::NGit.ObjectReader or) : this(or, false) {
	}

	internal RevWalk(global::NGit.ObjectReader or, bool closeReader) {
		reader = or;
		idBuffer = new MutableObjectId();
		objects = new global::NGit.ObjectIdOwnerMap<RevObject>();
		roots = new ArrayList<RevCommit>();
		queue = NewDateRevQueue(false);
		pending = new StartGenerator(this);
		sorting = EnumSet.Of<global::NGit.Revwalk.RevSort>(global::NGit.Revwalk.RevSort.None);
		filter = global::NGit.Revwalk.Filter.RevFilter.All;
		treeFilter = global::NGit.Treewalk.Filter.TreeFilter.All;
		this.closeReader = closeReader;
		commitGraph = null;
		revFilterStats = new RevWalk.RevFilterStats();
	}

	internal static AbstractRevQueue NewDateRevQueue(bool firstParent) {
		if (UsePriorityQueue()) {
			return new DateRevPriorityQueue(firstParent);
		}
		return new DateRevQueue(firstParent);
	}

	internal static DateRevQueue NewDateRevQueue(Generator g) {
		if (UsePriorityQueue()) {
			return new DateRevPriorityQueue(g);
		}
		return new DateRevQueue(g);
	}

	private static bool UsePriorityQueue() {
		return Boolean.ParseBoolean(SystemReader.GetInstance().GetProperty("REVWALK_USE_PRIORITY_QUEUE"));
		//$NON-NLS-1$
	}

	/// <summary>Get the reader this walker is using to load objects.</summary>
	/// <value>the reader this walker is using to load objects.</value>
	public virtual global::NGit.ObjectReader ObjectReader => reader;

	/// <summary>Release any resources used by this walker's reader.</summary>
	/// <remarks>
	/// A walker that has been released can be used again, but may need to be
	/// released after the subsequent usage.
	/// </remarks>
	public virtual void Close() {
		if (closeReader) {
			reader.Close();
		}
	}

	/// <summary>Mark a commit to start graph traversal from.</summary>
	/// <param name="c">
	/// the commit to start traversing from. The commit passed must be
	///            from this same revision walker.
	/// </param>
	/// <exception cref="MissingObjectException">
	/// the commit supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// Callers are encouraged to use <see cref="RevWalk.ParseCommit"/> to obtain
	/// the commit reference, rather than <see cref="RevWalk.LookupCommit"/>, as
	/// this method requires the commit to be parsed before it can be added as a
	/// root for the traversal.
	/// </para><para>
	/// The method will automatically parse an unparsed commit, but error
	/// handling may be more difficult for the application to explain why a
	/// RevCommit is not actually a commit. The object pool of this walker would
	/// also be 'poisoned' by the non-commit RevCommit.</para>
	/// </remarks>
	public virtual void MarkStart(RevCommit c) {
		if ((c.flags & Seen) != 0) {
			return;
		}
		if ((c.flags & Parsed) == 0) {
			c.ParseHeaders(this);
		}
		c.flags |= Seen;
		roots.Add(c);
		queue.Add(c);
	}

	/// <summary>Mark commits to start graph traversal from.</summary>
	/// <param name="list">
	/// commits to start traversing from. The commits passed must be
	///            from this same revision walker.
	/// </param>
	/// <exception cref="MissingObjectException">
	/// one of the commits supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual void MarkStart(Collection<RevCommit> list) {
		foreach (RevCommit c in list) {
			MarkStart(c);
		}
	}

	/// <summary>Mark a commit to not produce in the output.</summary>
	/// <param name="c">
	/// the commit to start traversing from. The commit passed must be
	///            from this same revision walker.
	/// </param>
	/// <exception cref="MissingObjectException">
	/// the commit supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// Uninteresting commits denote not just themselves but also their entire
	/// ancestry chain, back until the merge base of an uninteresting commit and
	/// an otherwise interesting commit.
	/// </para><para>
	/// Callers are encouraged to use <see cref="RevWalk.ParseCommit"/> to obtain
	/// the commit reference, rather than <see cref="RevWalk.LookupCommit"/>, as
	/// this method requires the commit to be parsed before it can be added as a
	/// root for the traversal.
	/// </para><para>
	/// The method will automatically parse an unparsed commit, but error
	/// handling may be more difficult for the application to explain why a
	/// RevCommit is not actually a commit. The object pool of this walker would
	/// also be 'poisoned' by the non-commit RevCommit.</para>
	/// </remarks>
	public virtual void MarkUninteresting(RevCommit c) {
		c.flags |= Uninteresting;
		CarryFlagsImpl(c);
		MarkStart(c);
	}

	/// <summary>Determine if a commit is reachable from another commit.</summary>
	/// <param name="base">commit the caller thinks is reachable from <c>tip</c>.</param>
	/// <param name="tip">
	/// commit to start iteration from, and which is most likely a
	///            descendant (child) of <c>base</c>.
	/// </param>
	/// <returns>
	/// true if there is a path directly from <c>tip</c> to
	///         <c>base</c> (and thus <c>base</c> is fully merged
	///         into <c>tip</c>); false otherwise.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// one or more of the next commit's parents are not available
	///             from the object database, but were thought to be candidates
	///             for traversal. This usually indicates a broken link.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// one or more of the next commit's parents are not actually
	///             commit objects.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// <para>
	/// A commit <c>base</c> is an ancestor of <c>tip</c> if we can
	/// find a path of commits that leads from <c>tip</c> and ends at
	/// <c>base</c>.
	/// </para><para>
	/// This utility function resets the walker, inserts the two supplied
	/// commits, and then executes a walk until an answer can be obtained.
	/// Currently allocated RevFlags that have been added to RevCommit instances
	/// will be retained through the reset.</para>
	/// </remarks>
	public virtual bool IsMergedInto(RevCommit @base, RevCommit tip) {
		global::NGit.Revwalk.Filter.RevFilter oldRF = filter;
		global::NGit.Treewalk.Filter.TreeFilter oldTF = treeFilter;
		try {
			FinishDelayedFreeFlags();
			Reset(~freeFlags & AppFlags);
			filter = global::NGit.Revwalk.Filter.RevFilter.MergeBase;
			treeFilter = global::NGit.Treewalk.Filter.TreeFilter.All;
			MarkStart(tip);
			MarkStart(@base);
			RevCommit mergeBase;
			while ((mergeBase = Next()) != null) {
				if (References.IsSameObject<RevCommit>(mergeBase, @base)) {
					return true;
				}
			}
			return false;
		}
		finally {
			filter = oldRF;
			treeFilter = oldTF;
		}
	}

	/// <summary>Determine the Refs into which a commit is merged.</summary>
	/// <param name="commit">commit the caller thinks is reachable from <c>refs</c>.</param>
	/// <param name="refs">
	/// refs to start iteration from, and which is most likely a
	///            descendant (child) of <c>commit</c>.
	/// </param>
	/// <returns>list of refs that are reachable from <c>commit</c>.</returns>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// A commit is merged into a ref if we can find a path of commits that leads
	/// from that specific ref and ends at <c>commit</c>.
	/// </remarks>
	public virtual List<Ref> GetMergedInto(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, NullProgressMonitor.Instance);
	}

	/// <summary>Determine the Refs into which a commit is merged.</summary>
	/// <param name="commit">commit the caller thinks is reachable from <c>refs</c>.</param>
	/// <param name="refs">
	/// refs to start iteration from, and which is most likely a
	///            descendant (child) of <c>commit</c>.
	/// </param>
	/// <param name="monitor">the callback for progress and cancellation</param>
	/// <returns>list of refs that are reachable from <c>commit</c>.</returns>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// A commit is merged into a ref if we can find a path of commits that leads
	/// from that specific ref and ends at <c>commit</c>.
	/// </remarks>
	public virtual List<Ref> GetMergedInto(RevCommit commit, Collection<Ref> refs, ProgressMonitor monitor) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.EvaluateAll, monitor);
	}

	/// <summary>
	/// Determine if a <c>commit</c> is merged into any of the given
	/// <c>refs</c>.
	/// </summary>
	/// <param name="commit">commit the caller thinks is reachable from <c>refs</c>.</param>
	/// <param name="refs">
	/// refs to start iteration from, and which is most likely a
	///            descendant (child) of <c>commit</c>.
	/// </param>
	/// <returns>true if commit is merged into any of the refs; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual bool IsMergedIntoAny(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.ReturnOnFirstFound, NullProgressMonitor.Instance).Size() > 0;
	}

	/// <summary>
	/// Determine if a <c>commit</c> is merged into any of the given
	/// <c>revs</c>.
	/// </summary>
	/// <param name="commit">commit the caller thinks is reachable from <c>revs</c>.</param>
	/// <param name="revs">
	/// commits to start iteration from, and which is most likely a
	///            descendant (child) of <c>commit</c>.
	/// </param>
	/// <returns>true if commit is merged into any of the revs; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual bool IsMergedIntoAnyCommit(RevCommit commit, Collection<RevCommit> revs) {
		return GetCommitsMergedInto(commit, revs, RevWalk.GetMergedIntoStrategy.ReturnOnFirstFound, NullProgressMonitor.Instance).Size() > 0;
	}

	/// <summary>
	/// Determine if a <c>commit</c> is merged into all of the given
	/// <c>refs</c>.
	/// </summary>
	/// <param name="commit">commit the caller thinks is reachable from <c>refs</c>.</param>
	/// <param name="refs">
	/// refs to start iteration from, and which is most likely a
	///            descendant (child) of <c>commit</c>.
	/// </param>
	/// <returns>true if commit is merged into all of the refs; false otherwise.</returns>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual bool IsMergedIntoAll(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.ReturnOnFirstNotFound, NullProgressMonitor.Instance).Size() == refs.Size();
	}

	private List<Ref> GetMergedInto(RevCommit needle, Collection<Ref> haystacks, Sharpen.Enum returnStrategy, ProgressMonitor monitor) {
		Map<RevCommit, List<Ref>> refsByCommit = new HashMap<RevCommit, List<Ref>>();
		foreach (Ref r in haystacks) {
			RevObject o = Peel(ParseAny(r.ObjectId));
			if (!(o is RevCommit)) {
				continue;
			}
			refsByCommit.ComputeIfAbsent((RevCommit)o, new FunctionLambda<RevCommit, List<Ref>>((c) => new ArrayList<Ref>())).Add(r);
		}
		monitor.Update(1);
		List<Ref> result = new ArrayList<Ref>();
		foreach (RevCommit c in GetCommitsMergedInto(needle, refsByCommit.KeySet(), returnStrategy, monitor)) {
			result.AddAll(refsByCommit.Get(c));
		}
		return result;
	}

	private Set<RevCommit> GetCommitsMergedInto(RevCommit needle, Collection<RevCommit> haystacks, Sharpen.Enum returnStrategy, ProgressMonitor monitor) {
		Set<RevCommit> result = new HashSet<RevCommit>();
		List<RevCommit> uninteresting = new ArrayList<RevCommit>();
		List<RevCommit> marked = new ArrayList<RevCommit>();
		global::NGit.Revwalk.Filter.RevFilter oldRF = filter;
		global::NGit.Treewalk.Filter.TreeFilter oldTF = treeFilter;
		try {
			FinishDelayedFreeFlags();
			Reset(~freeFlags & AppFlags);
			filter = global::NGit.Revwalk.Filter.RevFilter.All;
			treeFilter = global::NGit.Treewalk.Filter.TreeFilter.All;
			// Make sure commit is parsed from commit-graph
			if ((needle.flags & Parsed) == 0) {
				needle.ParseHeaders(this);
			}
			int cutoff = needle.Generation;
			foreach (RevCommit c in haystacks) {
				if (monitor.IsCancelled) {
					return result;
				}
				monitor.Update(1);
				Reset(Uninteresting | TempMark);
				MarkStart(c);
				bool commitFound = false;
				RevCommit next;
				while ((next = Next()) != null && !monitor.IsCancelled) {
					if (next.Generation < cutoff) {
						MarkUninteresting(next);
						uninteresting.Add(next);
					}
					if (References.IsSameObject<RevCommit>(next, needle) || (next.flags & TempMark) != 0) {
						result.Add(c);
						if ((object)returnStrategy == (object)RevWalk.GetMergedIntoStrategy.ReturnOnFirstFound) {
							return result;
						}
						commitFound = true;
						c.flags |= TempMark;
						marked.Add(c);
						break;
					}
				}
				if (!commitFound) {
					MarkUninteresting(c);
					uninteresting.Add(c);
					if ((object)returnStrategy == (object)RevWalk.GetMergedIntoStrategy.ReturnOnFirstNotFound) {
						return result;
					}
				}
			}
		}
		finally {
			roots.AddAll(uninteresting);
			filter = oldRF;
			treeFilter = oldTF;
			foreach (RevCommit c in marked) {
				c.flags &= ~TempMark;
			}
		}
		return result;
	}

	/// <summary>Pop the next most recent commit.</summary>
	/// <returns>next most recent commit; null if traversal is over.</returns>
	/// <exception cref="MissingObjectException">
	/// one or more of the next commit's parents are not available
	///             from the object database, but were thought to be candidates
	///             for traversal. This usually indicates a broken link.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// one or more of the next commit's parents are not actually
	///             commit objects.
	/// </exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual RevCommit Next() {
		CheckCancelled();
		return pending.Next();
	}

	/// <summary>Set a progress monitor to cooperatively cancel this walk.</summary>
	/// <param name="monitor">
	/// monitor to poll for cancellation, or <c>null</c> to stop
	///            checking for cancellation.
	/// </param>
	/// <remarks>
	/// The walk periodically checks <see cref="ProgressMonitor.IsCancelled"/>
	/// during traversal and aborts with a
	/// <see cref="CancelledException"/> once the monitor
	/// reports cancellation.
	/// </remarks>
	public virtual void SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor == null ? NullProgressMonitor.Instance : monitor;
	}

	/// <summary>Check whether this walk has been cooperatively cancelled.</summary>
	/// <exception cref="CancelledException">
	/// if the configured <see cref="ProgressMonitor"/> reports
	///             cancellation, or if the current thread was interrupted.
	/// </exception>
	internal virtual void CheckCancelled() {
		if (monitor.IsCancelled || Thread.CurrentThread().IsInterrupted()) {
			throw new CancelledException(JGitText.Get().operationCanceled);
		}
	}

	/// <summary>Obtain the sort types applied to the commits returned.</summary>
	/// <value>
	/// the sorting strategies employed. At least one strategy is always
	///         used, but that strategy may be
	///         <see cref="global::NGit.Revwalk.RevSort.None"/>.
	/// </value>
	public virtual EnumSet<global::NGit.Revwalk.RevSort> RevSort => sorting.Clone();

	/// <summary>Check whether the provided sorting strategy is enabled.</summary>
	/// <param name="sort">a sorting strategy to look for.</param>
	/// <returns>true if this strategy is enabled, false otherwise</returns>
	public virtual bool HasRevSort(global::NGit.Revwalk.RevSort sort) {
		return sorting.Contains(sort);
	}

	/// <summary>Select a single sorting strategy for the returned commits.</summary>
	/// <param name="s">a sorting strategy to enable.</param>
	/// <remarks>
	/// Disables all sorting strategies, then enables only the single strategy
	/// supplied by the caller.
	/// </remarks>
	public virtual void Sort(global::NGit.Revwalk.RevSort s) {
		AssertNotStarted();
		sorting.Clear();
		sorting.Add(s);
	}

	/// <summary>Add or remove a sorting strategy for the returned commits.</summary>
	/// <param name="s">a sorting strategy to enable or disable.</param>
	/// <param name="use">
	/// true if this strategy should be used, false if it should be
	///            removed.
	/// </param>
	/// <remarks>
	/// Multiple strategies can be applied at once, in which case some strategies
	/// may take precedence over others. As an example,
	/// <see cref="global::NGit.Revwalk.RevSort.Topo"/> must take precedence over
	/// <see cref="global::NGit.Revwalk.RevSort.CommitTimeDesc"/>, otherwise it
	/// cannot enforce its ordering.
	/// </remarks>
	public virtual void Sort(global::NGit.Revwalk.RevSort s, bool use) {
		AssertNotStarted();
		if (use) {
			sorting.Add(s);
		}
		else {
			sorting.Remove(s);
		}
		if (sorting.Size() > 1) {
			sorting.Remove(global::NGit.Revwalk.RevSort.None);
		}
		else if (sorting.IsEmpty()) {
			sorting.Add(global::NGit.Revwalk.RevSort.None);
		}
	}

	/// <summary>Get the currently configured commit filter.</summary>
	/// <value>the current filter. Never null as a filter is always needed.</value>
	public virtual global::NGit.Revwalk.Filter.RevFilter RevFilter {
		get {
			return filter;
		}
		set {
			AssertNotStarted();
			filter = value != null ? value : global::NGit.Revwalk.Filter.RevFilter.All;
		}
	}

	/// <summary>Get the tree filter used to simplify commits by modified paths.</summary>
	/// <value>
	/// the current filter. Never null as a filter is always needed. If
	///         no filter is being applied
	///         <see cref="global::NGit.Treewalk.Filter.TreeFilter.All"/> is
	///         returned.
	/// </value>
	public virtual global::NGit.Treewalk.Filter.TreeFilter TreeFilter {
		get {
			return treeFilter;
		}
		set {
			AssertNotStarted();
			treeFilter = value != null ? value : global::NGit.Treewalk.Filter.TreeFilter.All;
		}
	}

	/// <summary>Set whether to rewrite parent pointers when filtering by modified paths.</summary>
	/// <param name="rewrite">whether to rewrite parents; defaults to true.</param>
	/// <remarks>
	/// <para>
	/// By default, when <see cref="RevWalk.TreeFilter"/> is called with non-
	/// null and non-<see cref="global::NGit.Treewalk.Filter.TreeFilter.All"/>
	/// filter, commits will have their ancestry simplified and parents rewritten
	/// to hide commits that do not match the filter.
	/// </para><para>
	/// This behavior can be bypassed by passing false to this method.</para>
	/// </remarks>
	public virtual void SetRewriteParents(bool rewrite) {
		rewriteParents = rewrite;
	}

	internal virtual bool RewriteParents => rewriteParents;

	/// <summary>Get stats recorded within the RevFilter used in the RevWalk.</summary>
	/// <returns><see cref="RevWalk.RevFilterStats"/> with stats recorded by RevFilters.</returns>
	public virtual RevWalk.RevFilterStats GetRevFilterStats() {
		return revFilterStats;
	}

	/// <summary>Should the body of a commit or tag be retained after parsing its headers?</summary>
	/// <value>true if the body should be retained; false it is discarded.</value>
	/// <remarks>
	/// <para>
	/// Usually the body is always retained, but some application code might not
	/// care and would prefer to discard the body of a commit as early as
	/// possible, to reduce memory usage.
	/// </para><para>
	/// True by default on <see cref="RevWalk"/> and false by
	/// default for <see cref="ObjectWalk"/>.</para>
	/// </remarks>
	public virtual bool RetainBody {
		get {
			return retainBody;
		}
		set {
			retainBody = value;
		}
	}

	/// <summary>Whether only first-parent links should be followed when walking</summary>
	/// <value>whether only first-parent links should be followed when walking.</value>
	public virtual bool IsFirstParent {
		get {
			return firstParent;
		}
		set {
			AssertNotStarted();
			AssertNoCommitsMarkedStart();
			firstParent = value;
			queue = NewDateRevQueue(firstParent);
			pending = new StartGenerator(this);
		}
	}

	/// <summary>Locate a reference to a blob without loading it.</summary>
	/// <param name="id">name of the blob object.</param>
	/// <returns>reference to the blob object. Never null.</returns>
	/// <remarks>
	/// The blob may or may not exist in the repository. It is impossible to tell
	/// from this method's return value.
	/// </remarks>
	public virtual RevBlob LookupBlob(AnyObjectId id) {
		RevBlob c = (RevBlob)objects.Get(id);
		if (c == null) {
			c = new RevBlob(id);
			objects.Add<RevBlob>(c);
		}
		return c;
	}

	/// <summary>Locate a reference to a tree without loading it.</summary>
	/// <param name="id">name of the tree object.</param>
	/// <returns>reference to the tree object. Never null.</returns>
	/// <remarks>
	/// The tree may or may not exist in the repository. It is impossible to tell
	/// from this method's return value.
	/// </remarks>
	public virtual RevTree LookupTree(AnyObjectId id) {
		RevTree c = (RevTree)objects.Get(id);
		if (c == null) {
			c = new RevTree(id);
			objects.Add<RevTree>(c);
		}
		return c;
	}

	/// <summary>Locate a reference to a commit without loading it.</summary>
	/// <param name="id">name of the commit object.</param>
	/// <returns>reference to the commit object. Never null.</returns>
	/// <remarks>
	/// <para>
	/// The commit may or may not exist in the repository. It is impossible to
	/// tell from this method's return value.
	/// </para><para>
	/// See <see cref="RevWalk.ParseHeaders"/> and <see cref="RevWalk.ParseBody"/>
	/// for loading contents.</para>
	/// </remarks>
	public virtual RevCommit LookupCommit(AnyObjectId id) {
		RevCommit c = (RevCommit)objects.Get(id);
		if (c == null) {
			c = CreateCommit(id);
			objects.Add<RevCommit>(c);
		}
		return c;
	}

	/// <summary>
	/// This method is intended to be invoked only by
	/// <c>RevCommit.parseInGraph(RevWalk)</c>, in order to give commit the
	/// correct graphPosition before accessing the commit-graph. In this way, the
	/// headers of the commit can be obtained in constant time.
	/// </summary>
	/// <param name="id">name of the commit object.</param>
	/// <param name="graphPos">the position in the commit-graph of the object.</param>
	/// <returns>reference to the commit object. Never null.</returns>
	protected internal virtual RevCommit LookupCommit(AnyObjectId id, int graphPos) {
		RevCommit c = (RevCommit)objects.Get(id);
		if (c == null) {
			c = CreateCommit(id, graphPos);
			objects.Add<RevCommit>(c);
		}
		return c;
	}

	/// <summary>Locate a reference to a tag without loading it.</summary>
	/// <param name="id">name of the tag object.</param>
	/// <returns>reference to the tag object. Never null.</returns>
	/// <remarks>
	/// The tag may or may not exist in the repository. It is impossible to tell
	/// from this method's return value.
	/// </remarks>
	public virtual RevTag LookupTag(AnyObjectId id) {
		RevTag c = (RevTag)objects.Get(id);
		if (c == null) {
			c = new RevTag(id);
			objects.Add<RevTag>(c);
		}
		return c;
	}

	/// <summary>Locate a reference to any object without loading it.</summary>
	/// <param name="id">name of the object.</param>
	/// <param name="type">type of the object. Must be a valid Git object type.</param>
	/// <returns>reference to the object. Never null.</returns>
	/// <remarks>
	/// The object may or may not exist in the repository. It is impossible to
	/// tell from this method's return value.
	/// </remarks>
	public virtual RevObject LookupAny(AnyObjectId id, int type) {
		RevObject r = objects.Get(id);
		if (r == null) {
			switch (type) {
			case Constants.ObjCommit:
				r = CreateCommit(id);
				break;
			case Constants.ObjTree:
				r = new RevTree(id);
				break;
			case Constants.ObjBlob:
				r = new RevBlob(id);
				break;
			case Constants.ObjTag:
				r = new RevTag(id);
				break;
			default:
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidGitType, Integer.ValueOf(type)));
			}
			objects.Add<RevObject>(r);
		}
		return r;
	}

	/// <summary>Locate an object that was previously allocated in this walk.</summary>
	/// <param name="id">name of the object.</param>
	/// <returns>
	/// reference to the object if it has been previously located;
	///         otherwise null.
	/// </returns>
	public virtual RevObject LookupOrNull(AnyObjectId id) {
		return objects.Get(id);
	}

	/// <summary>Locate a reference to a commit and immediately parse its content.</summary>
	/// <param name="id">name of the commit object.</param>
	/// <returns>reference to the commit object. Never null.</returns>
	/// <exception cref="MissingObjectException">the supplied commit does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a commit or an annotated tag.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// Unlike <see cref="RevWalk.LookupCommit"/> this method only returns
	/// successfully if the commit object exists, is verified to be a commit, and
	/// was parsed without error.
	/// </remarks>
	public virtual RevCommit ParseCommit(AnyObjectId id) {
		RevObject c = Peel(ParseAny(id));
		if (!(c is RevCommit)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TypeCommit);
		}
		return (RevCommit)c;
	}

	/// <summary>Locate a reference to a tree.</summary>
	/// <param name="id">
	/// name of the tree object, or a commit or annotated tag that may
	///            reference a tree.
	/// </param>
	/// <returns>reference to the tree object. Never null.</returns>
	/// <exception cref="MissingObjectException">the supplied tree does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a tree, a commit or an annotated tag.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// This method only returns successfully if the tree object exists, is
	/// verified to be a tree.
	/// </remarks>
	public virtual RevTree ParseTree(AnyObjectId id) {
		RevObject c = Peel(ParseAny(id));
		RevTree t;
		if (c is RevCommit) {
			t = ((RevCommit)c).Tree;
		}
		else if (!(c is RevTree)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TypeTree);
		}
		else {
			t = (RevTree)c;
		}
		ParseHeaders(t);
		return t;
	}

	/// <summary>Locate a reference to an annotated tag and immediately parse its content.</summary>
	/// <param name="id">name of the tag object.</param>
	/// <returns>reference to the tag object. Never null.</returns>
	/// <exception cref="MissingObjectException">the supplied tag does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a tag or an annotated tag.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// Unlike <see cref="RevWalk.LookupTag"/> this method only returns
	/// successfully if the tag object exists, is verified to be a tag, and was
	/// parsed without error.
	/// </remarks>
	public virtual RevTag ParseTag(AnyObjectId id) {
		RevObject c = ParseAny(id);
		if (!(c is RevTag)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TypeTag);
		}
		return (RevTag)c;
	}

	/// <summary>Locate a reference to any object and immediately parse its headers.</summary>
	/// <param name="id">name of the object.</param>
	/// <returns>reference to the object. Never null.</returns>
	/// <exception cref="MissingObjectException">the supplied does not exist.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// This method only returns successfully if the object exists and was parsed
	/// without error. Parsing an object can be expensive as the type must be
	/// determined. For blobs this may mean the blob content was unpacked
	/// unnecessarily, and thrown away.
	/// </remarks>
	public virtual RevObject ParseAny(AnyObjectId id) {
		RevObject r = objects.Get(id);
		if (r != null) {
			ParseHeaders(r);
			return r;
		}
		// TODO(ifrade): Move to createCommit(id, graphPos) once the
		// 1-arg variant is hidden for subclassing.
		if (CommitGraph().FindGraphPosition(id) >= 0) {
			// Use 1-arg createCommit(id) so subclasses still overriding
			// createCommit(AnyObjectId) receive their custom RevCommit subtype.
			// For subclasses with createCommit(id, graphPos), two commit-graph
			// lookups are still better than reading from disk.
			r = CreateCommit(id);
			ParseHeaders(r);
			objects.Add<RevObject>(r);
			return r;
		}
		return ParseNew(id, reader.Open(id));
	}

	private RevObject ParseNew(AnyObjectId id, ObjectLoader ldr) {
		RevObject r;
		int type = ldr.Type;
		switch (type) {
		case Constants.ObjCommit:
			{
				RevCommit c = CreateCommit(id);
				c.ParseCanonical(this, GetCachedBytes(c, ldr));
				r = c;
				break;
			}
		case Constants.ObjTree:
			{
				r = new RevTree(id);
				r.flags |= Parsed;
				break;
			}
		case Constants.ObjBlob:
			{
				r = new RevBlob(id);
				r.flags |= Parsed;
				break;
			}
		case Constants.ObjTag:
			{
				RevTag t = new RevTag(id);
				t.ParseCanonical(this, GetCachedBytes(t, ldr));
				r = t;
				break;
			}
		default:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().badObjectType, Integer.ValueOf(type)));
		}
		objects.Add<RevObject>(r);
		return r;
	}

	internal virtual byte[] GetCachedBytes(RevObject obj) {
		return GetCachedBytes(obj, reader.Open(obj, obj.Type));
	}

	internal virtual byte[] GetCachedBytes(RevObject obj, ObjectLoader ldr) {
		try {
			return ldr.GetCachedBytes(5 * Mb);
		}
		catch (LargeObjectException tooBig) {
			tooBig.SetObjectId(obj);
			throw tooBig;
		}
	}

	/// <summary>Get the commit-graph.</summary>
	/// <returns>the commit-graph. Never null.</returns>
	internal virtual global::NGit.Internal.Storage.Commitgraph.CommitGraph CommitGraph() {
		if (commitGraph == null) {
			try {
				commitGraph = reader != null ? reader.CommitGraph.OrElse(global::NGit.Internal.Storage.Commitgraph.CommitGraph.Empty) : global::NGit.Internal.Storage.Commitgraph.CommitGraph.Empty;
			}
			catch (System.IO.IOException e) {
				commitGraph = global::NGit.Internal.Storage.Commitgraph.CommitGraph.Empty;
			}
		}
		return commitGraph;
	}

	internal sealed class AsyncRevObjectQueue_1<T> : AsyncRevObjectQueue where T : ObjectId {
		internal AsyncRevObjectQueue_1(RevWalk outer_, global::Sharpen.Iterator<T> val_haveItr) {
			this.outer_ = outer_;
			this.val_haveItr = val_haveItr;
		}

		public RevObject Next() {
			return val_haveItr.HasNext() ? outer_.ParseAny(val_haveItr.Next()) : null;
		}

		public bool Cancel(bool mayInterruptIfRunning) {
			return true;
		}

		public void Release() {
			// In-memory only, no action required.
		}

		internal readonly global::Sharpen.Iterator<T> val_haveItr;

		internal readonly RevWalk outer_;
	}

	internal sealed class AsyncRevObjectQueue_2<T> : AsyncRevObjectQueue where T : ObjectId {
		internal AsyncRevObjectQueue_2(RevWalk outer_, global::Sharpen.Iterator<T> val_haveItr, global::NGit.AsyncObjectLoaderQueue<T> val_lItr) {
			this.outer_ = outer_;
			this.val_haveItr = val_haveItr;
			this.val_lItr = val_lItr;
		}

		public RevObject Next() {
			if (val_haveItr.HasNext()) {
				return outer_.ParseAny(val_haveItr.Next());
			}
			if (!val_lItr.Next()) {
				return null;
			}
			ObjectId id = val_lItr.ObjectId;
			ObjectLoader ldr = val_lItr.Open();
			RevObject r = outer_.objects.Get(id);
			if (r == null) {
				r = outer_.ParseNew(id, ldr);
			}
			else if (r is RevCommit) {
				byte[] raw = ldr.CachedBytes;
				((RevCommit)r).ParseCanonical(this.outer_, raw);
			}
			else if (r is RevTag) {
				byte[] raw = ldr.CachedBytes;
				((RevTag)r).ParseCanonical(this.outer_, raw);
			}
			else {
				r.flags |= Parsed;
			}
			return r;
		}

		public bool Cancel(bool mayInterruptIfRunning) {
			return val_lItr.Cancel(mayInterruptIfRunning);
		}

		public void Release() {
			val_lItr.Release();
		}

		internal readonly global::Sharpen.Iterator<T> val_haveItr;

		internal readonly global::NGit.AsyncObjectLoaderQueue<T> val_lItr;

		internal readonly RevWalk outer_;
	}

	/// <summary>Asynchronous object parsing.</summary>
	/// <typeparam name="T">Type of returned <c>ObjectId</c></typeparam>
	/// <param name="objectIds">
	/// objects to open from the object store. The supplied collection
	///            must not be modified until the queue has finished.
	/// </param>
	/// <param name="reportMissing">
	/// if true missing objects are reported by calling failure with a
	///            MissingObjectException. This may be more expensive for the
	///            implementation to guarantee. If false the implementation may
	///            choose to report MissingObjectException, or silently skip over
	///            the object with no warning.
	/// </param>
	/// <returns>queue to read the objects from.</returns>
	public virtual AsyncRevObjectQueue ParseAny<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		List<T> need = new ArrayList<T>();
		List<T> have = new ArrayList<T>();
		foreach (T id in objectIds) {
			RevObject r = objects.Get(id);
			if ((r != null && (r.flags & Parsed) != 0) || (!RetainBody && CommitGraph().FindGraphPosition(id) >= 0)) {
				have.Add(id);
			}
			else {
				need.Add(id);
			}
		}
		global::Sharpen.Iterator<T> haveItr = have.Iterator();
		if (need.IsEmpty()) {
			return new AsyncRevObjectQueue_1<T>(this, haveItr);
		}
		global::NGit.AsyncObjectLoaderQueue<T> lItr = reader.Open<T>(need, reportMissing);
		return new AsyncRevObjectQueue_2<T>(this, haveItr, lItr);
	}

	/// <summary>Ensure the object's critical headers have been parsed.</summary>
	/// <param name="obj">the object the caller needs to be parsed.</param>
	/// <exception cref="MissingObjectException">the supplied does not exist.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// This method only returns successfully if the object exists and was parsed
	/// without error.
	/// </remarks>
	public virtual void ParseHeaders(RevObject obj) {
		if ((obj.flags & Parsed) == 0) {
			obj.ParseHeaders(this);
		}
	}

	/// <summary>Ensure the object's full body content is available.</summary>
	/// <param name="obj">the object the caller needs to be parsed.</param>
	/// <exception cref="MissingObjectException">the supplied does not exist.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// This method only returns successfully if the object exists and was parsed
	/// without error.
	/// </remarks>
	public virtual void ParseBody(RevObject obj) {
		obj.ParseBody(this);
	}

	/// <summary>Peel back annotated tags until a non-tag object is found.</summary>
	/// <param name="obj">the starting object.</param>
	/// <returns>
	/// If <c>obj</c> is not an annotated tag, <c>obj</c>. Otherwise
	///         the first non-tag object that <c>obj</c> references. The
	///         returned object's headers have been parsed.
	/// </returns>
	/// <exception cref="MissingObjectException">a referenced object cannot be found.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	public virtual RevObject Peel(RevObject obj) {
		while (obj is RevTag) {
			ParseHeaders(obj);
			obj = ((RevTag)obj).Object;
		}
		ParseHeaders(obj);
		return obj;
	}

	/// <summary>Create a new flag for application use during walking.</summary>
	/// <param name="name">description of the flag, primarily useful for debugging.</param>
	/// <returns>newly constructed flag instance.</returns>
	/// <exception cref="System.ArgumentException">too many flags have been reserved on this revision walker.</exception>
	/// <remarks>
	/// Applications are only assured to be able to create 24 unique flags on any
	/// given revision walker instance. Any flags beyond 24 are offered only if
	/// the implementation has extra free space within its internal storage.
	/// </remarks>
	public virtual RevFlag NewFlag(string name) {
		int m = AllocFlag();
		return new RevFlag(this, name, m);
	}

	internal virtual int AllocFlag() {
		if (freeFlags == 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagsAlreadyCreated, Integer.ValueOf(32 - ReservedFlags)));
		}
		int m = Integer.LowestOneBit(freeFlags);
		freeFlags &= ~m;
		return m;
	}

	/// <summary>Automatically carry a flag from a child commit to its parents.</summary>
	/// <param name="flag">the flag to carry onto parents, if set on a descendant.</param>
	/// <remarks>
	/// A carried flag is copied from the child commit onto its parents when the
	/// child commit is popped from the lowest level of walk's internal graph.
	/// </remarks>
	public virtual void Carry(RevFlag flag) {
		if ((freeFlags & flag.mask) != 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagIsDisposed, flag.name));
		}
		if (flag.walker != this) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagNotFromThis, flag.name));
		}
		carryFlags |= flag.mask;
	}

	/// <summary>Automatically carry flags from a child commit to its parents.</summary>
	/// <param name="set">the flags to carry onto parents, if set on a descendant.</param>
	/// <remarks>
	/// A carried flag is copied from the child commit onto its parents when the
	/// child commit is popped from the lowest level of walk's internal graph.
	/// </remarks>
	public virtual void Carry(Collection<RevFlag> set) {
		foreach (RevFlag flag in set) {
			Carry(flag);
		}
	}

	/// <summary>Preserve a RevFlag during all <c>reset</c> methods.</summary>
	/// <param name="flag">the flag to retain during all resets.</param>
	/// <remarks>
	/// <para>
	/// Calling <c>retainOnReset(flag)</c> avoids needing to pass the flag
	/// during each <c>resetRetain()</c> invocation on this instance.
	/// </para><para>
	/// Clearing flags marked retainOnReset requires disposing of the flag with
	/// <c>#disposeFlag(RevFlag)</c> or disposing of the entire RevWalk by
	/// <c>#dispose()</c>.</para>
	/// </remarks>
	public void RetainOnReset(RevFlag flag) {
		if ((freeFlags & flag.mask) != 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagIsDisposed, flag.name));
		}
		if (flag.walker != this) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagNotFromThis, flag.name));
		}
		retainOnReset |= flag.mask;
	}

	/// <summary>Preserve a set of RevFlags during all <c>reset</c> methods.</summary>
	/// <param name="flags">the flags to retain during all resets.</param>
	/// <remarks>
	/// <para>
	/// Calling <c>retainOnReset(set)</c> avoids needing to pass the flags
	/// during each <c>resetRetain()</c> invocation on this instance.
	/// </para><para>
	/// Clearing flags marked retainOnReset requires disposing of the flag with
	/// <c>#disposeFlag(RevFlag)</c> or disposing of the entire RevWalk by
	/// <c>#dispose()</c>.</para>
	/// </remarks>
	public void RetainOnReset(Collection<RevFlag> flags) {
		foreach (RevFlag f in flags) {
			RetainOnReset(f);
		}
	}

	/// <summary>Allow a flag to be recycled for a different use.</summary>
	/// <param name="flag">the to recycle.</param>
	/// <remarks>
	/// <para>
	/// Recycled flags always come back as a different Java object instance when
	/// assigned again by <see cref="RevWalk.NewFlag"/>.
	/// </para><para>
	/// If the flag was previously being carried, the carrying request is
	/// removed. Disposing of a carried flag while a traversal is in progress has
	/// an undefined behavior.</para>
	/// </remarks>
	public virtual void DisposeFlag(RevFlag flag) {
		FreeFlag(flag.mask);
	}

	internal virtual void FreeFlag(int mask) {
		retainOnReset &= ~mask;
		if (IsNotStarted) {
			freeFlags |= mask;
			carryFlags &= ~mask;
		}
		else {
			delayFreeFlags |= mask;
		}
	}

	/// <summary>Arrange for flags to be recycled at the next <c>reset</c>.</summary>
	/// <param name="mask">the flag bits to recycle at the next <c>reset</c>.</param>
	/// <remarks>
	/// <para>
	/// Unlike <c>freeFlag(int)</c>, this always defers: the flags
	/// join the <c>delayFreeFlags</c> set and are only returned to the
	/// <c>freeFlags</c> by an invocation of a <c>reset</c> method. If the
	/// flags were marked <c>retainOnReset</c>, that request is cleared.
	/// </para><para>
	/// Only call this while a <see cref="Generator"/> is under
	/// construction - i.e. from within the call chain of
	/// <c>StartGenerator.next()</c>. At that point <c>pending</c> is still
	/// the <see cref="StartGenerator"/>, so <c>isNotStarted()</c> reports
	/// <c>true</c> and <c>freeFlag(int)</c> would return the flags to
	/// <c>freeFlags</c> immediately. The next <see cref="RevWalk.NewFlag"/> would
	/// then hand the same bits to an unrelated caller, silently corrupting both
	/// walks. Calling this from anywhere else is almost certainly a mistake; use
	/// <see cref="RevWalk.DisposeFlag"/> instead.</para>
	/// </remarks>
	internal void FreeFlagOnReset(int mask) {
		retainOnReset &= ~mask;
		delayFreeFlags |= mask;
	}

	private void FinishDelayedFreeFlags() {
		if (delayFreeFlags != 0) {
			freeFlags |= delayFreeFlags;
			carryFlags &= ~delayFreeFlags;
			delayFreeFlags = 0;
		}
	}

	/// <summary>Resets internal state and allows this instance to be used again.</summary>
	/// <remarks>
	/// Unlike <see cref="RevWalk.DoDispose"/> previously acquired RevObject (and RevCommit)
	/// instances are not invalidated. RevFlag instances are not invalidated, but
	/// are removed from all RevObjects.
	/// </remarks>
	public void Reset() {
		Reset(0);
	}

	/// <summary>Resets internal state and allows this instance to be used again.</summary>
	/// <param name="retainFlags">
	/// application flags that should not be cleared from
	///            existing commit objects.
	/// </param>
	/// <remarks>
	/// Unlike <see cref="RevWalk.DoDispose"/> previously acquired RevObject (and RevCommit)
	/// instances are not invalidated. RevFlag instances are not invalidated, but
	/// are removed from all RevObjects.
	/// </remarks>
	public void ResetRetain(RevFlagSet retainFlags) {
		Reset(retainFlags.mask);
	}

	/// <summary>Resets internal state and allows this instance to be used again.</summary>
	/// <param name="retainFlags">
	/// application flags that should not be cleared from
	///            existing commit objects.
	/// </param>
	/// <remarks>
	/// <para>
	/// Unlike <see cref="RevWalk.DoDispose"/> previously acquired RevObject (and RevCommit)
	/// instances are not invalidated. RevFlag instances are not invalidated, but
	/// are removed from all RevObjects.
	/// </para><para>
	/// See <see cref="RevWalk.RetainOnReset"/> for an alternative that does not
	/// require passing the flags during each reset.</para>
	/// </remarks>
	public void ResetRetain(params RevFlag[] retainFlags) {
		int mask = 0;
		foreach (RevFlag flag in retainFlags) {
			mask |= flag.mask;
		}
		Reset(mask);
	}

	/// <summary>Resets internal state and allows this instance to be used again.</summary>
	/// <param name="retainFlags">
	/// application flags that should not be cleared from
	///            existing commit objects.
	/// </param>
	/// <remarks>
	/// Unlike <see cref="RevWalk.DoDispose"/> previously acquired RevObject (and RevCommit)
	/// instances are not invalidated. RevFlag instances are not invalidated, but
	/// are removed from all RevObjects. The value of <c>firstParent</c> is
	/// retained.
	/// </remarks>
	protected internal virtual void Reset(int retainFlags) {
		FinishDelayedFreeFlags();
		retainFlags |= Parsed | retainOnReset;
		int clearFlags = ~retainFlags;
		FIFORevQueue q = new FIFORevQueue();
		foreach (RevCommit c in roots) {
			if ((c.flags & clearFlags) == 0) {
				continue;
			}
			c.flags &= retainFlags;
			c.Reset();
			q.Add(c);
		}
		for (; ; ) {
			RevCommit c = q.Next();
			if (c == null) {
				break;
			}
			if (c.Parents == null) {
				continue;
			}
			foreach (RevCommit p in c.Parents) {
				if ((p.flags & clearFlags) == 0) {
					continue;
				}
				p.flags &= retainFlags;
				p.Reset();
				q.Add(p);
			}
		}
		roots.Clear();
		queue = NewDateRevQueue(firstParent);
		pending = new StartGenerator(this);
		revFilterStats = new RevWalk.RevFilterStats();
	}

	/// <summary>Dispose all internal state and invalidate all RevObject instances.</summary>
	/// <remarks>
	/// All RevObject (and thus RevCommit, etc.) instances previously acquired
	/// from this RevWalk are invalidated by a dispose call. Applications must
	/// not retain or use RevObject instances obtained prior to the dispose call.
	/// All RevFlag instances are also invalidated, and must not be reused.
	/// </remarks>
	public virtual void DoDispose() {
		reader.Close();
		freeFlags = AppFlags;
		delayFreeFlags = 0;
		retainOnReset = 0;
		carryFlags = Uninteresting;
		firstParent = false;
		objects.Clear();
		roots.Clear();
		queue = NewDateRevQueue(firstParent);
		pending = new StartGenerator(this);
		shallowCommitsInitialized = false;
		revFilterStats = new RevWalk.RevFilterStats();
	}

	/// <summary>
	/// Like <see cref="RevWalk.Next"/>, but if a checked exception is thrown during the
	/// walk it is rethrown as a <see cref="RevWalkException"/>.
	/// </summary>
	/// <exception cref="RevWalkException">if an <see cref="System.IO.IOException"/> was thrown.</exception>
	/// <returns>next most recent commit; null if traversal is over.</returns>
	private RevCommit NextForIterator() {
		try {
			return Next();
		}
		catch (System.IO.IOException e) {
			throw new RevWalkException(e);
		}
	}

	internal sealed class Iterator_3 : global::Sharpen.Iterator<RevCommit> {
		internal Iterator_3(RevWalk outer_, RevCommit val_first) {
			this.outer_ = outer_;
			this.val_first = val_first;
			Init_();
		}

		internal RevCommit next;

		public bool HasNext() {
			return next != null;
		}

		public RevCommit Next() {
			RevCommit r = next;
			next = outer_.NextForIterator();
			return r;
		}

		public void Remove() {
			throw new System.NotSupportedException();
		}

		private void Init_() {
			next = val_first;
		}

		internal readonly RevCommit val_first;

		internal readonly RevWalk outer_;
	}

	/// <summary>Returns an Iterator over the commits of this walker.</summary>
	/// <seealso cref="RevWalkException"/>
	/// <remarks>
	/// <para>
	/// The returned iterator is only useful for one walk. If this RevWalk gets
	/// reset a new iterator must be obtained to walk over the new results.
	/// </para><para>
	/// Applications must not use both the Iterator and the <see cref="RevWalk.Next"/> API
	/// at the same time. Pick one API and use that for the entire walk.
	/// </para><para>
	/// If a checked exception is thrown during the walk (see <see cref="RevWalk.Next"/>) it
	/// is rethrown from the Iterator as a <see cref="RevWalkException"/>.</para>
	/// </remarks>
	public virtual global::Sharpen.Iterator<RevCommit> Iterator() {
		RevCommit first = NextForIterator();
		return new Iterator_3(this, first);
	}

	/// <summary>Throws an exception if we have started producing output.</summary>
	protected internal virtual void AssertNotStarted() {
		if (IsNotStarted) {
			return;
		}
		throw new System.InvalidOperationException(JGitText.Get().outputHasAlreadyBeenStarted);
	}

	/// <summary>Throws an exception if any commits have been marked as start.</summary>
	/// <remarks>
	/// If <see cref="RevWalk.MarkStart"/> has already been called,
	/// <see cref="RevWalk.Reset"/> can be called to satisfy this condition.
	/// </remarks>
	protected internal virtual void AssertNoCommitsMarkedStart() {
		if (roots.IsEmpty()) {
			return;
		}
		throw new System.InvalidOperationException(JGitText.Get().commitsHaveAlreadyBeenMarkedAsStart);
	}

	private bool IsNotStarted => pending is StartGenerator;

	/// <summary>
	/// Create and return an <see cref="ObjectWalk"/> using
	/// the same objects.
	/// </summary>
	/// <returns>a new walk, using the exact same object pool.</returns>
	/// <remarks>
	/// <para>
	/// Prior to using this method, the caller must reset this RevWalk to clean
	/// any flags that were used during the last traversal.
	/// </para><para>
	/// The returned ObjectWalk uses the same ObjectReader, internal object pool,
	/// and free RevFlags. Once the ObjectWalk is created, this RevWalk should
	/// not be used anymore.</para>
	/// </remarks>
	public virtual ObjectWalk ToObjectWalkWithSameObjects() {
		ObjectWalk ow = new ObjectWalk(reader);
		RevWalk rw = ow;
		rw.objects = objects;
		rw.freeFlags = freeFlags;
		return ow;
	}

	/// <summary>Construct a new unparsed commit for the given object.</summary>
	/// <param name="id">the object this walker requires a commit reference for.</param>
	/// <returns>a new unparsed reference for the object.</returns>
	protected internal virtual RevCommit CreateCommit(AnyObjectId id) {
		return CreateCommit(id, CommitGraph().FindGraphPosition(id));
	}

	/// <summary>Construct a new unparsed commit for the given object.</summary>
	/// <param name="id">the object this walker requires a commit reference for.</param>
	/// <param name="graphPos">
	/// the position of the commit in the commit graph or <c>-1</c>
	///            if the commit is not present in the commit graph
	/// </param>
	/// <returns>a new unparsed reference for the object.</returns>
	protected internal virtual RevCommit CreateCommit(AnyObjectId id, int graphPos) {
		return new RevCommit(id, graphPos);
	}

	internal virtual void CarryFlagsImpl(RevCommit c) {
		int carry = c.flags & carryFlags;
		if (carry != 0) {
			RevCommit.CarryFlags(c, carry);
		}
	}

	/// <summary>Assume additional commits are shallow (have no parents).</summary>
	/// <param name="ids">
	/// commits that should be treated as shallow commits, in addition
	///            to any commits already known to be shallow by the repository.
	/// </param>
	/// <remarks>This method is a No-op if the collection is empty.</remarks>
	public virtual void AssumeShallow<T0_>(Collection<T0_> ids) where T0_ : ObjectId {
		foreach (ObjectId id in ids) {
			LookupCommit(id).parents = RevCommit.NoParents;
		}
	}

	/// <summary>
	/// Reads the "shallow" file and applies it by setting the parents of shallow
	/// commits to an empty array.
	/// </summary>
	/// <param name="rc">the initial commit being parsed</param>
	/// <exception cref="System.IO.IOException">if the shallow commits file can't be read</exception>
	/// <remarks>
	/// <para>
	/// There is a sequencing problem if the first commit being parsed is a
	/// shallow commit, since <c>RevCommit.parseCanonical(RevWalk, byte[])</c>
	/// calls this method before its callers add the new commit to the
	/// <c>RevWalk.objects</c> map. That means a call from this method to
	/// <see cref="RevWalk.LookupCommit"/> fails to find that commit and creates
	/// a new one, which is promptly discarded.
	/// </para><para>
	/// To avoid that, <c>RevCommit.parseCanonical(RevWalk, byte[])</c> passes
	/// its commit to this method, so that this method can apply the shallow
	/// state to it directly and avoid creating the duplicate commit object.</para>
	/// </remarks>
	internal virtual void InitializeShallowCommits(RevCommit rc) {
		if (shallowCommitsInitialized) {
			throw new System.InvalidOperationException(JGitText.Get().shallowCommitsAlreadyInitialized);
		}
		shallowCommitsInitialized = true;
		if (reader == null) {
			return;
		}
		foreach (ObjectId id in reader.ShallowCommits) {
			if (id.Equals(rc.Id)) {
				rc.parents = RevCommit.NoParents;
			}
			else {
				LookupCommit(id).parents = RevCommit.NoParents;
			}
		}
	}

	/// <summary>Statistics related RevFilter collected during the lifecycle of RevWalk.</summary>
	public sealed class RevFilterStats {
		internal long changedPathFilterTruePositive;

		internal long changedPathFilterFalsePositive;

		internal long changedPathFilterNegative;

		internal long numCommitsThroughTreeRevFilter;

		internal long numTreesParsedInTreeRevFilter;

		internal long numMergeCommitsUsedBaseParentAsRedirect;

		internal long numMergeCommitsUsedPullRequestParentAsRedirect;

		internal long numMergeCommitsHadNoRedirect;

		internal long numMergeCommitsHadNoDiffWithAnyInterestingParent;

		internal RevFilterStats() {
		}

		/// <summary>Increment the numMergeCommitsUsedBaseParentAsRedirect count</summary>
		public void IncrementNumMergeCommitsUsedBaseParentAsRedirect() {
			numMergeCommitsUsedBaseParentAsRedirect++;
		}

		/// <summary>Increment the numMergeCommitsUsedPullRequestParentAsRedirect count</summary>
		public void IncrementNumMergeCommitsUsedPullRequestParentAsRedirect() {
			numMergeCommitsUsedPullRequestParentAsRedirect++;
		}

		/// <summary>Increment the numMergeCommitsHadNoDiffWithAnyInterestingParent count</summary>
		public void IncrementNumMergeCommitsHadNoDiffButNoInterestingParent() {
			numMergeCommitsHadNoDiffWithAnyInterestingParent++;
		}

		/// <summary>Increment the numMergeCommitsHadNoRedirect count</summary>
		public void IncrementNumMergeCommitsHadNoRedirect() {
			numMergeCommitsHadNoRedirect++;
		}

		/// <summary>Increment the changedPathFilterTruePositive count</summary>
		internal void IncrementChangedPathFilterTruePositive() {
			changedPathFilterTruePositive++;
		}

		/// <summary>Increment the changedPathFilterFalsePositive count</summary>
		internal void IncrementChangedPathFilterFalsePositive() {
			changedPathFilterFalsePositive++;
		}

		/// <summary>Increment the changedPathFilterNegative count</summary>
		internal void IncrementChangedPathFilterNegative() {
			changedPathFilterNegative++;
		}

		/// <summary>Increment the numCommitsThroughTreeRevFilter count</summary>
		internal void IncrementCommitsThroughTreeRevFilter() {
			numCommitsThroughTreeRevFilter++;
		}

		/// <summary>Increment the numTreesParsedInTreeRevFilter count</summary>
		/// <param name="numTrees">number of trees</param>
		internal void IncrementNumTreesParsedInTreeRevFilter(int numTrees) {
			numTreesParsedInTreeRevFilter += numTrees;
		}

		/// <summary>
		/// Return the number of merge commits used the base parent to redirect
		/// the RevWalk
		/// </summary>
		/// <value>count</value>
		public long NumMergeCommitsUsedBaseParentAsRedirect => numMergeCommitsUsedBaseParentAsRedirect;

		/// <summary>
		/// Return the number of merge commits used a pull request parent to
		/// redirect the RevWalk
		/// </summary>
		/// <value>count</value>
		public long NumMergeCommitsUsedPullRequestParentAsRedirect => numMergeCommitsUsedPullRequestParentAsRedirect;

		/// <summary>Return the number of merge commits did not need be redirected</summary>
		/// <value>count</value>
		public long NumMergeCommitsHadNoRedirect => numMergeCommitsHadNoRedirect;

		/// <summary>
		/// Return the number of merge commits had no diff and had no interesting
		/// parent to redirect
		/// </summary>
		/// <value>count</value>
		public long NumMergeCommitsHadNoDiffWithAnyInterestingParent => numMergeCommitsHadNoDiffWithAnyInterestingParent;

		/// <summary>
		/// Return how many times a changed path filter correctly predicted that
		/// a path was changed in a commit, for statistics gathering purposes.
		/// </summary>
		/// <value>count of true positives</value>
		public long ChangedPathFilterTruePositive => changedPathFilterTruePositive;

		/// <summary>
		/// Return how many times a changed path filter wrongly predicted that a
		/// path was changed in a commit, for statistics gathering purposes.
		/// </summary>
		/// <value>count of false positives</value>
		public long ChangedPathFilterFalsePositive => changedPathFilterFalsePositive;

		/// <summary>
		/// Return how many times a changed path filter predicted that a path was
		/// not changed in a commit (allowing that commit to be skipped), for
		/// statistics gathering purposes.
		/// </summary>
		/// <value>count of negatives</value>
		public long ChangedPathFilterNegative => changedPathFilterNegative;

		/// <summary>Return how many times a commit was evaluated by treeRevFilter</summary>
		/// <value>count of treeRevFilter include calls</value>
		public long NumCommitsThroughTreeRevFilter => numCommitsThroughTreeRevFilter;

		/// <summary>Return how many times a tree was parsed within TreeRevFilter</summary>
		/// <value>count of trees parsed within TreeRevFilter</value>
		public long NumTreesParsedInTreeRevFilter => numTreesParsedInTreeRevFilter;
	}
}
