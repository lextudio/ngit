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
using AnyObjectId = NGit.AnyObjectId;
using CancelledException = NGit.Errors.CancelledException;
using Constants = NGit.Constants;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using MutableObjectId = NGit.MutableObjectId;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using References = NGit.Util.References;
using Repository = NGit.Repository;
using RevWalkException = NGit.Errors.RevWalkException;
using SystemReader = NGit.Util.SystemReader;

/*
 * Walks a commit graph and produces the matching commits in order.
 * <p>
 * A RevWalk instance can only be used once to generate results. Running a
 * second time requires creating a new RevWalk instance, or invoking
 * {@link #reset()} before starting again. Resetting an existing instance may be
 * faster for some applications as commit body parsing can be avoided on the
 * later invocations.
 * <p>
 * RevWalk instances are not thread-safe. Applications must either restrict
 * usage of a RevWalk instance to a single thread, or implement their own
 * synchronization at a higher level.
 * <p>
 * Multiple simultaneous RevWalk instances per
 * {@link org.eclipse.jgit.lib.Repository} are permitted, even from concurrent
 * threads. Equality of {@link org.eclipse.jgit.revwalk.RevCommit}s from two
 * different RevWalk instances is never true, even if their
 * {@link org.eclipse.jgit.lib.ObjectId}s are equal (and thus they describe the
 * same commit).
 * <p>
 * The offered iterator is over the list of RevCommits described by the
 * configuration of this instance. Applications should restrict themselves to
 * using either the provided Iterator or {@link #next()}, but never use both on
 * the same RevWalk at the same time. The Iterator may buffer RevCommits, while
 * {@link #next()} does not.
 */
public class RevWalk : Iterable<RevCommit>, AutoCloseable {
	private const int MB = 1 << 20;

	/*
	 * Set on objects whose important header data has been loaded.
	 * <p>
	 * For a RevCommit this indicates we have pulled apart the tree and parent
	 * references from the raw bytes available in the repository and translated
	 * those to our own local RevTree and RevCommit instances. The raw buffer is
	 * also available for message and other header filtering.
	 * <p>
	 * For a RevTag this indicates we have pulled part the tag references to
	 * find out who the tag refers to, and what that object's type is.
	 */
	internal const int PARSED = 1 << 0;

	/*
	 * Set on RevCommit instances added to our {@link #pending} queue.
	 * <p>
	 * We use this flag to avoid adding the same commit instance twice to our
	 * queue, especially if we reached it by more than one path.
	 */
	internal const int SEEN = 1 << 1;

	/*
	 * Set on RevCommit instances the caller does not want output.
	 * <p>
	 * We flag commits as uninteresting if the caller does not want commits
	 * reachable from a commit given to {@link #markUninteresting(RevCommit)}.
	 * This flag is always carried into the commit's parents and is a key part
	 * of the "rev-list B --not A" feature; A is marked UNINTERESTING.
	 */
	internal const int UNINTERESTING = 1 << 2;

	/*
	 * Set on a RevCommit that can collapse out of the history.
	 * <p>
	 * If the {@link #treeFilter} concluded that this commit matches his
	 * parents' for all of the paths that the filter is interested in then we
	 * mark the commit REWRITE. Later we can rewrite the parents of a REWRITE
	 * child to remove chains of REWRITE commits before we produce the child to
	 * the application.
	 *
	 * @see RewriteGenerator
	 */
	internal const int REWRITE = 1 << 3;

	/*
	 * Temporary mark for use within generators or filters.
	 * <p>
	 * This mark is only for local use within a single scope. If someone sets
	 * the mark they must unset it before any other code can see the mark.
	 */
	internal const int TEMP_MARK = 1 << 4;

	/*
	 * Temporary mark for use within {@link TopoSortGenerator}.
	 * <p>
	 * This mark indicates the commit could not produce when it wanted to, as at
	 * least one child was behind it. Commits with this flag are delayed until
	 * all children have been output first.
	 */
	internal const int TOPO_DELAY = 1 << 5;

	/*
	 * Temporary mark for use within {@link TopoNonIntermixSortGenerator}.
	 * <p>
	 * This mark indicates the commit has been queued for emission in
	 * {@link TopoSortGenerator} and can be produced. This mark is removed when
	 * the commit has been produced.
	 */
	internal const int TOPO_QUEUED = 1 << 6;

	/*
	 * Set on a RevCommit when a {@link TreeRevFilter} has been applied.
	 * <p>
	 * This flag is processed by the {@link RewriteGenerator} to check if a
	 * {@link TreeRevFilter} has been applied.
	 *
	 * @see TreeRevFilter
	 * @see RewriteGenerator
	 */
	internal const int TREE_REV_FILTER_APPLIED = 1 << 7;

	/*
	 * Set on a RevObject marked for being unshallowed.
	 * <p>
	 * This flag is used by the RevWalk's generators for keeping track
	 * that some objects have been marked uninteresting, however, they
	 * need to allow the navigation to continue for managing the unshallow
	 * of a shallow clone.
	 *
	 * @see DepthGenerator
	 */
	internal const int UNSHALLOW = 1 << 8;

	/*
	 * Number of flag bits we keep internal for our own use. See above flags.
	 */
	internal const int RESERVED_FLAGS = 9;

	internal const int APP_FLAGS = -1 & ~((1 << RESERVED_FLAGS) - 1);

	internal readonly global::NGit.ObjectReader reader;

	private readonly bool closeReader;

	internal readonly MutableObjectId idBuffer;

	internal global::NGit.ObjectIdOwnerMap<RevObject> objects;

	internal int freeFlags = APP_FLAGS;

	private int delayFreeFlags;

	private int retainOnReset;

	internal int carryFlags = UNINTERESTING;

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

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	internal class GetMergedIntoStrategy : Sharpen.Enum {
		public static readonly GetMergedIntoStrategy RETURN_ON_FIRST_FOUND = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("RETURN_ON_FIRST_FOUND", 0);

		public static readonly GetMergedIntoStrategy RETURN_ON_FIRST_NOT_FOUND = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("RETURN_ON_FIRST_NOT_FOUND", 1);

		public static readonly GetMergedIntoStrategy EVALUATE_ALL = (GetMergedIntoStrategy)new GetMergedIntoStrategy().Init("EVALUATE_ALL", 2);

		private static readonly GetMergedIntoStrategy[] values_ = { RETURN_ON_FIRST_FOUND, RETURN_ON_FIRST_NOT_FOUND, EVALUATE_ALL };

		public static GetMergedIntoStrategy[] Values() {
			return (GetMergedIntoStrategy[])values_.Clone();
		}

		public static GetMergedIntoStrategy ValueOf(string name) {
			return (GetMergedIntoStrategy)Sharpen.Enum.ValueOf(typeof(GetMergedIntoStrategy), name);
		}
	}

	/*
	 * Create a new revision walker for a given repository.
	 *
	 * @param repo
	 *            the repository the walker will obtain data from. An
	 *            ObjectReader will be created by the walker, and will be closed
	 *            when the walker is closed.
	 */
	public RevWalk(Repository repo) : this(repo.NewObjectReader(), true) {
	}

