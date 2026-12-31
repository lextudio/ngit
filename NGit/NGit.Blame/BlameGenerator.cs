/*
 * Copyright (C) 2011, 2019 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using BlameCache = NGit.Blame.Cache.BlameCache;
using CacheRegion = NGit.Blame.Cache.CacheRegion;
using ChangedPathTreeFilter = NGit.Treewalk.Filter.ChangedPathTreeFilter;
using Constants = NGit.Constants;
using DiffAlgorithm = NGit.Diff.DiffAlgorithm;
using DiffEntry = NGit.Diff.DiffEntry;
using DirCache = NGit.Dircache.DirCache;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EditList = NGit.Diff.EditList;
using FileMode = NGit.FileMode;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using FilteredRenameDetector = NGit.Internal.Diff.FilteredRenameDetector;
using HistogramDiff = NGit.Diff.HistogramDiff;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using MutableObjectId = NGit.MutableObjectId;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PersonIdent = NGit.PersonIdent;
using RawText = NGit.Diff.RawText;
using RawTextComparator = NGit.Diff.RawTextComparator;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFlag = NGit.Revwalk.RevFlag;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Generate author information for lines based on a provided file.</summary>
/// <remarks>
/// <para>
/// Applications that want a simple one-shot computation of blame for a file
/// should use <see cref="BlameGenerator.ComputeBlameResult"/> to prepare the entire result in one
/// method call. This may block for significant time as the history of the
/// repository must be traversed until information is gathered for every line.
/// </para><para>
/// Applications that want more incremental update behavior may use either the
/// raw <see cref="BlameGenerator.Next"/> streaming approach supported by this class, or construct
/// a <see cref="BlameResult"/> using
/// <see cref="BlameResult.Create"/> and
/// incrementally construct the result with
/// <see cref="BlameResult.ComputeNext"/>.
/// </para><para>
/// This class is not thread-safe.
/// </para><para>
/// An instance of BlameGenerator can only be used once. To blame multiple files
/// the application must create a new BlameGenerator.
/// </para><para>
/// During blame processing there are two files involved:
/// </para><list type="bullet">
/// <item><description>result - The file whose lines are being examined. This is the revision
/// the user is trying to view blame/annotation information alongside of.</description></item>
/// <item><description>source - The file that was blamed with supplying one or more lines of
/// data into result. The source may be a different file path (due to copy or
/// rename). Source line numbers may differ from result line numbers due to lines
/// being added/removed in intermediate revisions.</description></item>
/// </list>
/// <para>
/// The blame algorithm is implemented by initially assigning responsibility for
/// all lines of the result to the starting commit. A difference against the
/// commit's ancestor is computed, and responsibility is passed to the ancestor
/// commit for any lines that are common. The starting commit is blamed only for
/// the lines that do not appear in the ancestor, if any. The loop repeats using
/// the ancestor, until there are no more lines to acquire information on, or the
/// file's creation point is discovered in history.</para>
/// </remarks>
public class BlameGenerator : AutoCloseable {
	private readonly global::NGit.Repository repository;

	private readonly PathFilter resultPath;

	private readonly MutableObjectId idBuf;

	/// <summary>Revision pool used to acquire commits from.</summary>
	private RevWalk revPool;

	/// <summary>Indicates the commit was put into the queue at least once.</summary>
	private RevFlag SEEN;

	private ObjectReader reader;

	private TreeWalk treeWalk;

	private DiffAlgorithm diffAlgorithm = new HistogramDiff();

	private RawTextComparator textComparator = RawTextComparator.DEFAULT;

	private global::NGit.Diff.RenameDetector renameDetector;

	/// <summary>Potential candidates, sorted by commit time descending.</summary>
	private Candidate queue;

	/// <summary>Number of lines that still need to be discovered.</summary>
	private int remaining;

	/// <summary>Blame is currently assigned to this source.</summary>
	private Candidate outCandidate;

	private Region outRegion;

	private readonly BlameCache blameCache;

	/// <summary>
	/// Blame in reverse order needs the source lines, but we don't have them in
	/// the cache. We need to ignore the cache in that case.
	/// </summary>
	private bool useCache = true;

	private readonly BlameGenerator.Stats stats = new BlameGenerator.Stats();

	private bool useCommitGraphOptimizations;

	private ChangedPathTreeFilter changedPathTreeFilter;

	private readonly TreeFilter.MutableBoolean changedPathFilterUsed = new TreeFilter.MutableBoolean();

	private Set<ObjectId> ignoreIds = Collections.EmptySet<ObjectId>();

	/// <summary>
	/// Create a blame generator for the repository and path (relative to
	/// repository)
	/// </summary>
	/// <param name="repository">repository to access revision data from.</param>
	/// <param name="path">
	/// initial path of the file to start scanning (relative to the
	///            repository).
	/// </param>
	public BlameGenerator(global::NGit.Repository repository, string path) : this(repository, path, null) {
	}

	/// <summary>
	/// Create a blame generator for the repository and path (relative to
	/// repository)
	/// </summary>
	/// <param name="repository">repository to access revision data from.</param>
	/// <param name="path">
	/// initial path of the file to start scanning (relative to the
	///            repository).
	/// </param>
	/// <param name="blameCache">
	/// previously calculated blames. This generator will *not*
	///            populate it, just consume it.
	/// </param>
	public BlameGenerator(global::NGit.Repository repository, string path, BlameCache blameCache) {
		this.repository = repository;
		this.resultPath = PathFilter.Create(path);
		idBuf = new MutableObjectId();
		SetFollowFileRenames(true);
		InitRevPool(false);
		remaining = -1;
		this.blameCache = blameCache;
	}

	private void InitRevPool(bool reverse) {
		if (queue != null) {
			throw new System.InvalidOperationException();
		}
		if (revPool != null) {
			revPool.Close();
		}
		if (reverse) {
			useCache = false;
			revPool = new ReverseWalk(Repository);
		}
		else {
			revPool = new RevWalk(Repository);
		}
		SEEN = revPool.NewFlag("SEEN");
		//$NON-NLS-1$
		reader = revPool.ObjectReader;
		treeWalk = new TreeWalk(reader);
		treeWalk.IsRecursive = true;
	}

	/// <summary>Get repository</summary>
	/// <value>repository being scanned for revision history</value>
	public virtual global::NGit.Repository Repository => repository;

	/// <summary>Get result path</summary>
	/// <value>path file path being processed</value>
	public virtual string ResultPath => resultPath.Path;

	/// <summary>Difference algorithm to use when comparing revisions.</summary>
	/// <param name="algorithm">a <see cref="DiffAlgorithm"/></param>
	/// <returns><c>this</c></returns>
	public virtual BlameGenerator SetDiffAlgorithm(DiffAlgorithm algorithm) {
		diffAlgorithm = algorithm;
		return this;
	}

	/// <summary>Text comparator to use when comparing revisions.</summary>
	/// <param name="comparator">a <see cref="RawTextComparator"/></param>
	/// <returns><c>this</c></returns>
	public virtual BlameGenerator SetTextComparator(RawTextComparator comparator) {
		textComparator = comparator;
		return this;
	}

	/// <summary>Enable (or disable) following file renames, on by default.</summary>
	/// <param name="follow">enable following.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If true renames are followed using the standard FollowFilter behavior
	/// used by RevWalk (which matches <c>git log --follow</c> in the C
	/// implementation). This is not the same as copy/move detection as
	/// implemented by the C implementation's of <c>git blame -M -C</c>.
	/// </remarks>
	public virtual BlameGenerator SetFollowFileRenames(bool follow) {
		if (follow) {
			renameDetector = new global::NGit.Diff.RenameDetector(Repository);
		}
		else {
			renameDetector = null;
		}
		return this;
	}

	/// <summary>Enable Commit Graph related optimizations.</summary>
	/// <param name="useCommitGraph">set useCommitGraphOptimizations.</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// If true, all commits will be parsed from Commit Graph if Commit Graph is
	/// available. Use ChangedPathFilter if available.
	/// </remarks>
	public virtual BlameGenerator SetUseCommitGraphOptimizations(bool useCommitGraph) {
		useCommitGraphOptimizations = useCommitGraph;
		changedPathTreeFilter = ChangedPathTreeFilter.Create(resultPath.Path);
		revPool.RetainBody = !useCommitGraph;
		return this;
	}

	/// <summary>
	/// Obtain the RenameDetector, allowing the application to configure its
	/// settings for rename score and breaking behavior.
	/// </summary>
	/// <value>
	/// the rename detector, or <c>null</c> if
	///         <c>setFollowFileRenames(false)</c>.
	/// </value>
	public virtual global::NGit.Diff.RenameDetector RenameDetector => renameDetector;

	/// <summary>Stats about this generator</summary>
	/// <returns>the stats of this generator</returns>
	public virtual BlameGenerator.Stats GetStats() {
		return stats;
	}

	/// <summary>Enable/disable the use of cache (if present). Enabled by default.</summary>
	/// <param name="useCache">should this generator use the cache.</param>
	/// <remarks>
	/// If caller need source line numbers, the generator cannot use the cache
	/// (source lines are not there). Use this method to disable the cache in
	/// that case.
	/// </remarks>
	public virtual void SetUseCache(bool useCache) {
		this.useCache = useCache;
	}

	/// <summary>Set revisions to ignore during blame.</summary>
	/// <param name="ids">
	/// a <c>java.util.Collection</c> of
	///            <see cref="ObjectId"/>.
	/// </param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// Revisions to ignore are applied during forward blame traversal. When an
	/// ignored commit is encountered, modified lines are transferred to the
	/// parent commit without attributing blame to the ignored revision.
	/// </remarks>
	public virtual BlameGenerator SetIgnoreRevs<T0_>(Collection<T0_> ids) where T0_ : ObjectId {
		if (ids != null && !ids.IsEmpty()) {
			this.ignoreIds = Collections.UnmodifiableSet<ObjectId>(new HashSet<ObjectId>(Collections.ListOf<ObjectId>(ids)));
		}
		else {
			this.ignoreIds = Collections.EmptySet<ObjectId>();
		}
		return this;
	}

	private bool IsIgnored(Candidate n) {
		return !ignoreIds.IsEmpty() && n.sourceCommit != null && !(n is Candidate.ReverseCandidate) && ignoreIds.Contains(n.sourceCommit.Id);
	}

	/// <summary>Push a candidate blob onto the generator's traversal stack.</summary>
	/// <param name="description">description of the blob revision, such as "Working Tree".</param>
	/// <param name="contents">contents of the file.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	/// <remarks>
	/// Candidates should be pushed in history order from oldest-to-newest.
	/// Applications should push the starting commit first, then the index
	/// revision (if the index is interesting), and finally the working tree copy
	/// (if the working tree is interesting).
	/// </remarks>
	public virtual BlameGenerator Push(string description, byte[] contents) {
		return Push(description, new RawText(contents));
	}

	/// <summary>Push a candidate blob onto the generator's traversal stack.</summary>
	/// <param name="description">description of the blob revision, such as "Working Tree".</param>
	/// <param name="contents">contents of the file.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	/// <remarks>
	/// Candidates should be pushed in history order from oldest-to-newest.
	/// Applications should push the starting commit first, then the index
	/// revision (if the index is interesting), and finally the working tree copy
	/// (if the working tree is interesting).
	/// </remarks>
	public virtual BlameGenerator Push(string description, RawText contents) {
		if (description == null) {
			description = JGitText.Get().blameNotCommittedYet;
		}
		Candidate.BlobCandidate c = new Candidate.BlobCandidate(Repository, description, resultPath);
		c.sourceText = contents;
		c.regionList = new Region(0, 0, contents.Size());
		remaining = contents.Size();
		Push(c);
		return this;
	}

	/// <summary>
	/// Pushes HEAD, index, and working tree as appropriate for blaming the file
	/// given in the constructor <see cref="BlameGenerator"/>
	/// against HEAD. Includes special handling in case the file is in conflict
	/// state from an unresolved merge conflict.
	/// </summary>
	/// <returns><c>this</c></returns>
	/// <exception cref="NoHeadException">if the repository has no HEAD</exception>
	/// <exception cref="System.IO.IOException">if an error occurs</exception>
	public virtual BlameGenerator PrepareHead() {
		global::NGit.Repository repo = Repository;
		ObjectId head = repo.Resolve(Constants.HEAD);
		if (head == null) {
			throw new NoHeadException(MessageFormat.Format(JGitText.Get().noSuchRefKnown, Constants.HEAD));
		}
		if (repo.IsBare) {
			return Push(null, head);
		}
		DirCache dc = repo.ReadDirCache();
		using (TreeWalk walk = new TreeWalk(repo))
		{
			walk.SetOperationType(TreeWalk.OperationType.CHECKIN_OP);
			FileTreeIterator iter = new FileTreeIterator(repo);
			int fileTree = walk.AddTree(iter);
			int indexTree = walk.AddTree(new DirCacheIterator(dc));
			iter.SetDirCacheIterator(walk, indexTree);
			walk.Filter = resultPath;
			walk.IsRecursive = true;
			if (!walk.Next()) {
				return this;
			}
			DirCacheIterator dcIter = walk.GetTree<DirCacheIterator>(indexTree, typeof(DirCacheIterator));
			if (dcIter == null) {
				// Not found in index
				return this;
			}
			iter = walk.GetTree<FileTreeIterator>(fileTree, typeof(FileTreeIterator));
			if (iter == null || !IsFile(iter.EntryRawMode)) {
				return this;
			}
			RawText inTree;
			long filteredLength = iter.GetEntryContentLength();
			using (InputStream stream = iter.OpenEntryStream())
			{
				inTree = new RawText(GetBytes(iter.EntryFile.GetPath(), stream, filteredLength));
			}
			DirCacheEntry indexEntry = dcIter.DirCacheEntry;
			if (indexEntry.Stage == DirCacheEntry.STAGE_0) {
				Push(null, head);
				Push(null, indexEntry.ObjectId);
				Push(null, inTree);
			}
			else {
				// Create a special candidate using the working tree file as
				// blob and HEAD and the MERGE_HEADs as parents.
				Candidate.HeadCandidate c = new Candidate.HeadCandidate(Repository, resultPath, GetHeads(repo, head));
				c.sourceText = inTree;
				c.regionList = new Region(0, 0, inTree.Size());
				remaining = inTree.Size();
				Push(c);
			}
		}
		return this;
	}

	private List<RevCommit> GetHeads(global::NGit.Repository repo, ObjectId head) {
		List<ObjectId> mergeIds = repo.ReadMergeHeads();
		if (mergeIds == null || mergeIds.IsEmpty()) {
			return Collections.SingletonList<RevCommit>(revPool.ParseCommit(head));
		}
		List<RevCommit> heads = new ArrayList<RevCommit>(mergeIds.Size() + 1);
		heads.Add(revPool.ParseCommit(head));
		foreach (ObjectId id in mergeIds) {
			heads.Add(revPool.ParseCommit(id));
		}
		return heads;
	}

	private static byte[] GetBytes(string path, InputStream @in, long maxLength) {
		if (maxLength > Integer.MAX_VALUE) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().fileIsTooLarge, path));
		}
		int max = (int)maxLength;
		byte[] buffer = new byte[max];
		int read = IO.ReadFully(@in, buffer, 0);
		if (read == max) {
			return buffer;
		}
		byte[] copy = new byte[read];
		JavaSystem.Arraycopy(buffer, 0, copy, 0, read);
		return copy;
	}

	/// <summary>Push a candidate object onto the generator's traversal stack.</summary>
	/// <param name="description">description of the blob revision, such as "Working Tree".</param>
	/// <param name="id">may be a commit or a blob.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	/// <remarks>
	/// Candidates should be pushed in history order from oldest-to-newest.
	/// Applications should push the starting commit first, then the index
	/// revision (if the index is interesting), and finally the working tree copy
	/// (if the working tree is interesting).
	/// </remarks>
	public virtual BlameGenerator Push(string description, AnyObjectId id) {
		ObjectLoader ldr = reader.Open(id);
		if (ldr.Type == Constants.OBJ_BLOB) {
			if (description == null) {
				description = JGitText.Get().blameNotCommittedYet;
			}
			Candidate.BlobCandidate c = new Candidate.BlobCandidate(Repository, description, resultPath);
			c.sourceBlob = id.ToObjectId();
			c.sourceText = new RawText(ldr.GetCachedBytes(Integer.MAX_VALUE));
			stats.blobsParsed++;
			c.regionList = new Region(0, 0, c.sourceText.Size());
			remaining = c.sourceText.Size();
			Push(c);
			return this;
		}
		RevCommit commit = revPool.ParseCommit(id);
		if (!Find(commit, resultPath)) {
			return this;
		}
		Candidate c_1 = new Candidate(Repository, commit, resultPath);
		c_1.sourceBlob = idBuf.ToObjectId();
		c_1.LoadText(reader);
		stats.blobsParsed++;
		c_1.regionList = new Region(0, 0, c_1.sourceText.Size());
		remaining = c_1.sourceText.Size();
		Push(c_1);
		return this;
	}

	/// <summary>Configure the generator to compute reverse blame (history of deletes).</summary>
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
	/// <remarks>
	/// <para>
	/// This method is expensive as it immediately runs a RevWalk over the
	/// history spanning the expression <c>start..end</c> (end being more recent
	/// than start) and then performs the equivalent operation as
	/// <see cref="BlameGenerator.Push"/> to begin blame traversal from the
	/// commit named by <c>start</c> walking forwards through history until
	/// <c>end</c> blaming line deletions.
	/// </para><para>
	/// A reverse blame may produce multiple sources for the same result line,
	/// each of these is a descendant commit that removed the line, typically
	/// this occurs when the same deletion appears in multiple side branches such
	/// as due to a cherry-pick. Applications relying on reverse should use
	/// <see cref="BlameResult"/> as it filters these duplicate
	/// sources and only remembers the first (oldest) deletion.</para>
	/// </remarks>
	public virtual BlameGenerator Reverse(AnyObjectId start, AnyObjectId end) {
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
	/// <remarks>
	/// <para>
	/// This method is expensive as it immediately runs a RevWalk over the
	/// history spanning the expression <c>start..end</c> (end being more recent
	/// than start) and then performs the equivalent operation as
	/// <see cref="BlameGenerator.Push"/> to begin blame traversal from the
	/// commit named by <c>start</c> walking forwards through history until
	/// <c>end</c> blaming line deletions.
	/// </para><para>
	/// A reverse blame may produce multiple sources for the same result line,
	/// each of these is a descendant commit that removed the line, typically
	/// this occurs when the same deletion appears in multiple side branches such
	/// as due to a cherry-pick. Applications relying on reverse should use
	/// <see cref="BlameResult"/> as it filters these duplicate
	/// sources and only remembers the first (oldest) deletion.</para>
	/// </remarks>
	public virtual BlameGenerator Reverse<T0_>(AnyObjectId start, Collection<T0_> end) where T0_ : ObjectId {
		InitRevPool(true);
		ReverseWalk.ReverseCommit result = (ReverseWalk.ReverseCommit)revPool.ParseCommit(start);
		if (!Find(result, resultPath)) {
			return this;
		}
		revPool.MarkUninteresting(result);
		foreach (ObjectId id in end) {
			revPool.MarkStart(revPool.ParseCommit(id));
		}
		while (revPool.Next() != null) {
			// just pump the queue
		}
		Candidate.ReverseCandidate c = new Candidate.ReverseCandidate(Repository, result, resultPath);
		c.sourceBlob = idBuf.ToObjectId();
		c.LoadText(reader);
		stats.blobsParsed++;
		c.regionList = new Region(0, 0, c.sourceText.Size());
		remaining = c.sourceText.Size();
		Push(c);
		return this;
	}

	/// <summary>Allocate a new RevFlag for use by the caller.</summary>
	/// <param name="name">unique name of the flag in the blame context.</param>
	/// <returns>the newly allocated flag.</returns>
	public virtual RevFlag NewFlag(string name) {
		return revPool.NewFlag(name);
	}

	/// <summary>Execute the generator in a blocking fashion until all data is ready.</summary>
	/// <returns>the complete result. Null if no file exists for the given path.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public virtual BlameResult ComputeBlameResult() {
		try {
			BlameResult r = BlameResult.Create(this);
			if (r != null) {
				r.ComputeAll();
			}
			return r;
		}
		finally {
			Close();
		}
	}

	/// <summary>Step the blame algorithm one iteration.</summary>
	/// <returns>
	/// true if the generator has found a region's source. The getSource*
	///         and <see cref="BlameGenerator.ResultStart"/>, <see cref="BlameGenerator.ResultEnd"/> methods
	///         can be used to inspect the region found. False if there are no
	///         more regions to describe.
	/// </returns>
	/// <exception cref="System.IO.IOException">repository cannot be read.</exception>
	public virtual bool Next() {
		// If there is a source still pending, produce the next region.
		if (outRegion != null) {
			Region r = outRegion;
			remaining -= r.length;
			if (r.next != null) {
				outRegion = r.next;
				return true;
			}
			if (outCandidate.queueNext != null) {
				return Result(outCandidate.queueNext);
			}
			outCandidate = null;
			outRegion = null;
		}
		// If there are no lines remaining, the entire result is done,
		// even if there are revisions still available for the path.
		if (remaining == 0) {
			return Done();
		}
		for (; ; ) {
			Candidate n = Pop();
			if (n == null) {
				return Done();
			}
			stats.candidatesVisited += 1;
			int pCnt = n.GetParentCount();
			if (pCnt == 1) {
				if (ProcessOne(n)) {
					return true;
				}
			}
			else if (1 < pCnt) {
				if (ProcessMerge(n)) {
					return true;
				}
			}
			else if (n is Candidate.ReverseCandidate) {
				// Do not generate a tip of a reverse. The region
				// survives and should not appear to be deleted.
			}
			else {
				// Root commit, with at least one surviving region.
				// Assign the remaining blame here.
				return Result(n);
			}
		}
	}

	private bool Done() {
		Close();
		return false;
	}

	private bool Result(Candidate n) {
		n.BeginResult(revPool);
		outCandidate = n;
		outRegion = n.regionList;
		return outRegion != null;
	}

	private bool ReverseResult(Candidate parent, Candidate source) {
		// On a reverse blame present the application the parent
		// (as this is what did the removals), however the region
		// list to enumerate is the source's surviving list.
		Candidate res = parent.Copy(parent.sourceCommit);
		res.regionList = source.regionList;
		return Result(res);
	}

	private Candidate Pop() {
		Candidate n = queue;
		if (n != null) {
			queue = n.queueNext;
			n.queueNext = null;
		}
		return n;
	}

	private void Push(Candidate.BlobCandidate toInsert) {
		Candidate c = queue;
		if (c != null) {
			c.Remove(SEEN);
			// will be pushed by toInsert
			c.regionList = null;
			toInsert.parent = c;
		}
		queue = toInsert;
	}

	private void Push(Candidate toInsert) {
		if (toInsert.Has(SEEN)) {
			// We have already added a Candidate for this commit to the queue,
			// this can happen if the commit is a merge base for two or more
			// parallel branches that were merged together.
			//
			// It is likely the candidate was not yet processed. The queue
			// sorts descending by commit time and usually descendant commits
			// have higher timestamps than the ancestors.
			//
			// Find the existing candidate and merge the new candidate's
			// region list into it.
			for (Candidate p = queue; p != null; p = p.queueNext) {
				if (p.CanMergeRegions(toInsert)) {
					p.MergeRegions(toInsert);
					return;
				}
			}
		}
		toInsert.Add(SEEN);
		// Insert into the queue using descending commit time, so
		// the most recent commit will pop next.
		int time = toInsert.Time;
		Candidate n = queue;
		if (n == null || time >= n.Time) {
			toInsert.queueNext = n;
			queue = toInsert;
			return;
		}
		for (Candidate p = n; ; p = n) {
			n = p.queueNext;
			if (n == null || time >= n.Time) {
				toInsert.queueNext = n;
				p.queueNext = toInsert;
				return;
			}
		}
	}

	private Candidate BlameFromCache(Candidate n) {
		if (blameCache == null || !useCache) {
			return null;
		}
		List<CacheRegion> cachedBlame = blameCache.Get(repository, n.sourceCommit, n.sourcePath.Path);
		if (cachedBlame == null) {
			return null;
		}
		BlameRegionMerger rb = new BlameRegionMerger(repository, revPool, cachedBlame, ignoreIds);
		Candidate blamed = rb.MergeCandidate(n);
		if (blamed == null) {
			return null;
		}
		stats.cacheHit = true;
		return blamed;
	}

	private bool ProcessOne(Candidate n) {
		RevCommit parent = n.GetParent(0);
		if (parent == null) {
			return Split(n.GetNextCandidate(0), n);
		}
		revPool.ParseHeaders(parent);
		if (useCommitGraphOptimizations) {
			RevCommit c = n.sourceCommit;
			string path = n.sourcePath.Path;
			if (!changedPathTreeFilter.Paths.Contains(path)) {
				changedPathTreeFilter.SetPaths(path);
			}
			changedPathFilterUsed.Reset();
			bool mightHaveChangedFile = changedPathTreeFilter.ShouldTreeWalk(c, revPool, changedPathFilterUsed);
			if (!mightHaveChangedFile) {
				// commit didn't change the file or renamed the file.
				stats.changedPathFilterNegative++;
				return BlameEntireRegionOnParent(n, parent);
			}
		}
		// parent has access to the same file
		if (Find(parent, n.sourcePath)) {
			if (idBuf.Equals(n.sourceBlob)) {
				if (changedPathFilterUsed.Get()) {
					stats.changedPathFilterFalsePositive++;
				}
				return BlameEntireRegionOnParent(n, parent);
			}
			if (changedPathFilterUsed.Get()) {
				stats.changedPathFilterTruePositive++;
			}
			return SplitBlameWithParent(n, parent);
		}
		if (n.sourceCommit == null) {
			return Result(n);
		}
		DiffEntry r = FindRename(parent, n.sourceCommit, n.sourcePath);
		if (r == null) {
			if (changedPathFilterUsed.Get()) {
				stats.changedPathFilterTruePositive++;
			}
			return Result(n);
		}
		if (0 == r.OldId.PrefixCompare(n.sourceBlob)) {
			if (changedPathFilterUsed.Get()) {
				stats.changedPathFilterTruePositive++;
			}
			// A 100% rename without any content change can also
			// skip directly to the parent.
			Candidate cached = BlameFromCache(n);
			if (n.regionList != null) {
				n.sourceCommit = parent;
				n.sourcePath = PathFilter.Create(r.OldPath);
				Push(n);
			}
			if (cached != null) {
				return Result(cached);
			}
			return false;
		}
		// commit renamed the file and made content change
		if (changedPathFilterUsed.Get()) {
			stats.changedPathFilterTruePositive++;
		}
		Candidate next = n.Create(Repository, parent, PathFilter.Create(r.OldPath));
		next.sourceBlob = r.OldId.ToObjectId();
		next.renameScore = r.Score;
		next.LoadText(reader);
		stats.blobsParsed++;
		return Split(next, n);
	}

	private bool BlameEntireRegionOnParent(Candidate n, RevCommit parent) {
		// File was not modified, blame parent.
		n.sourceCommit = parent;
		Push(n);
		return false;
	}

	private bool SplitBlameWithParent(Candidate n, RevCommit parent) {
		Candidate next = n.Create(Repository, parent, n.sourcePath);
		next.sourceBlob = idBuf.ToObjectId();
		next.LoadText(reader);
		stats.blobsParsed++;
		return Split(next, n);
	}

	private bool Split(Candidate parent, Candidate source) {
		EditList editList = diffAlgorithm.Diff<RawText>(textComparator, parent.sourceText, source.sourceText);
		if (editList.IsEmpty()) {
			// Ignoring whitespace (or some other special comparator) can
			// cause non-identical blobs to have an empty edit list. In
			// a case like this push the parent alone.
			parent.regionList = source.regionList;
			Push(parent);
			return false;
		}
		Candidate cached = BlameFromCache(source);
		if (cached != null && source.regionList == null) {
			return Result(cached);
		}
		bool isIgnored = IsIgnored(source);
		parent.TakeBlame(editList, source, isIgnored);
		if (parent.regionList != null) {
			Push(parent);
		}
		if (source.regionList != null) {
			if (source is Candidate.ReverseCandidate) {
				return ReverseResult(parent, source);
			}
			if (cached != null) {
				AppendCandidate(cached, source);
				return Result(cached);
			}
			return Result(source);
		}
		if (cached != null) {
			return Result(cached);
		}
		return false;
	}

	private static void AppendCandidate(Candidate head, Candidate tail) {
		Candidate c = head;
		while (c.queueNext != null) {
			c = c.queueNext;
		}
		c.queueNext = tail;
	}

	private bool ProcessMerge(Candidate n) {
		int pCnt = n.GetParentCount();
		// If any single parent exactly matches the merge, follow only
		// that one parent through history.
		ObjectId[] ids = null;
		for (int pIdx = 0; pIdx < pCnt; pIdx++) {
			RevCommit parent = n.GetParent(pIdx);
			revPool.ParseHeaders(parent);
			if (!Find(parent, n.sourcePath)) {
				continue;
			}
			if (!(n is Candidate.ReverseCandidate) && idBuf.Equals(n.sourceBlob)) {
				return BlameEntireRegionOnParent(n, parent);
			}
			if (ids == null) {
				ids = new ObjectId[pCnt];
			}
			ids[pIdx] = idBuf.ToObjectId();
		}
		// If rename detection is enabled, search for any relevant names.
		DiffEntry[] renames = null;
		if (renameDetector != null) {
			renames = new DiffEntry[pCnt];
			for (int pIdx = 0; pIdx < pCnt; pIdx++) {
				RevCommit parent = n.GetParent(pIdx);
				if (ids != null && ids[pIdx] != null) {
					continue;
				}
				DiffEntry r = FindRename(parent, n.sourceCommit, n.sourcePath);
				if (r == null) {
					continue;
				}
				if (n is Candidate.ReverseCandidate) {
					if (ids == null) {
						ids = new ObjectId[pCnt];
					}
					ids[pCnt] = r.OldId.ToObjectId();
				}
				else if (0 == r.OldId.PrefixCompare(n.sourceBlob)) {
					// A 100% rename without any content change can also
					// skip directly to the parent. Note this bypasses an
					// earlier parent that had the path (above) but did not
					// have an exact content match. For performance reasons
					// we choose to follow the one parent over trying to do
					// possibly both parents.
					n.sourcePath = PathFilter.Create(r.OldPath);
					return BlameEntireRegionOnParent(n, parent);
				}
				renames[pIdx] = r;
			}
		}
		// Construct the candidate for each parent.
		Candidate[] parents = new Candidate[pCnt];
		for (int pIdx = 0; pIdx < pCnt; pIdx++) {
			RevCommit parent = n.GetParent(pIdx);
			Candidate p;
			if (renames != null && renames[pIdx] != null) {
				p = n.Create(Repository, parent, PathFilter.Create(renames[pIdx].OldPath));
				p.renameScore = renames[pIdx].Score;
				p.sourceBlob = renames[pIdx].OldId.ToObjectId();
			}
			else if (ids != null && ids[pIdx] != null) {
				p = n.Create(Repository, parent, n.sourcePath);
				p.sourceBlob = ids[pIdx];
			}
			else {
				continue;
			}
			EditList editList;
			if (n is Candidate.ReverseCandidate && p.sourceBlob.Equals(n.sourceBlob)) {
				// This special case happens on ReverseCandidate forks.
				p.sourceText = n.sourceText;
				editList = new EditList(0);
			}
			else {
				p.LoadText(reader);
				stats.blobsParsed++;
				editList = diffAlgorithm.Diff<RawText>(textComparator, p.sourceText, n.sourceText);
			}
			if (editList.IsEmpty()) {
				// Ignoring whitespace (or some other special comparator) can
				// cause non-identical blobs to have an empty edit list. In
				// a case like this push the parent alone.
				if (n is Candidate.ReverseCandidate) {
					parents[pIdx] = p;
					continue;
				}
				p.regionList = n.regionList;
				n.regionList = null;
				parents[pIdx] = p;
				break;
			}
			p.TakeBlame(editList, n);
			// Only remember this parent candidate if there is at least
			// one region that was blamed on the parent.
			if (p.regionList != null) {
				// Reverse blame requires inverting the regions. This puts
				// the regions the parent deleted from us into the parent,
				// and retains the common regions to look at other parents
				// for deletions.
				if (n is Candidate.ReverseCandidate) {
					Region r = p.regionList;
					p.regionList = n.regionList;
					n.regionList = r;
				}
				parents[pIdx] = p;
			}
		}
		if (n is Candidate.ReverseCandidate) {
			// On a reverse blame report all deletions found in the children,
			// and pass on to them a copy of our region list.
			Candidate resultHead = null;
			Candidate resultTail = null;
			for (int pIdx = 0; pIdx < pCnt; pIdx++) {
				Candidate p = parents[pIdx];
				if (p == null) {
					continue;
				}
				if (p.regionList != null) {
					Candidate r = p.Copy(p.sourceCommit);
					if (resultTail != null) {
						resultTail.queueNext = r;
						resultTail = r;
					}
					else {
						resultHead = r;
						resultTail = r;
					}
				}
				if (n.regionList != null) {
					p.regionList = n.regionList.DeepCopy();
					Push(p);
				}
			}
			if (resultHead != null) {
				return Result(resultHead);
			}
			return false;
		}
		if (n.regionList != null && IsIgnored(n)) {
			// Any remaining regions represent conflict resolutions or new
			// edits authored directly in the merge commit itself (which did
			// not match any parent). Since this merge commit is ignored, we
			// must not blame it. Instead, transfer the leftover regions to
			// an active parent candidate so traversal continues upstream.
			Candidate target = null;
			for (int pIdx = 0; pIdx < pCnt; pIdx++) {
				if (parents[pIdx] != null) {
					target = parents[pIdx];
					break;
				}
			}
			if (target != null) {
				// Clamp residual coordinates within target's line bounds
				int maxTarget = (target.sourceText != null && target.sourceText.Size() > 0) ? target.sourceText.Size() - 1 : 0;
				for (Region r = n.regionList; r != null; r = r.next) {
					if (r.sourceStart > maxTarget) {
						r.sourceStart = maxTarget;
					}
				}
				target.MergeRegions(n);
			}
			else if (pCnt > 0) {
				RevCommit p0 = n.GetParent(0);
				PathFilter p0Path = (renames != null && renames[0] != null) ? PathFilter.Create(renames[0].OldPath) : n.sourcePath;
				if (Find(p0, p0Path)) {
					Candidate p = n.Create(Repository, p0, p0Path);
					p.sourceBlob = idBuf.ToObjectId();
					p.LoadText(reader);
					p.regionList = n.regionList;
					parents[0] = p;
				}
			}
			n.regionList = null;
		}
		// Push any parents that are still candidates.
		for (int pIdx = 0; pIdx < pCnt; pIdx++) {
			if (parents[pIdx] != null) {
				Push(parents[pIdx]);
			}
		}
		if (n.regionList != null) {
			return Result(n);
		}
		return false;
	}

	/// <summary>Get the revision blamed for the current region.</summary>
	/// <value>current revision being blamed.</value>
	/// <remarks>
	/// The source commit may be null if the line was blamed to an uncommitted
	/// revision, such as the working tree copy, or during a reverse blame if the
	/// line survives to the end revision (e.g. the branch tip).
	/// </remarks>
	public virtual RevCommit SourceCommit => outCandidate.sourceCommit;

	/// <summary>Get source author</summary>
	/// <value>current author being blamed</value>
	public virtual PersonIdent SourceAuthor => outCandidate.Author;

	/// <summary>Get source committer</summary>
	/// <value>current committer being blamed</value>
	public virtual PersonIdent SourceCommitter {
		get {
			RevCommit c = SourceCommit;
			return c != null ? c.CommitterIdent : null;
		}
	}

	/// <summary>Get source path</summary>
	/// <value>path of the file being blamed</value>
	public virtual string SourcePath => outCandidate.sourcePath.Path;

	/// <summary>Get rename score</summary>
	/// <value>rename score if a rename occurred in <see cref="BlameGenerator.SourceCommit"/></value>
	public virtual int RenameScore => outCandidate.renameScore;

	/// <summary>
	/// Get first line of the source data that has been blamed for the current
	/// region
	/// </summary>
	/// <value>
	/// first line of the source data that has been blamed for the
	///         current region. This is line number of where the region was added
	///         during <see cref="BlameGenerator.SourceCommit"/> in file
	///         <see cref="BlameGenerator.SourcePath"/>.
	/// </value>
	/// <remarks>
	/// This value is not reliable when the generator is reusing cached values.
	/// Cache doesn't keep the source lines, the returned value is based on the
	/// result and can be off if the region moved in previous commits.
	/// </remarks>
	public virtual int SourceStart => outRegion.sourceStart;

	/// <summary>
	/// Get one past the range of the source data that has been blamed for the
	/// current region
	/// </summary>
	/// <value>
	/// one past the range of the source data that has been blamed for
	///         the current region. This is line number of where the region was
	///         added during <see cref="BlameGenerator.SourceCommit"/> in file
	///         <see cref="BlameGenerator.SourcePath"/>.
	/// </value>
	/// <remarks>
	/// This value is not reliable when the generator is reusing cached values.
	/// Cache doesn't keep the source lines, the returned value is based on the
	/// result and can be off if the region moved in previous commits.
	/// </remarks>
	public virtual int SourceEnd {
		get {
			Region r = outRegion;
			return r.sourceStart + r.length;
		}
	}

	/// <summary>
	/// Get first line of the result that <see cref="BlameGenerator.SourceCommit"/> has been
	/// blamed for providing
	/// </summary>
	/// <value>
	/// first line of the result that <see cref="BlameGenerator.SourceCommit"/> has been
	///         blamed for providing. Line numbers use 0 based indexing.
	/// </value>
	public virtual int ResultStart => outRegion.resultStart;

	/// <summary>
	/// Get one past the range of the result that <see cref="BlameGenerator.SourceCommit"/> has
	/// been blamed for providing
	/// </summary>
	/// <value>
	/// one past the range of the result that <see cref="BlameGenerator.SourceCommit"/>
	///         has been blamed for providing. Line numbers use 0 based indexing.
	///         Because a source cannot be blamed for an empty region of the
	///         result, <see cref="BlameGenerator.ResultEnd"/> is always at least one larger
	///         than <see cref="BlameGenerator.ResultStart"/>.
	/// </value>
	public virtual int ResultEnd {
		get {
			Region r = outRegion;
			return r.resultStart + r.length;
		}
	}

	/// <summary>
	/// Get number of lines in the current region being blamed to
	/// <see cref="BlameGenerator.SourceCommit"/>
	/// </summary>
	/// <value>
	/// number of lines in the current region being blamed to
	///         <see cref="BlameGenerator.SourceCommit"/>. This is always the value of the
	///         expression <c>getResultEnd() - getResultStart()</c>, but also
	///         <c>getSourceEnd() - getSourceStart()</c>.
	/// </value>
	public virtual int RegionLength => outRegion.length;

	/// <summary>
	/// Get complete contents of the source file blamed for the current output
	/// region
	/// </summary>
	/// <value>
	/// complete contents of the source file blamed for the current
	///         output region. This is the contents of <see cref="BlameGenerator.SourcePath"/>
	///         within <see cref="BlameGenerator.SourceCommit"/>. The source contents is
	///         temporarily available as an artifact of the blame algorithm. Most
	///         applications will want the result contents for display to users.
	/// </value>
	public virtual RawText SourceContents => outCandidate.sourceText;

	/// <summary>Get complete file contents of the result file blame is annotating</summary>
	/// <value>
	/// complete file contents of the result file blame is annotating.
	///         This value is accessible only after being configured and only
	///         immediately before the first call to <see cref="BlameGenerator.Next"/>. Returns
	///         null if the path does not exist.
	/// </value>
	/// <exception cref="System.IO.IOException">repository cannot be read.</exception>
	/// <exception cref="System.InvalidOperationException"><see cref="BlameGenerator.Next"/> has already been invoked.</exception>
	public virtual RawText ResultContents => queue != null ? queue.sourceText : null;

	/// <summary>Release the current blame session.</summary>
	public virtual void Close() {
		revPool.Close();
		queue = null;
		outCandidate = null;
		outRegion = null;
	}

	private bool Find(RevCommit commit, PathFilter path) {
		treeWalk.Filter = path;
		treeWalk.Reset(commit.Tree);
		stats.treesParsed++;
		if (treeWalk.Next() && IsFile(treeWalk.GetRawMode(0))) {
			treeWalk.GetObjectId(idBuf, 0);
			return true;
		}
		return false;
	}

	private static bool IsFile(int rawMode) {
		return (rawMode & FileMode.TYPE_MASK) == FileMode.TYPE_FILE;
	}

	private DiffEntry FindRename(RevCommit parent, RevCommit commit, PathFilter path) {
		if (renameDetector == null) {
			return null;
		}
		treeWalk.Filter = TreeFilter.ANY_DIFF;
		treeWalk.Reset(parent.Tree, commit.Tree);
		stats.treesParsed += 2;
		List<DiffEntry> diffs = DiffEntry.Scan(treeWalk);
		FilteredRenameDetector filteredRenameDetector = new FilteredRenameDetector(renameDetector);
		foreach (DiffEntry ent in filteredRenameDetector.Compute(diffs, path)) {
			if (IsRename(ent) && ent.NewPath.Equals(path.Path)) {
				return ent;
			}
		}
		return null;
	}

	private static bool IsRename(DiffEntry ent) {
		return ent.GetChangeType() == DiffEntry.ChangeType.RENAME || ent.GetChangeType() == DiffEntry.ChangeType.COPY;
	}

	/// <summary>Stats about the work done by the generator</summary>
	public class Stats {
		/// <summary>Candidates taken from the queue</summary>
		internal int candidatesVisited;

		internal bool cacheHit;

		internal int blobsParsed;

		internal int treesParsed;

		internal int changedPathFilterNegative;

		internal int changedPathFilterTruePositive;

		internal int changedPathFilterFalsePositive;

		/// <summary>Number of candidates taken from the queue</summary>
		/// <value>number of candidates taken from the queue</value>
		/// <remarks>
		/// The generator could signal it's done without exhausting all
		/// candidates if there is no more remaining lines or the last visited
		/// candidate is found in the cache.
		/// </remarks>
		public virtual int CandidatesVisited => candidatesVisited;

		/// <summary>The generator found a blamed version in the cache</summary>
		/// <value>true if we used results from the cache</value>
		public virtual bool IsCacheHit => cacheHit;

		/// <summary>Number of blobs parsed</summary>
		/// <value>number of blobs parsed</value>
		public virtual int BlobsParsed => blobsParsed;

		/// <summary>Number of trees parsed</summary>
		/// <value>number of trees parsed</value>
		public virtual int TreesParsed => treesParsed;

		/// <summary>Times the changedPathFilter said the commit does not touch a path</summary>
		/// <value>count of times the changed path filter returned false</value>
		public virtual int ChangedPathFilterNegative => changedPathFilterNegative;

		/// <summary>
		/// Times the changedPathFilter said the commit does contain a path, and
		/// it was true.
		/// </summary>
		/// <value>
		/// count of times the changed path filter returned true and
		///         later it was right.
		/// </value>
		public virtual int ChangedPathFilterTruePositive => changedPathFilterTruePositive;

		/// <summary>
		/// Times the changedPathFilter said the commit does contains a path, and
		/// later it was not true.
		/// </summary>
		/// <value>
		/// count of times the changed path filter returned true and
		///         later was wrong.
		/// </value>
		public virtual int ChangedPathFilterFalsePositive => changedPathFilterFalsePositive;
	}
}