	/*
	 * Create a new revision walker for a given repository.
	 *
	 * @param or
	 *            the reader the walker will obtain data from. The reader is not
	 *            closed when the walker is closed (but is closed by
	 *            {@link #dispose()}.
	 */
	public RevWalk(global::NGit.ObjectReader or) : this(or, false) {
	}

	internal RevWalk(global::NGit.ObjectReader or, bool closeReader) {
		reader = or;
		idBuffer = new MutableObjectId();
		objects = new global::NGit.ObjectIdOwnerMap<RevObject>();
		roots = new ArrayList<RevCommit>();
		queue = NewDateRevQueue(false);
		pending = new StartGenerator(this);
		sorting = EnumSet.Of<global::NGit.Revwalk.RevSort>(global::NGit.Revwalk.RevSort.NONE);
		filter = global::NGit.Revwalk.Filter.RevFilter.ALL;
		treeFilter = global::NGit.Treewalk.Filter.TreeFilter.ALL;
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

	/*
	 * Get the reader this walker is using to load objects.
	 *
	 * @return the reader this walker is using to load objects.
	 */
	public virtual global::NGit.ObjectReader ObjectReader => reader;

	/*
	 * {@inheritDoc}
	 * <p>
	 * Release any resources used by this walker's reader.
	 * <p>
	 * A walker that has been released can be used again, but may need to be
	 * released after the subsequent usage.
	 *
	 * @since 4.0
	 */
	public virtual void Close() {
		if (closeReader) {
			reader.Close();
		}
	}

	/*
	 * Mark a commit to start graph traversal from.
	 * <p>
	 * Callers are encouraged to use {@link #parseCommit(AnyObjectId)} to obtain
	 * the commit reference, rather than {@link #lookupCommit(AnyObjectId)}, as
	 * this method requires the commit to be parsed before it can be added as a
	 * root for the traversal.
	 * <p>
	 * The method will automatically parse an unparsed commit, but error
	 * handling may be more difficult for the application to explain why a
	 * RevCommit is not actually a commit. The object pool of this walker would
	 * also be 'poisoned' by the non-commit RevCommit.
	 *
	 * @param c
	 *            the commit to start traversing from. The commit passed must be
	 *            from this same revision walker.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the commit supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to {@link #lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link #lookupCommit(AnyObjectId)}.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void MarkStart(RevCommit c) {
		if ((c.flags & SEEN) != 0) {
			return;
		}
		if ((c.flags & PARSED) == 0) {
			c.ParseHeaders(this);
		}
		c.flags |= SEEN;
		roots.Add(c);
		queue.Add(c);
	}

	/*
	 * Mark commits to start graph traversal from.
	 *
	 * @param list
	 *            commits to start traversing from. The commits passed must be
	 *            from this same revision walker.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one of the commits supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to {@link #lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link #lookupCommit(AnyObjectId)}.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void MarkStart(Collection<RevCommit> list) {
		foreach (RevCommit c in list) {
			MarkStart(c);
		}
	}

	/*
	 * Mark a commit to not produce in the output.
	 * <p>
	 * Uninteresting commits denote not just themselves but also their entire
	 * ancestry chain, back until the merge base of an uninteresting commit and
	 * an otherwise interesting commit.
	 * <p>
	 * Callers are encouraged to use {@link #parseCommit(AnyObjectId)} to obtain
	 * the commit reference, rather than {@link #lookupCommit(AnyObjectId)}, as
	 * this method requires the commit to be parsed before it can be added as a
	 * root for the traversal.
	 * <p>
	 * The method will automatically parse an unparsed commit, but error
	 * handling may be more difficult for the application to explain why a
	 * RevCommit is not actually a commit. The object pool of this walker would
	 * also be 'poisoned' by the non-commit RevCommit.
	 *
	 * @param c
	 *            the commit to start traversing from. The commit passed must be
	 *            from this same revision walker.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the commit supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to {@link #lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link #lookupCommit(AnyObjectId)}.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void MarkUninteresting(RevCommit c) {
		c.flags |= UNINTERESTING;
		CarryFlagsImpl(c);
		MarkStart(c);
	}

	/*
	 * Determine if a commit is reachable from another commit.
	 * <p>
	 * A commit <code>base</code> is an ancestor of <code>tip</code> if we can
	 * find a path of commits that leads from <code>tip</code> and ends at
	 * <code>base</code>.
	 * <p>
	 * This utility function resets the walker, inserts the two supplied
	 * commits, and then executes a walk until an answer can be obtained.
	 * Currently allocated RevFlags that have been added to RevCommit instances
	 * will be retained through the reset.
	 *
	 * @param base
	 *            commit the caller thinks is reachable from <code>tip</code>.
	 * @param tip
	 *            commit to start iteration from, and which is most likely a
	 *            descendant (child) of <code>base</code>.
	 * @return true if there is a path directly from <code>tip</code> to
	 *         <code>base</code> (and thus <code>base</code> is fully merged
	 *         into <code>tip</code>); false otherwise.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one or more of the next commit's parents are not available
	 *             from the object database, but were thought to be candidates
	 *             for traversal. This usually indicates a broken link.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             one or more of the next commit's parents are not actually
	 *             commit objects.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual bool IsMergedInto(RevCommit @base, RevCommit tip) {
		global::NGit.Revwalk.Filter.RevFilter oldRF = filter;
		global::NGit.Treewalk.Filter.TreeFilter oldTF = treeFilter;
		try {
			FinishDelayedFreeFlags();
			Reset(~freeFlags & APP_FLAGS);
			filter = global::NGit.Revwalk.Filter.RevFilter.MERGE_BASE;
			treeFilter = global::NGit.Treewalk.Filter.TreeFilter.ALL;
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

	/*
	 * Determine the Refs into which a commit is merged.
	 * <p>
	 * A commit is merged into a ref if we can find a path of commits that leads
	 * from that specific ref and ends at <code>commit</code>.
	 *
	 * @param commit
	 *            commit the caller thinks is reachable from <code>refs</code>.
	 * @param refs
	 *            refs to start iteration from, and which is most likely a
	 *            descendant (child) of <code>commit</code>.
	 * @return list of refs that are reachable from <code>commit</code>.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 5.12
	 */
	public virtual List<Ref> GetMergedInto(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, NullProgressMonitor.INSTANCE);
	}

	/*
	 * Determine the Refs into which a commit is merged.
	 * <p>
	 * A commit is merged into a ref if we can find a path of commits that leads
	 * from that specific ref and ends at <code>commit</code>.
	 *
	 * @param commit
	 *            commit the caller thinks is reachable from <code>refs</code>.
	 * @param refs
	 *            refs to start iteration from, and which is most likely a
	 *            descendant (child) of <code>commit</code>.
	 * @param monitor
	 *            the callback for progress and cancellation
	 * @return list of refs that are reachable from <code>commit</code>.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 5.12
	 */
	public virtual List<Ref> GetMergedInto(RevCommit commit, Collection<Ref> refs, ProgressMonitor monitor) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.EVALUATE_ALL, monitor);
	}

	/*
	 * Determine if a <code>commit</code> is merged into any of the given
	 * <code>refs</code>.
	 *
	 * @param commit
	 *            commit the caller thinks is reachable from <code>refs</code>.
	 * @param refs
	 *            refs to start iteration from, and which is most likely a
	 *            descendant (child) of <code>commit</code>.
	 * @return true if commit is merged into any of the refs; false otherwise.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 5.12
	 */
	public virtual bool IsMergedIntoAny(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.RETURN_ON_FIRST_FOUND, NullProgressMonitor.INSTANCE).Size() > 0;
	}

	/*
	 * Determine if a <code>commit</code> is merged into any of the given
	 * <code>revs</code>.
	 *
	 * @param commit
	 *            commit the caller thinks is reachable from <code>revs</code>.
	 * @param revs
	 *            commits to start iteration from, and which is most likely a
	 *            descendant (child) of <code>commit</code>.
	 * @return true if commit is merged into any of the revs; false otherwise.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 6.10.1
	 */
	public virtual bool IsMergedIntoAnyCommit(RevCommit commit, Collection<RevCommit> revs) {
		return GetCommitsMergedInto(commit, revs, RevWalk.GetMergedIntoStrategy.RETURN_ON_FIRST_FOUND, NullProgressMonitor.INSTANCE).Size() > 0;
	}

	/*
	 * Determine if a <code>commit</code> is merged into all of the given
	 * <code>refs</code>.
	 *
	 * @param commit
	 *            commit the caller thinks is reachable from <code>refs</code>.
	 * @param refs
	 *            refs to start iteration from, and which is most likely a
	 *            descendant (child) of <code>commit</code>.
	 * @return true if commit is merged into all of the refs; false otherwise.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 5.12
	 */
	public virtual bool IsMergedIntoAll(RevCommit commit, Collection<Ref> refs) {
		return GetMergedInto(commit, refs, RevWalk.GetMergedIntoStrategy.RETURN_ON_FIRST_NOT_FOUND, NullProgressMonitor.INSTANCE).Size() == refs.Size();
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
			Reset(~freeFlags & APP_FLAGS);
			filter = global::NGit.Revwalk.Filter.RevFilter.ALL;
			treeFilter = global::NGit.Treewalk.Filter.TreeFilter.ALL;
			// Make sure commit is parsed from commit-graph
			if ((needle.flags & PARSED) == 0) {
				needle.ParseHeaders(this);
			}
			int cutoff = needle.Generation;
			foreach (RevCommit c in haystacks) {
				if (monitor.IsCancelled) {
					return result;
				}
				monitor.Update(1);
				Reset(UNINTERESTING | TEMP_MARK);
				MarkStart(c);
				bool commitFound = false;
				RevCommit next;
				while ((next = Next()) != null && !monitor.IsCancelled) {
					if (next.Generation < cutoff) {
						MarkUninteresting(next);
						uninteresting.Add(next);
					}
					if (References.IsSameObject<RevCommit>(next, needle) || (next.flags & TEMP_MARK) != 0) {
						result.Add(c);
						if ((object)returnStrategy == (object)RevWalk.GetMergedIntoStrategy.RETURN_ON_FIRST_FOUND) {
							return result;
						}
						commitFound = true;
						c.flags |= TEMP_MARK;
						marked.Add(c);
						break;
					}
				}
				if (!commitFound) {
					MarkUninteresting(c);
					uninteresting.Add(c);
					if ((object)returnStrategy == (object)RevWalk.GetMergedIntoStrategy.RETURN_ON_FIRST_NOT_FOUND) {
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
				c.flags &= ~TEMP_MARK;
			}
		}
		return result;
	}

	/*
	 * Pop the next most recent commit.
	 *
	 * @return next most recent commit; null if traversal is over.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one or more of the next commit's parents are not available
	 *             from the object database, but were thought to be candidates
	 *             for traversal. This usually indicates a broken link.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             one or more of the next commit's parents are not actually
	 *             commit objects.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevCommit Next() {
		CheckCancelled();
		return pending.Next();
	}

	/*
	 * Set a progress monitor to cooperatively cancel this walk.
	 * <p>
	 * The walk periodically checks {@link ProgressMonitor#isCancelled()}
	 * during traversal and aborts with a
	 * {@link org.eclipse.jgit.errors.CancelledException} once the monitor
	 * reports cancellation.
	 *
	 * @param monitor
	 *            monitor to poll for cancellation, or {@code null} to stop
	 *            checking for cancellation.
	 * @since 7.8
	 */
	public virtual void SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor == null ? NullProgressMonitor.INSTANCE : monitor;
	}

	/*
	 * Check whether this walk has been cooperatively cancelled.
	 *
	 * @throws CancelledException
	 *             if the configured {@link ProgressMonitor} reports
	 *             cancellation, or if the current thread was interrupted.
	 */
	internal virtual void CheckCancelled() {
		if (monitor.IsCancelled || Thread.CurrentThread().IsInterrupted()) {
			throw new CancelledException(JGitText.Get().operationCanceled);
		}
	}

	/*
	 * Obtain the sort types applied to the commits returned.
	 *
	 * @return the sorting strategies employed. At least one strategy is always
	 *         used, but that strategy may be
	 *         {@link org.eclipse.jgit.revwalk.RevSort#NONE}.
	 */
	public virtual EnumSet<global::NGit.Revwalk.RevSort> RevSort => sorting.Clone();

	/*
	 * Check whether the provided sorting strategy is enabled.
	 *
	 * @param sort
	 *            a sorting strategy to look for.
	 * @return true if this strategy is enabled, false otherwise
	 */
	public virtual bool HasRevSort(global::NGit.Revwalk.RevSort sort) {
		return sorting.Contains(sort);
	}

	/*
	 * Select a single sorting strategy for the returned commits.
	 * <p>
	 * Disables all sorting strategies, then enables only the single strategy
	 * supplied by the caller.
	 *
	 * @param s
	 *            a sorting strategy to enable.
	 */
	public virtual void Sort(global::NGit.Revwalk.RevSort s) {
		AssertNotStarted();
		sorting.Clear();
		sorting.Add(s);
	}

	/*
	 * Add or remove a sorting strategy for the returned commits.
	 * <p>
	 * Multiple strategies can be applied at once, in which case some strategies
	 * may take precedence over others. As an example,
	 * {@link org.eclipse.jgit.revwalk.RevSort#TOPO} must take precedence over
	 * {@link org.eclipse.jgit.revwalk.RevSort#COMMIT_TIME_DESC}, otherwise it
	 * cannot enforce its ordering.
	 *
	 * @param s
	 *            a sorting strategy to enable or disable.
	 * @param use
	 *            true if this strategy should be used, false if it should be
	 *            removed.
	 */
	public virtual void Sort(global::NGit.Revwalk.RevSort s, bool use) {
		AssertNotStarted();
		if (use) {
			sorting.Add(s);
		}
		else {
			sorting.Remove(s);
		}
		if (sorting.Size() > 1) {
			sorting.Remove(global::NGit.Revwalk.RevSort.NONE);
		}
		else if (sorting.IsEmpty()) {
			sorting.Add(global::NGit.Revwalk.RevSort.NONE);
		}
	}

	/*
	 * Get the currently configured commit filter.
	 *
	 * @return the current filter. Never null as a filter is always needed.
	 */
	public virtual global::NGit.Revwalk.Filter.RevFilter RevFilter {
		get {
			return filter;
		}
		/*
		 * Set the commit filter for this walker.
		 * <p>
		 * Multiple filters may be combined by constructing an arbitrary tree of
		 * <code>AndRevFilter</code> or <code>OrRevFilter</code> instances to
		 * describe the boolean expression required by the application. Custom
		 * filter implementations may also be constructed by applications.
		 * <p>
		 * Note that filters are not thread-safe and may not be shared by concurrent
		 * RevWalk instances. Every RevWalk must be supplied its own unique filter,
		 * unless the filter implementation specifically states it is (and always
		 * will be) thread-safe. Callers may use
		 * {@link org.eclipse.jgit.revwalk.filter.RevFilter#clone()} to create a
		 * unique filter tree for this RevWalk instance.
		 *
		 * @param newFilter
		 *            the new filter. If null the special
		 *            {@link org.eclipse.jgit.revwalk.filter.RevFilter#ALL} filter
		 *            will be used instead, as it matches every commit.
		 * @see org.eclipse.jgit.revwalk.filter.AndRevFilter
		 * @see org.eclipse.jgit.revwalk.filter.OrRevFilter
		 */
		set {
			AssertNotStarted();
			filter = value != null ? value : global::NGit.Revwalk.Filter.RevFilter.ALL;
		}
	}

	/*
	 * Get the tree filter used to simplify commits by modified paths.
	 *
	 * @return the current filter. Never null as a filter is always needed. If
	 *         no filter is being applied
	 *         {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ALL} is
	 *         returned.
	 */
	public virtual global::NGit.Treewalk.Filter.TreeFilter TreeFilter {
		get {
			return treeFilter;
		}
		/*
		 * Set the tree filter used to simplify commits by modified paths.
		 * <p>
		 * If null or {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ALL} the
		 * path limiter is removed. Commits will not be simplified.
		 * <p>
		 * If non-null and not
		 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ALL} then the tree
		 * filter will be installed. Commits will have their ancestry simplified to
		 * hide commits that do not contain tree entries matched by the filter,
		 * unless {@code setRewriteParents(false)} is called.
		 * <p>
		 * Usually callers should be inserting a filter graph including
		 * {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ANY_DIFF} along with
		 * one or more {@link org.eclipse.jgit.treewalk.filter.PathFilter}
		 * instances.
		 *
		 * @param newFilter
		 *            new filter. If null the special
		 *            {@link org.eclipse.jgit.treewalk.filter.TreeFilter#ALL} filter
		 *            will be used instead, as it matches everything.
		 * @see org.eclipse.jgit.treewalk.filter.PathFilter
		 */
		set {
			AssertNotStarted();
			treeFilter = value != null ? value : global::NGit.Treewalk.Filter.TreeFilter.ALL;
		}
	}

	/*
	 * Set whether to rewrite parent pointers when filtering by modified paths.
	 * <p>
	 * By default, when {@link #setTreeFilter(TreeFilter)} is called with non-
	 * null and non-{@link org.eclipse.jgit.treewalk.filter.TreeFilter#ALL}
	 * filter, commits will have their ancestry simplified and parents rewritten
	 * to hide commits that do not match the filter.
	 * <p>
	 * This behavior can be bypassed by passing false to this method.
	 *
	 * @param rewrite
	 *            whether to rewrite parents; defaults to true.
	 * @since 3.4
	 */
	public virtual void SetRewriteParents(bool rewrite) {
		rewriteParents = rewrite;
	}

	internal virtual bool RewriteParents => rewriteParents;

	/*
	 * Get stats recorded within the RevFilter used in the RevWalk.
	 *
	 * @return {@link RevFilterStats} with stats recorded by RevFilters.
	 *
	 * @since 7.8
	 */
	public virtual RevWalk.RevFilterStats GetRevFilterStats() {
		return revFilterStats;
	}

	/*
	 * Should the body of a commit or tag be retained after parsing its headers?
	 * <p>
	 * Usually the body is always retained, but some application code might not
	 * care and would prefer to discard the body of a commit as early as
	 * possible, to reduce memory usage.
	 * <p>
	 * True by default on {@link org.eclipse.jgit.revwalk.RevWalk} and false by
	 * default for {@link org.eclipse.jgit.revwalk.ObjectWalk}.
	 *
	 * @return true if the body should be retained; false it is discarded.
	 */
	public virtual bool RetainBody {
		get {
			return retainBody;
		}
		/*
		 * Set whether or not the body of a commit or tag is retained.
		 * <p>
		 * If a body of a commit or tag is not retained, the application must call
		 * {@link #parseBody(RevObject)} before the body can be safely accessed
		 * through the type specific access methods.
		 * <p>
		 * True by default on {@link org.eclipse.jgit.revwalk.RevWalk} and false by
		 * default for {@link org.eclipse.jgit.revwalk.ObjectWalk}.
		 *
		 * @param retain
		 *            true to retain bodies; false to discard them early.
		 */
		set {
			retainBody = value;
		}
	}

	/*
	 * Whether only first-parent links should be followed when walking
	 *
	 * @return whether only first-parent links should be followed when walking.
	 *
	 * @since 5.5
	 */
	public virtual bool IsFirstParent {
		get {
			return firstParent;
		}
		/*
		 * Set whether or not only first parent links should be followed.
		 * <p>
		 * If set, second- and higher-parent links are not traversed at all.
		 * <p>
		 * This must be called prior to {@link #markStart(RevCommit)}.
		 *
		 * @param enable
		 *            true to walk only first-parent links.
		 *
		 * @since 5.5
		 */
		set {
			AssertNotStarted();
			AssertNoCommitsMarkedStart();
			firstParent = value;
			queue = NewDateRevQueue(firstParent);
			pending = new StartGenerator(this);
		}
	}

	/*
	 * Locate a reference to a blob without loading it.
	 * <p>
	 * The blob may or may not exist in the repository. It is impossible to tell
	 * from this method's return value.
	 *
	 * @param id
	 *            name of the blob object.
	 * @return reference to the blob object. Never null.
	 */
	public virtual RevBlob LookupBlob(AnyObjectId id) {
		RevBlob c = (RevBlob)objects.Get(id);
		if (c == null) {
			c = new RevBlob(id);
			objects.Add<RevBlob>(c);
		}
		return c;
	}

	/*
	 * Locate a reference to a tree without loading it.
	 * <p>
	 * The tree may or may not exist in the repository. It is impossible to tell
	 * from this method's return value.
	 *
	 * @param id
	 *            name of the tree object.
	 * @return reference to the tree object. Never null.
	 */
	public virtual RevTree LookupTree(AnyObjectId id) {
		RevTree c = (RevTree)objects.Get(id);
		if (c == null) {
			c = new RevTree(id);
			objects.Add<RevTree>(c);
		}
		return c;
	}

	/*
	 * Locate a reference to a commit without loading it.
	 * <p>
	 * The commit may or may not exist in the repository. It is impossible to
	 * tell from this method's return value.
	 * <p>
	 * See {@link #parseHeaders(RevObject)} and {@link #parseBody(RevObject)}
	 * for loading contents.
	 *
	 * @param id
	 *            name of the commit object.
	 * @return reference to the commit object. Never null.
	 */
	public virtual RevCommit LookupCommit(AnyObjectId id) {
		RevCommit c = (RevCommit)objects.Get(id);
		if (c == null) {
			c = CreateCommit(id);
			objects.Add<RevCommit>(c);
		}
		return c;
	}

	/*
	 * This method is intended to be invoked only by
	 * {@link RevCommit#parseInGraph(RevWalk)}, in order to give commit the
	 * correct graphPosition before accessing the commit-graph. In this way, the
	 * headers of the commit can be obtained in constant time.
	 *
	 * @param id
	 *            name of the commit object.
	 * @param graphPos
	 *            the position in the commit-graph of the object.
	 * @return reference to the commit object. Never null.
	 * @since 6.5
	 */
	protected internal virtual RevCommit LookupCommit(AnyObjectId id, int graphPos) {
		RevCommit c = (RevCommit)objects.Get(id);
		if (c == null) {
			c = CreateCommit(id, graphPos);
			objects.Add<RevCommit>(c);
		}
		return c;
	}

	/*
	 * Locate a reference to a tag without loading it.
	 * <p>
	 * The tag may or may not exist in the repository. It is impossible to tell
	 * from this method's return value.
	 *
	 * @param id
	 *            name of the tag object.
	 * @return reference to the tag object. Never null.
	 */
	public virtual RevTag LookupTag(AnyObjectId id) {
		RevTag c = (RevTag)objects.Get(id);
		if (c == null) {
			c = new RevTag(id);
			objects.Add<RevTag>(c);
		}
		return c;
	}

	/*
	 * Locate a reference to any object without loading it.
	 * <p>
	 * The object may or may not exist in the repository. It is impossible to
	 * tell from this method's return value.
	 *
	 * @param id
	 *            name of the object.
	 * @param type
	 *            type of the object. Must be a valid Git object type.
	 * @return reference to the object. Never null.
	 */
	public virtual RevObject LookupAny(AnyObjectId id, int type) {
		RevObject r = objects.Get(id);
		if (r == null) {
			switch (type) {
			case Constants.OBJ_COMMIT:
				r = CreateCommit(id);
				break;
			case Constants.OBJ_TREE:
				r = new RevTree(id);
				break;
			case Constants.OBJ_BLOB:
				r = new RevBlob(id);
				break;
			case Constants.OBJ_TAG:
				r = new RevTag(id);
				break;
			default:
				throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidGitType, Integer.ValueOf(type)));
			}
			objects.Add<RevObject>(r);
		}
		return r;
	}

	/*
	 * Locate an object that was previously allocated in this walk.
	 *
	 * @param id
	 *            name of the object.
	 * @return reference to the object if it has been previously located;
	 *         otherwise null.
	 */
	public virtual RevObject LookupOrNull(AnyObjectId id) {
		return objects.Get(id);
	}

	/*
	 * Locate a reference to a commit and immediately parse its content.
	 * <p>
	 * Unlike {@link #lookupCommit(AnyObjectId)} this method only returns
	 * successfully if the commit object exists, is verified to be a commit, and
	 * was parsed without error.
	 *
	 * @param id
	 *            name of the commit object.
	 * @return reference to the commit object. Never null.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied commit does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the supplied id is not a commit or an annotated tag.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevCommit ParseCommit(AnyObjectId id) {
		RevObject c = Peel(ParseAny(id));
		if (!(c is RevCommit)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TYPE_COMMIT);
		}
		return (RevCommit)c;
	}

	/*
	 * Locate a reference to a tree.
	 * <p>
	 * This method only returns successfully if the tree object exists, is
	 * verified to be a tree.
	 *
	 * @param id
	 *            name of the tree object, or a commit or annotated tag that may
	 *            reference a tree.
	 * @return reference to the tree object. Never null.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied tree does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the supplied id is not a tree, a commit or an annotated tag.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevTree ParseTree(AnyObjectId id) {
		RevObject c = Peel(ParseAny(id));
		RevTree t;
		if (c is RevCommit) {
			t = ((RevCommit)c).Tree;
		}
		else if (!(c is RevTree)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TYPE_TREE);
		}
		else {
			t = (RevTree)c;
		}
		ParseHeaders(t);
		return t;
	}

	/*
	 * Locate a reference to an annotated tag and immediately parse its content.
	 * <p>
	 * Unlike {@link #lookupTag(AnyObjectId)} this method only returns
	 * successfully if the tag object exists, is verified to be a tag, and was
	 * parsed without error.
	 *
	 * @param id
	 *            name of the tag object.
	 * @return reference to the tag object. Never null.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied tag does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the supplied id is not a tag or an annotated tag.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevTag ParseTag(AnyObjectId id) {
		RevObject c = ParseAny(id);
		if (!(c is RevTag)) {
			throw new IncorrectObjectTypeException(id.ToObjectId(), Constants.TYPE_TAG);
		}
		return (RevTag)c;
	}

	/*
	 * Locate a reference to any object and immediately parse its headers.
	 * <p>
	 * This method only returns successfully if the object exists and was parsed
	 * without error. Parsing an object can be expensive as the type must be
	 * determined. For blobs this may mean the blob content was unpacked
	 * unnecessarily, and thrown away.
	 *
	 * @param id
	 *            name of the object.
	 * @return reference to the object. Never null.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied does not exist.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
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
		case Constants.OBJ_COMMIT:
			{
				RevCommit c = CreateCommit(id);
				c.ParseCanonical(this, GetCachedBytes(c, ldr));
				r = c;
				break;
			}
		case Constants.OBJ_TREE:
			{
				r = new RevTree(id);
				r.flags |= PARSED;
				break;
			}
		case Constants.OBJ_BLOB:
			{
				r = new RevBlob(id);
				r.flags |= PARSED;
				break;
			}
		case Constants.OBJ_TAG:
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
			return ldr.GetCachedBytes(5 * MB);
		}
		catch (LargeObjectException tooBig) {
			tooBig.SetObjectId(obj);
			throw tooBig;
		}
	}

	/*
	 * Get the commit-graph.
	 *
	 * @return the commit-graph. Never null.
	 * @since 6.5
	 */
	internal virtual global::NGit.Internal.Storage.Commitgraph.CommitGraph CommitGraph() {
		if (commitGraph == null) {
			try {
				commitGraph = reader != null ? reader.CommitGraph.OrElse(global::NGit.Internal.Storage.Commitgraph.CommitGraph.EMPTY) : global::NGit.Internal.Storage.Commitgraph.CommitGraph.EMPTY;
			}
			catch (System.IO.IOException e) {
				commitGraph = global::NGit.Internal.Storage.Commitgraph.CommitGraph.EMPTY;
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
				r.flags |= PARSED;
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

	/*
	 * Asynchronous object parsing.
	 *
	 * @param <T>
	 *            Type of returned {@code ObjectId}
	 * @param objectIds
	 *            objects to open from the object store. The supplied collection
	 *            must not be modified until the queue has finished.
	 * @param reportMissing
	 *            if true missing objects are reported by calling failure with a
	 *            MissingObjectException. This may be more expensive for the
	 *            implementation to guarantee. If false the implementation may
	 *            choose to report MissingObjectException, or silently skip over
	 *            the object with no warning.
	 * @return queue to read the objects from.
	 */
	public virtual AsyncRevObjectQueue ParseAny<T>(Iterable<T> objectIds, bool reportMissing) where T : ObjectId {
		List<T> need = new ArrayList<T>();
		List<T> have = new ArrayList<T>();
		foreach (T id in objectIds) {
			RevObject r = objects.Get(id);
			if ((r != null && (r.flags & PARSED) != 0) || (!RetainBody && CommitGraph().FindGraphPosition(id) >= 0)) {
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

	/*
	 * Ensure the object's critical headers have been parsed.
	 * <p>
	 * This method only returns successfully if the object exists and was parsed
	 * without error.
	 *
	 * @param obj
	 *            the object the caller needs to be parsed.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied does not exist.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void ParseHeaders(RevObject obj) {
		if ((obj.flags & PARSED) == 0) {
			obj.ParseHeaders(this);
		}
	}

	/*
	 * Ensure the object's full body content is available.
	 * <p>
	 * This method only returns successfully if the object exists and was parsed
	 * without error.
	 *
	 * @param obj
	 *            the object the caller needs to be parsed.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied does not exist.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual void ParseBody(RevObject obj) {
		obj.ParseBody(this);
	}

	/*
	 * Peel back annotated tags until a non-tag object is found.
	 *
	 * @param obj
	 *            the starting object.
	 * @return If {@code obj} is not an annotated tag, {@code obj}. Otherwise
	 *         the first non-tag object that {@code obj} references. The
	 *         returned object's headers have been parsed.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             a referenced object cannot be found.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 */
	public virtual RevObject Peel(RevObject obj) {
		while (obj is RevTag) {
			ParseHeaders(obj);
			obj = ((RevTag)obj).Object;
		}
		ParseHeaders(obj);
		return obj;
	}

	/*
	 * Create a new flag for application use during walking.
	 * <p>
	 * Applications are only assured to be able to create 24 unique flags on any
	 * given revision walker instance. Any flags beyond 24 are offered only if
	 * the implementation has extra free space within its internal storage.
	 *
	 * @param name
	 *            description of the flag, primarily useful for debugging.
	 * @return newly constructed flag instance.
	 * @throws java.lang.IllegalArgumentException
	 *             too many flags have been reserved on this revision walker.
	 */
	public virtual RevFlag NewFlag(string name) {
		int m = AllocFlag();
		return new RevFlag(this, name, m);
	}

	internal virtual int AllocFlag() {
		if (freeFlags == 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagsAlreadyCreated, Integer.ValueOf(32 - RESERVED_FLAGS)));
		}
		int m = Integer.LowestOneBit(freeFlags);
		freeFlags &= ~m;
		return m;
	}

	/*
	 * Automatically carry a flag from a child commit to its parents.
	 * <p>
	 * A carried flag is copied from the child commit onto its parents when the
	 * child commit is popped from the lowest level of walk's internal graph.
	 *
	 * @param flag
	 *            the flag to carry onto parents, if set on a descendant.
	 */
	public virtual void Carry(RevFlag flag) {
		if ((freeFlags & flag.mask) != 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagIsDisposed, flag.name));
		}
		if (flag.walker != this) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagNotFromThis, flag.name));
		}
		carryFlags |= flag.mask;
	}

	/*
	 * Automatically carry flags from a child commit to its parents.
	 * <p>
	 * A carried flag is copied from the child commit onto its parents when the
	 * child commit is popped from the lowest level of walk's internal graph.
	 *
	 * @param set
	 *            the flags to carry onto parents, if set on a descendant.
	 */
	public virtual void Carry(Collection<RevFlag> set) {
		foreach (RevFlag flag in set) {
			Carry(flag);
		}
	}

	/*
	 * Preserve a RevFlag during all {@code reset} methods.
	 * <p>
	 * Calling {@code retainOnReset(flag)} avoids needing to pass the flag
	 * during each {@code resetRetain()} invocation on this instance.
	 * <p>
	 * Clearing flags marked retainOnReset requires disposing of the flag with
	 * {@code #disposeFlag(RevFlag)} or disposing of the entire RevWalk by
	 * {@code #dispose()}.
	 *
	 * @param flag
	 *            the flag to retain during all resets.
	 * @since 3.6
	 */
	public void RetainOnReset(RevFlag flag) {
		if ((freeFlags & flag.mask) != 0) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagIsDisposed, flag.name));
		}
		if (flag.walker != this) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().flagNotFromThis, flag.name));
		}
		retainOnReset |= flag.mask;
	}

	/*
	 * Preserve a set of RevFlags during all {@code reset} methods.
	 * <p>
	 * Calling {@code retainOnReset(set)} avoids needing to pass the flags
	 * during each {@code resetRetain()} invocation on this instance.
	 * <p>
	 * Clearing flags marked retainOnReset requires disposing of the flag with
	 * {@code #disposeFlag(RevFlag)} or disposing of the entire RevWalk by
	 * {@code #dispose()}.
	 *
	 * @param flags
	 *            the flags to retain during all resets.
	 * @since 3.6
	 */
	public void RetainOnReset(Collection<RevFlag> flags) {
		foreach (RevFlag f in flags) {
			RetainOnReset(f);
		}
	}

	/*
	 * Allow a flag to be recycled for a different use.
	 * <p>
	 * Recycled flags always come back as a different Java object instance when
	 * assigned again by {@link #newFlag(String)}.
	 * <p>
	 * If the flag was previously being carried, the carrying request is
	 * removed. Disposing of a carried flag while a traversal is in progress has
	 * an undefined behavior.
	 *
	 * @param flag
	 *            the to recycle.
	 */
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

	/*
	 * Arrange for flags to be recycled at the next {@code reset}.
	 * <p>
	 * Unlike {@link #freeFlag(int)}, this <em>always</em> defers: the flags
	 * join the {@link #delayFreeFlags} set and are only returned to the
	 * {@link #freeFlags} by an invocation of a {@code reset} method. If the
	 * flags were marked {@code retainOnReset}, that request is cleared.
	 * <p>
	 * <strong>Only call this while a {@link Generator} is under
	 * construction</strong> - i.e. from within the call chain of
	 * {@link StartGenerator#next()}. At that point {@link #pending} is still
	 * the {@link StartGenerator}, so {@link #isNotStarted()} reports
	 * {@code true} and {@link #freeFlag(int)} would return the flags to
	 * {@link #freeFlags} immediately. The next {@link #newFlag(String)} would
	 * then hand the same bits to an unrelated caller, silently corrupting both
	 * walks. Calling this from anywhere else is almost certainly a mistake; use
	 * {@link #disposeFlag(RevFlag)} instead.
	 *
	 * @param mask
	 *            the flag bits to recycle at the next {@code reset}.
	 */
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

	/*
	 * Resets internal state and allows this instance to be used again.
	 * <p>
	 * Unlike {@link #dispose()} previously acquired RevObject (and RevCommit)
	 * instances are not invalidated. RevFlag instances are not invalidated, but
	 * are removed from all RevObjects.
	 */
	public void Reset() {
		Reset(0);
	}

	/*
	 * Resets internal state and allows this instance to be used again.
	 * <p>
	 * Unlike {@link #dispose()} previously acquired RevObject (and RevCommit)
	 * instances are not invalidated. RevFlag instances are not invalidated, but
	 * are removed from all RevObjects.
	 *
	 * @param retainFlags
	 *            application flags that should <b>not</b> be cleared from
	 *            existing commit objects.
	 */
	public void ResetRetain(RevFlagSet retainFlags) {
		Reset(retainFlags.mask);
	}

	/*
	 * Resets internal state and allows this instance to be used again.
	 * <p>
	 * Unlike {@link #dispose()} previously acquired RevObject (and RevCommit)
	 * instances are not invalidated. RevFlag instances are not invalidated, but
	 * are removed from all RevObjects.
	 * <p>
	 * See {@link #retainOnReset(RevFlag)} for an alternative that does not
	 * require passing the flags during each reset.
	 *
	 * @param retainFlags
	 *            application flags that should <b>not</b> be cleared from
	 *            existing commit objects.
	 */
	public void ResetRetain(params RevFlag[] retainFlags) {
		int mask = 0;
		foreach (RevFlag flag in retainFlags) {
			mask |= flag.mask;
		}
		Reset(mask);
	}

	/*
	 * Resets internal state and allows this instance to be used again.
	 * <p>
	 * Unlike {@link #dispose()} previously acquired RevObject (and RevCommit)
	 * instances are not invalidated. RevFlag instances are not invalidated, but
	 * are removed from all RevObjects. The value of {@code firstParent} is
	 * retained.
	 *
	 * @param retainFlags
	 *            application flags that should <b>not</b> be cleared from
	 *            existing commit objects.
	 */
	protected internal virtual void Reset(int retainFlags) {
		FinishDelayedFreeFlags();
		retainFlags |= PARSED | retainOnReset;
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

	/*
	 * Dispose all internal state and invalidate all RevObject instances.
	 * <p>
	 * All RevObject (and thus RevCommit, etc.) instances previously acquired
	 * from this RevWalk are invalidated by a dispose call. Applications must
	 * not retain or use RevObject instances obtained prior to the dispose call.
	 * All RevFlag instances are also invalidated, and must not be reused.
	 */
	public virtual void DoDispose() {
		reader.Close();
		freeFlags = APP_FLAGS;
		delayFreeFlags = 0;
		retainOnReset = 0;
		carryFlags = UNINTERESTING;
		firstParent = false;
		objects.Clear();
		roots.Clear();
		queue = NewDateRevQueue(firstParent);
		pending = new StartGenerator(this);
		shallowCommitsInitialized = false;
		revFilterStats = new RevWalk.RevFilterStats();
	}

	/*
	 * Like {@link #next()}, but if a checked exception is thrown during the
	 * walk it is rethrown as a {@link RevWalkException}.
	 *
	 * @throws RevWalkException
	 *             if an {@link IOException} was thrown.
	 * @return next most recent commit; null if traversal is over.
	 */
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

	/*
	 * {@inheritDoc}
	 * <p>
	 * Returns an Iterator over the commits of this walker.
	 * <p>
	 * The returned iterator is only useful for one walk. If this RevWalk gets
	 * reset a new iterator must be obtained to walk over the new results.
	 * <p>
	 * Applications must not use both the Iterator and the {@link #next()} API
	 * at the same time. Pick one API and use that for the entire walk.
	 * <p>
	 * If a checked exception is thrown during the walk (see {@link #next()}) it
	 * is rethrown from the Iterator as a {@link RevWalkException}.
	 *
	 * @see RevWalkException
	 */
	public virtual global::Sharpen.Iterator<RevCommit> Iterator() {
		RevCommit first = NextForIterator();
		return new Iterator_3(this, first);
	}

	/*
	 * Throws an exception if we have started producing output.
	 */
	protected internal virtual void AssertNotStarted() {
		if (IsNotStarted) {
			return;
		}
		throw new System.InvalidOperationException(JGitText.Get().outputHasAlreadyBeenStarted);
	}

	/*
	 * Throws an exception if any commits have been marked as start.
	 * <p>
	 * If {@link #markStart(RevCommit)} has already been called,
	 * {@link #reset()} can be called to satisfy this condition.
	 *
	 * @since 5.5
	 */
	protected internal virtual void AssertNoCommitsMarkedStart() {
		if (roots.IsEmpty()) {
			return;
		}
		throw new System.InvalidOperationException(JGitText.Get().commitsHaveAlreadyBeenMarkedAsStart);
	}

	private bool IsNotStarted => pending is StartGenerator;

	/*
	 * Create and return an {@link org.eclipse.jgit.revwalk.ObjectWalk} using
	 * the same objects.
	 * <p>
	 * Prior to using this method, the caller must reset this RevWalk to clean
	 * any flags that were used during the last traversal.
	 * <p>
	 * The returned ObjectWalk uses the same ObjectReader, internal object pool,
	 * and free RevFlags. Once the ObjectWalk is created, this RevWalk should
	 * not be used anymore.
	 *
	 * @return a new walk, using the exact same object pool.
	 */
	public virtual ObjectWalk ToObjectWalkWithSameObjects() {
		ObjectWalk ow = new ObjectWalk(reader);
		RevWalk rw = ow;
		rw.objects = objects;
		rw.freeFlags = freeFlags;
		return ow;
	}

	/*
	 * Construct a new unparsed commit for the given object.
	 *
	 * @param id
	 *            the object this walker requires a commit reference for.
	 * @return a new unparsed reference for the object.
	 *
	 * @nooverride Since 7.8 This method is not intended to be re-implemented or
	 *             extended by clients. Override
	 *             {@link #createCommit(AnyObjectId, int)} instead.
	 */
	protected internal virtual RevCommit CreateCommit(AnyObjectId id) {
		return CreateCommit(id, CommitGraph().FindGraphPosition(id));
	}

	/*
	 * Construct a new unparsed commit for the given object.
	 *
	 * @param id
	 *            the object this walker requires a commit reference for.
	 * @param graphPos
	 *            the position of the commit in the commit graph or {@code -1}
	 *            if the commit is not present in the commit graph
	 * @return a new unparsed reference for the object.
	 * @since 7.8
	 */
	protected internal virtual RevCommit CreateCommit(AnyObjectId id, int graphPos) {
		return new RevCommit(id, graphPos);
	}

	internal virtual void CarryFlagsImpl(RevCommit c) {
		int carry = c.flags & carryFlags;
		if (carry != 0) {
			RevCommit.CarryFlags(c, carry);
		}
	}

	/*
	 * Assume additional commits are shallow (have no parents).
	 * <p>
	 * This method is a No-op if the collection is empty.
	 *
	 * @param ids
	 *            commits that should be treated as shallow commits, in addition
	 *            to any commits already known to be shallow by the repository.
	 * @since 3.3
	 */
	public virtual void AssumeShallow<T0_>(Collection<T0_> ids) where T0_ : ObjectId {
		foreach (ObjectId id in ids) {
			LookupCommit(id).parents = RevCommit.NO_PARENTS;
		}
	}

	/*
	 * Reads the "shallow" file and applies it by setting the parents of shallow
	 * commits to an empty array.
	 * <p>
	 * There is a sequencing problem if the first commit being parsed is a
	 * shallow commit, since {@link RevCommit#parseCanonical(RevWalk, byte[])}
	 * calls this method before its callers add the new commit to the
	 * {@link RevWalk#objects} map. That means a call from this method to
	 * {@link #lookupCommit(AnyObjectId)} fails to find that commit and creates
	 * a new one, which is promptly discarded.
	 * <p>
	 * To avoid that, {@link RevCommit#parseCanonical(RevWalk, byte[])} passes
	 * its commit to this method, so that this method can apply the shallow
	 * state to it directly and avoid creating the duplicate commit object.
	 *
	 * @param rc
	 *            the initial commit being parsed
	 * @throws IOException
	 *             if the shallow commits file can't be read
	 */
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
				rc.parents = RevCommit.NO_PARENTS;
			}
			else {
				LookupCommit(id).parents = RevCommit.NO_PARENTS;
			}
		}
	}

	/*
	 * Statistics related RevFilter collected during the lifecycle of RevWalk.
	 *
	 * @since 7.8
	 */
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

		/*
		 * Increment the numMergeCommitsUsedBaseParentAsRedirect count
		 */
		public void IncrementNumMergeCommitsUsedBaseParentAsRedirect() {
			numMergeCommitsUsedBaseParentAsRedirect++;
		}

		/*
		 * Increment the numMergeCommitsUsedPullRequestParentAsRedirect count
		 */
		public void IncrementNumMergeCommitsUsedPullRequestParentAsRedirect() {
			numMergeCommitsUsedPullRequestParentAsRedirect++;
		}

		/*
		 * Increment the numMergeCommitsHadNoDiffWithAnyInterestingParent count
		 */
		public void IncrementNumMergeCommitsHadNoDiffButNoInterestingParent() {
			numMergeCommitsHadNoDiffWithAnyInterestingParent++;
		}

		/*
		 * Increment the numMergeCommitsHadNoRedirect count
		 */
		public void IncrementNumMergeCommitsHadNoRedirect() {
			numMergeCommitsHadNoRedirect++;
		}

		/*
		 * Increment the changedPathFilterTruePositive count
		 */
		internal void IncrementChangedPathFilterTruePositive() {
			changedPathFilterTruePositive++;
		}

		/*
		 * Increment the changedPathFilterFalsePositive count
		 */
		internal void IncrementChangedPathFilterFalsePositive() {
			changedPathFilterFalsePositive++;
		}

		/*
		 * Increment the changedPathFilterNegative count
		 */
		internal void IncrementChangedPathFilterNegative() {
			changedPathFilterNegative++;
		}

		/*
		 * Increment the numCommitsThroughTreeRevFilter count
		 */
		internal void IncrementCommitsThroughTreeRevFilter() {
			numCommitsThroughTreeRevFilter++;
		}

		/*
		 * Increment the numTreesParsedInTreeRevFilter count
		 *
		 * @param numTrees
		 *            number of trees
		 */
		internal void IncrementNumTreesParsedInTreeRevFilter(int numTrees) {
			numTreesParsedInTreeRevFilter += numTrees;
		}

		/*
		 * Return the number of merge commits used the base parent to redirect
		 * the RevWalk
		 *
		 * @return count
		 */
		public long NumMergeCommitsUsedBaseParentAsRedirect => numMergeCommitsUsedBaseParentAsRedirect;

		/*
		 * Return the number of merge commits used a pull request parent to
		 * redirect the RevWalk
		 *
		 * @return count
		 */
		public long NumMergeCommitsUsedPullRequestParentAsRedirect => numMergeCommitsUsedPullRequestParentAsRedirect;

		/*
		 * Return the number of merge commits did not need be redirected
		 *
		 * @return count
		 */
		public long NumMergeCommitsHadNoRedirect => numMergeCommitsHadNoRedirect;

		/*
		 * Return the number of merge commits had no diff and had no interesting
		 * parent to redirect
		 *
		 * @return count
		 */
		public long NumMergeCommitsHadNoDiffWithAnyInterestingParent => numMergeCommitsHadNoDiffWithAnyInterestingParent;

		/*
		 * Return how many times a changed path filter correctly predicted that
		 * a path was changed in a commit, for statistics gathering purposes.
		 *
		 * @return count of true positives
		 */
		public long ChangedPathFilterTruePositive => changedPathFilterTruePositive;

		/*
		 * Return how many times a changed path filter wrongly predicted that a
		 * path was changed in a commit, for statistics gathering purposes.
		 *
		 * @return count of false positives
		 */
		public long ChangedPathFilterFalsePositive => changedPathFilterFalsePositive;

		/*
		 * Return how many times a changed path filter predicted that a path was
		 * not changed in a commit (allowing that commit to be skipped), for
		 * statistics gathering purposes.
		 *
		 * @return count of negatives
		 */
		public long ChangedPathFilterNegative => changedPathFilterNegative;

		/*
		 * Return how many times a commit was evaluated by treeRevFilter
		 *
		 * @return count of treeRevFilter include calls
		 */
		public long NumCommitsThroughTreeRevFilter => numCommitsThroughTreeRevFilter;

		/*
		 * Return how many times a tree was parsed within TreeRevFilter
		 *
		 * @return count of trees parsed within TreeRevFilter
		 */
		public long NumTreesParsedInTreeRevFilter => numTreesParsedInTreeRevFilter;
	}
}
