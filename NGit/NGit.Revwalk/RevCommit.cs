/*
 * Copyright (C) 2008, 2009 Google Inc.
 * Copyright (C) 2008, 2024 Shawn O. Pearce <spearce@spearce.org> and others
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
using ChangedPathFilter = NGit.Internal.Storage.Commitgraph.ChangedPathFilter;
using CommitGraph = NGit.Internal.Storage.Commitgraph.CommitGraph;
using Constants = NGit.Constants;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/*
 * A commit reference to a commit in the DAG.
 *
 * The state of the RevCommit isn't populated until the commit is parsed. The
 * newly created RevCommit is unparsed and only has an objectId reference. Other
 * states like parents, trees, commit ident, commit message, etc. are
 * populated/available when the commit is parsed.
 */
public class RevCommit : RevObject {
	private const int STACK_DEPTH = 500;

	/*
	 * Parse a commit from its canonical format.
	 *
	 * This method constructs a temporary revision pool, parses the commit as
	 * supplied, and returns it to the caller. Since the commit was built inside
	 * of a private revision pool its parent pointers will be initialized, but
	 * will not have their headers loaded.
	 *
	 * Applications are discouraged from using this API. Callers usually need
	 * more than one commit. Use
	 * {@link org.eclipse.jgit.revwalk.RevWalk#parseCommit(AnyObjectId)} to
	 * obtain a RevCommit from an existing repository.
	 *
	 * @param raw
	 *            the canonical formatted commit to be parsed.
	 * @return the parsed commit, in an isolated revision pool that is not
	 *         available to the caller.
	 */
	public static RevCommit Parse(byte[] raw) {
		try {
			return Parse(new RevWalk((ObjectReader)(null)), raw);
		}
		catch (System.IO.IOException ex) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(ex), ex);
		}
	}

	/*
	 * Parse a commit from its canonical format.
	 * <p>
	 * This method inserts the commit directly into the caller supplied revision
	 * pool, making it appear as though the commit exists in the repository,
	 * even if it doesn't. The repository under the pool is not affected.
	 * <p>
	 * The body of the commit (message, author, committer) is always retained in
	 * the returned {@code RevCommit}, even if the supplied {@code RevWalk} has
	 * been configured with {@code setRetainBody(false)}.
	 *
	 * @param rw
	 *            the revision pool to allocate the commit within. The commit's
	 *            tree and parent pointers will be obtained from this pool.
	 * @param raw
	 *            the canonical formatted commit to be parsed. This buffer will
	 *            be retained by the returned {@code RevCommit} and must not be
	 *            modified by the caller.
	 * @return the parsed commit, in an isolated revision pool that is not
	 *         available to the caller.
	 * @throws java.io.IOException
	 *             in case of RevWalk initialization fails
	 */
	public static RevCommit Parse(RevWalk rw, byte[] raw) {
		using (ObjectInserter.Formatter fmt = new ObjectInserter.Formatter())
		{
			RevCommit r = rw.LookupCommit(fmt.IdFor(Constants.OBJ_COMMIT, raw));
			r.ParseCanonical(rw, raw);
			r.buffer = raw;
			return r;
		}
	}

	internal static readonly RevCommit[] NO_PARENTS = new RevCommit[] {  };

	/*
	 * Tree reference of the commit.
	 *
	 * @since 6.5
	 */
	protected internal RevTree tree;

	/*
	 * Avoid accessing this field directly. Use method
	 * {@link RevCommit#getParents()} instead. RevCommit does not allow parents
	 * to be overridden and altering parent(s) is not supported.
	 *
	 * @since 6.3
	 */
	protected internal RevCommit[] parents;

	internal int commitTime;

	// An int here for performance, overflows in 2038
	internal int inDegree;

	/*
	 * Raw unparsed commit body of the commit. Populated only
	 * after {@link #parseCanonical(RevWalk, byte[])} with
	 * {@link RevWalk#isRetainBody()} enable or after
	 * {@link #parseBody(RevWalk)} and {@link #parse(RevWalk, byte[])}.
	 *
	 * @since 6.5.1
	 */
	protected internal byte[] buffer;

	private readonly int graphPosition;

	private int generation = Constants.COMMIT_GENERATION_UNKNOWN;

	/*
	 * Create a new commit reference.
	 *
	 * @param id
	 *            object name for the commit.
	 */
	protected internal RevCommit(AnyObjectId id) : this(id, -1) {
	}

	/*
	 * Create a new commit reference.
	 *
	 * @param id
	 *            object name for the commit.
	 * @param graphPosition
	 *            the position of this commit in the commit graph
	 * @since 7.8
	 */
	protected internal RevCommit(AnyObjectId id, int graphPosition) : base(id) {
		this.graphPosition = graphPosition;
	}

	internal sealed override void ParseHeaders(RevWalk walk) {
		if (graphPosition >= 0) {
			ParseInGraph(walk);
		}
		else {
			ParseCanonical(walk, walk.GetCachedBytes(this));
		}
	}

	internal sealed override void ParseBody(RevWalk walk) {
		if (buffer == null) {
			buffer = walk.GetCachedBytes(this);
			if ((flags & RevObject.PARSED) == 0) {
				ParseCanonical(walk, buffer);
			}
		}
	}

	internal void ParseCanonical(RevWalk walk, byte[] raw) {
		if (!walk.shallowCommitsInitialized) {
			walk.InitializeShallowCommits(this);
		}
		// Caller already loaded the object, but if we can, we want the commit
		// graph data (e.g. generation number)
		if (graphPosition >= 0) {
			if (walk.IsRetainBody()) {
				buffer = raw;
			}
			ParseInGraph(walk);
		}
		else {
			ParseFromObject(walk, raw);
		}
	}

	internal void ParseFromObject(RevWalk walk, byte[] raw) {
		MutableObjectId idBuffer = walk.idBuffer;
		idBuffer.FromString(raw, 5);
		tree = walk.LookupTree(idBuffer);
		int ptr = 46;
		if (GetParents() == null) {
			RevCommit[] pList = new RevCommit[1];
			int nParents = 0;
			for (; ; ) {
				if (raw[ptr] != 'p') {
					break;
				}
				idBuffer.FromString(raw, ptr + 7);
				RevCommit p = walk.LookupCommit(idBuffer);
				switch (nParents) {
				case 0:
					pList[nParents++] = p;
					break;
				case 1:
					pList = new RevCommit[] { pList[0], p };
					nParents = 2;
					break;
				default:
					if (pList.Length <= nParents) {
						RevCommit[] old = pList;
						pList = new RevCommit[pList.Length + 32];
						JavaSystem.Arraycopy(old, 0, pList, 0, nParents);
					}
					pList[nParents++] = p;
					break;
				}
				ptr += 48;
			}
			if (nParents != pList.Length) {
				RevCommit[] old = pList;
				pList = new RevCommit[nParents];
				JavaSystem.Arraycopy(old, 0, pList, 0, nParents);
			}
			parents = pList;
		}
		// extract time from "committer "
		ptr = RawParseUtils.Committer(raw, ptr);
		if (ptr > 0) {
			ptr = RawParseUtils.NextLF(raw, ptr, '>');
			// In 2038 commitTime will overflow unless it is changed to long.
			commitTime = RawParseUtils.ParseBase10(raw, ptr, null);
		}
		if (walk.IsRetainBody()) {
			buffer = raw;
		}
		flags |= RevObject.PARSED;
	}

	internal void ParseInGraph(RevWalk walk) {
		if (!walk.shallowCommitsInitialized) {
			walk.InitializeShallowCommits(this);
		}
		CommitGraph graph = walk.CommitGraph();
		CommitGraph.CommitData data = graph.GetCommitData(graphPosition);
		if (data == null) {
			// parseInGraph was called because we know this commit's
			// position in the commit graph. If now the commit-graph doesn't
			// know about it, something went wrong.
			throw new System.InvalidOperationException();
		}
		this.tree = walk.LookupTree(data.GetTree());
		this.commitTime = (int)data.GetCommitTime();
		this.generation = data.GetGeneration();
		if (GetParents() == null) {
			int[] pGraphList = data.GetParents();
			if (pGraphList.Length == 0) {
				this.parents = NO_PARENTS;
			}
			else {
				RevCommit[] pList = new RevCommit[pGraphList.Length];
				for (int i = 0; i < pList.Length; i++) {
					int graphPos = pGraphList[i];
					ObjectId objId = graph.GetObjectId(graphPos);
					pList[i] = walk.LookupCommit(objId, graphPos);
				}
				this.parents = pList;
			}
		}
		if (walk.IsRetainBody() && buffer == null) {
			buffer = walk.GetCachedBytes(this);
		}
		flags |= RevObject.PARSED;
	}

	public sealed override int GetType() {
		return Constants.OBJ_COMMIT;
	}

	internal static void CarryFlags(RevCommit c, int carry) {
		FIFORevQueue q = CarryFlags1(c, carry, 0);
		if (q != null) {
			SlowCarryFlags(q, carry);
		}
	}

	private static FIFORevQueue CarryFlags1(RevCommit c, int carry, int depth) {
		for (; ; ) {
			RevCommit[] pList = c.GetParents();
			if (pList == null || pList.Length == 0) {
				return null;
			}
			if (pList.Length != 1) {
				if (depth == STACK_DEPTH) {
					return Defer(c);
				}
				for (int i = 1; i < pList.Length; i++) {
					RevCommit p = pList[i];
					if ((p.flags & carry) == carry) {
						continue;
					}
					p.flags |= carry;
					FIFORevQueue q = CarryFlags1(p, carry, depth + 1);
					if (q != null) {
						return Defer(q, carry, pList, i + 1);
					}
				}
			}
			c = pList[0];
			if ((c.flags & carry) == carry) {
				return null;
			}
			c.flags |= carry;
		}
	}

	private static FIFORevQueue Defer(RevCommit c) {
		FIFORevQueue q = new FIFORevQueue();
		q.Add(c);
		return q;
	}

	private static FIFORevQueue Defer(FIFORevQueue q, int carry, RevCommit[] pList, int i) {
		// In normal case the caller will run pList[0] in a tail recursive
		// fashion by updating the variable. However the caller is unwinding
		// the stack and will skip that pList[0] execution step.
		CarryOneStep(q, carry, pList[0]);
		// Remaining parents (if any) need to have flags checked and be
		// enqueued if they have ancestors.
		for (; i < pList.Length; i++) {
			CarryOneStep(q, carry, pList[i]);
		}
		return q;
	}

	private static void SlowCarryFlags(FIFORevQueue q, int carry) {
		// Commits in q have non-null parent arrays and have set all
		// flags in carry. This loop finishes copying over the graph.
		for (RevCommit c; (c = q.Next()) != null; ) {
			foreach (RevCommit p in c.GetParents()) {
				CarryOneStep(q, carry, p);
			}
		}
	}

	private static void CarryOneStep(FIFORevQueue q, int carry, RevCommit c) {
		if ((c.flags & carry) != carry) {
			c.flags |= carry;
			if (c.GetParents() != null) {
				q.Add(c);
			}
		}
	}

	/*
	 * Carry a RevFlag set on this commit to its parents.
	 * <p>
	 * If this commit is parsed, has parents, and has the supplied flag set on
	 * it we automatically add it to the parents, grand-parents, and so on until
	 * an unparsed commit or a commit with no parents is discovered. This
	 * permits applications to force a flag through the history chain when
	 * necessary.
	 *
	 * @param flag
	 *            the single flag value to carry back onto parents.
	 */
	public virtual void Carry(RevFlag flag) {
		int carry = flags & flag.mask;
		if (carry != 0) {
			CarryFlags(this, carry);
		}
	}

	/*
	 * Time from the "committer " line of the buffer.
	 *
	 * @return commit time
	 */
	public int GetCommitTime() {
		return commitTime;
	}

	/*
	 * Get a reference to this commit's tree.
	 *
	 * @return tree of this commit.
	 */
	public RevTree GetTree() {
		return tree;
	}

	/*
	 * Get the number of parent commits listed in this commit.
	 *
	 * @return number of parents; always a positive value but can be 0.
	 */
	public virtual int GetParentCount() {
		return parents == null ? 0 : parents.Length;
	}

	/*
	 * Get the nth parent from this commit's parent list.
	 *
	 * @param nth
	 *            parent index to obtain. Must be in the range 0 through
	 *            {@link #getParentCount()}-1.
	 * @return the specified parent.
	 * @throws java.lang.ArrayIndexOutOfBoundsException
	 *             an invalid parent index was specified.
	 */
	public virtual RevCommit GetParent(int nth) {
		return parents[nth];
	}

	/*
	 * Obtain an array of all parents (<b>NOTE - THIS IS NOT A COPY</b>).
	 * <p>
	 * This method is exposed only to provide very fast, efficient access to
	 * this commit's parent list. Applications relying on this list should be
	 * very careful to ensure they do not modify its contents during their use
	 * of it.
	 *
	 * @return the array of parents.
	 */
	public virtual RevCommit[] GetParents() {
		return parents;
	}

	/*
	 * Obtain the raw unparsed commit body (<b>NOTE - THIS IS NOT A COPY</b>).
	 * <p>
	 * This method is exposed only to provide very fast, efficient access to
	 * this commit's message buffer within a RevFilter. Applications relying on
	 * this buffer should be very careful to ensure they do not modify its
	 * contents during their use of it.
	 *
	 * @return the raw unparsed commit body. This is <b>NOT A COPY</b>. Altering
	 *         the contents of this buffer may alter the walker's knowledge of
	 *         this commit, and the results it produces.
	 */
	public byte[] GetRawBuffer() {
		return buffer;
	}

	/*
	 * Parse the gpg signature from the raw buffer.
	 * <p>
	 * This method parses and returns the raw content of the gpgsig lines. This
	 * method is fairly expensive and produces a new byte[] instance on each
	 * invocation. Callers should invoke this method only if they are certain
	 * they will need, and should cache the return value for as long as
	 * necessary to use all information from it.
	 * <p>
	 * RevFilter implementations should try to use
	 * {@link org.eclipse.jgit.util.RawParseUtils} to scan the
	 * {@link #getRawBuffer()} instead, as this will allow faster evaluation of
	 * commits.
	 *
	 * @return contents of the gpg signature; null if the commit was not signed.
	 * @since 5.1
	 */
	public byte[] GetRawGpgSignature() {
		byte[] raw = buffer;
		byte[] header = new byte[] { unchecked((byte)('g')), unchecked((byte)('p')), unchecked((byte)('g')), unchecked((byte)('s')), unchecked((byte)('i')), unchecked((byte)('g')) };
		int start = RawParseUtils.HeaderStart(header, raw, 0);
		if (start < 0) {
			return null;
		}
		int end = RawParseUtils.NextLfSkippingSplitLines(raw, start);
		return RawParseUtils.HeaderValue(raw, start, end);
	}

	/*
	 * Parse the author identity from the raw buffer.
	 * <p>
	 * This method parses and returns the content of the author line, after
	 * taking the commit's character set into account and decoding the author
	 * name and email address. This method is fairly expensive and produces a
	 * new PersonIdent instance on each invocation. Callers should invoke this
	 * method only if they are certain they will be outputting the result, and
	 * should cache the return value for as long as necessary to use all
	 * information from it.
	 * <p>
	 * RevFilter implementations should try to use
	 * {@link org.eclipse.jgit.util.RawParseUtils} to scan the
	 * {@link #getRawBuffer()} instead, as this will allow faster evaluation of
	 * commits.
	 *
	 * @return identity of the author (name, email) and the time the commit was
	 *         made by the author; null if no author line was found.
	 */
	public PersonIdent GetAuthorIdent() {
		byte[] raw = buffer;
		int nameB = RawParseUtils.Author(raw, 0);
		if (nameB < 0) {
			return null;
		}
		return RawParseUtils.ParsePersonIdent(raw, nameB);
	}

	/*
	 * Parse the committer identity from the raw buffer.
	 * <p>
	 * This method parses and returns the content of the committer line, after
	 * taking the commit's character set into account and decoding the committer
	 * name and email address. This method is fairly expensive and produces a
	 * new PersonIdent instance on each invocation. Callers should invoke this
	 * method only if they are certain they will be outputting the result, and
	 * should cache the return value for as long as necessary to use all
	 * information from it.
	 * <p>
	 * RevFilter implementations should try to use
	 * {@link org.eclipse.jgit.util.RawParseUtils} to scan the
	 * {@link #getRawBuffer()} instead, as this will allow faster evaluation of
	 * commits.
	 *
	 * @return identity of the committer (name, email) and the time the commit
	 *         was made by the committer; null if no committer line was found.
	 */
	public PersonIdent GetCommitterIdent() {
		byte[] raw = buffer;
		int nameB = RawParseUtils.Committer(raw, 0);
		if (nameB < 0) {
			return null;
		}
		return RawParseUtils.ParsePersonIdent(raw, nameB);
	}

	/*
	 * Parse the complete commit message and decode it to a string.
	 * <p>
	 * This method parses and returns the message portion of the commit buffer,
	 * after taking the commit's character set into account and decoding the
	 * buffer using that character set. This method is a fairly expensive
	 * operation and produces a new string on each invocation.
	 *
	 * @return decoded commit message as a string. Never null.
	 */
	public string GetFullMessage() {
		byte[] raw = buffer;
		int msgB = RawParseUtils.CommitMessage(raw, 0);
		if (msgB < 0) {
			return "";
			//$NON-NLS-1$
		}
		return RawParseUtils.Decode(RawParseUtils.GuessEncoding(buffer), raw, msgB, raw.Length);
	}

	/*
	 * Parse the commit message and return the first "line" of it.
	 * <p>
	 * The first line is everything up to the first pair of LFs. This is the
	 * "oneline" format, suitable for output in a single line display.
	 * <p>
	 * This method parses and returns the message portion of the commit buffer,
	 * after taking the commit's character set into account and decoding the
	 * buffer using that character set. This method is a fairly expensive
	 * operation and produces a new string on each invocation.
	 *
	 * @return decoded commit message as a string. Never null. The returned
	 *         string does not contain any LFs, even if the first paragraph
	 *         spanned multiple lines. Embedded LFs are converted to spaces.
	 */
	public string GetShortMessage() {
		byte[] raw = buffer;
		int msgB = RawParseUtils.CommitMessage(raw, 0);
		if (msgB < 0) {
			return "";
			//$NON-NLS-1$
		}
		int msgE = RawParseUtils.EndOfParagraph(raw, msgB);
		string str = RawParseUtils.Decode(RawParseUtils.GuessEncoding(buffer), raw, msgB, msgE);
		if (HasLF(raw, msgB, msgE)) {
			str = StringUtils.ReplaceLineBreaksWithSpace(str);
		}
		return str;
	}

	internal static bool HasLF(byte[] r, int b, int e) {
		while (b < e) {
			if (r[b++] == '\n') {
				return true;
			}
		}
		return false;
	}

	/*
	 * Parse the commit message and return its first line, i.e., everything up
	 * to but not including the first newline, if any.
	 *
	 * @return the first line of the decoded commit message as a string; never
	 *         {@code null}.
	 * @since 7.2
	 */
	public string GetFirstMessageLine() {
		int msgB = RawParseUtils.CommitMessage(buffer, 0);
		if (msgB < 0) {
			return "";
			//$NON-NLS-1$
		}
		int msgE = msgB;
		byte[] raw = buffer;
		while (msgE < raw.Length && raw[msgE] != '\n') {
			msgE++;
		}
		if (msgE > msgB && msgE > 0 && raw[msgE - 1] == '\r') {
			msgE--;
		}
		return RawParseUtils.Decode(RawParseUtils.GuessEncoding(buffer), buffer, msgB, msgE);
	}

	/*
	 * Determine the encoding of the commit message buffer.
	 * <p>
	 * Locates the "encoding" header (if present) and returns its value. Due to
	 * corruption in the wild this may be an invalid encoding name that is not
	 * recognized by any character encoding library.
	 * <p>
	 * If no encoding header is present, null.
	 *
	 * @return the preferred encoding of {@link #getRawBuffer()}; or null.
	 * @since 4.2
	 */
	public string GetEncodingName() {
		return RawParseUtils.ParseEncodingName(buffer);
	}

	/*
	 * Determine the encoding of the commit message buffer.
	 * <p>
	 * Locates the "encoding" header (if present) and then returns the proper
	 * character set to apply to this buffer to evaluate its contents as
	 * character data.
	 * <p>
	 * If no encoding header is present {@code UTF-8} is assumed.
	 *
	 * @return the preferred encoding of {@link #getRawBuffer()}.
	 * @throws IllegalCharsetNameException
	 *             if the character set requested by the encoding header is
	 *             malformed and unsupportable.
	 * @throws UnsupportedCharsetException
	 *             if the JRE does not support the character set requested by
	 *             the encoding header.
	 */
	public Charset GetEncoding() {
		return RawParseUtils.ParseEncoding(buffer);
	}

	/*
	 * Parse the footer lines (e.g. "Signed-off-by") for machine processing.
	 * <p>
	 * This method splits all of the footer lines out of the last paragraph of
	 * the commit message, providing each line as a key-value pair, ordered by
	 * the order of the line's appearance in the commit message itself.
	 * <p>
	 * A footer line's key must match the pattern {@code ^[A-Za-z0-9-]+:}, while
	 * the value is free-form. The Value may be split over multiple lines with
	 * each subsequent line starting with at least one whitespace. Very common
	 * keys seen in the wild are:
	 * <ul>
	 * <li>{@code Signed-off-by} (agrees to Developer Certificate of Origin)
	 * <li>{@code Acked-by} (thinks change looks sane in context)
	 * <li>{@code Reported-by} (originally found the issue this change fixes)
	 * <li>{@code Tested-by} (validated change fixes the issue for them)
	 * <li>{@code CC}, {@code Cc} (copy on all email related to this change)
	 * <li>{@code Bug} (link to project's bug tracking system)
	 * </ul>
	 *
	 * @return ordered list of footer lines; empty list if no footers found.
	 */
	public List<FooterLine> GetFooterLines() {
		return FooterLine.FromMessage(buffer);
	}

	/*
	 * Get the values of all footer lines with the given key.
	 *
	 * @param keyName
	 *            footer key to find values of, case-insensitive.
	 * @return values of footers with key of {@code keyName}, ordered by their
	 *         order of appearance. Duplicates may be returned if the same
	 *         footer appeared more than once. Empty list if no footers appear
	 *         with the specified key, or there are no footers at all.
	 * @see #getFooterLines()
	 */
	public List<string> GetFooterLines(string keyName) {
		return FooterLine.GetValues(GetFooterLines(), keyName);
	}

	/*
	 * Get the values of all footer lines with the given key.
	 *
	 * @param key
	 *            footer key to find values of, case-insensitive.
	 * @return values of footers with key of {@code keyName}, ordered by their
	 *         order of appearance. Duplicates may be returned if the same
	 *         footer appeared more than once. Empty list if no footers appear
	 *         with the specified key, or there are no footers at all.
	 * @see #getFooterLines()
	 */
	public List<string> GetFooterLines(FooterKey key) {
		return FooterLine.GetValues(GetFooterLines(), key);
	}

	/*
	 * Get the distance of the commit from the root, as defined in
	 * {@link org.eclipse.jgit.internal.storage.commitgraph.CommitGraph}
	 * <p>
	 * Generation number is
	 * {@link org.eclipse.jgit.lib.Constants#COMMIT_GENERATION_UNKNOWN} when the
	 * commit is not in the commit-graph. If a commit-graph file was written by
	 * a version of Git that did not compute generation numbers, then those
	 * commits in commit-graph will have generation number represented by
	 * {@link org.eclipse.jgit.lib.Constants#COMMIT_GENERATION_NOT_COMPUTED}.
	 *
	 * @return the generation number
	 * @since 6.5
	 */
	internal int GetGeneration() {
		return generation;
	}

	/*
	 * Get the distance of the commit from the root, as defined in
	 * {@link CommitGraph}
	 * <p>
	 * This method differs from {@link #getGeneration()} in that it will never
	 * return {@link Constants#COMMIT_GENERATION_NOT_COMPUTED}. If the
	 * Generation number was not calculated for this commit, then
	 * {@link Constants#COMMIT_GENERATION_UNKNOWN} will be returned instead.
	 *
	 * @return the generation number, never
	 *         {@link Constants#COMMIT_GENERATION_NOT_COMPUTED}
	 * @since 7.8
	 */
	internal int GetEffectiveGeneration() {
		int gen = GetGeneration();
		if (gen == Constants.COMMIT_GENERATION_NOT_COMPUTED) {
			return Constants.COMMIT_GENERATION_UNKNOWN;
		}
		return gen;
	}

	/*
	 * Get the changed path filter of the commit.
	 * <p>
	 * This is null when there is no commit graph file, the commit is not in the
	 * commit graph file, or the commit graph file was generated without changed
	 * path filters.
	 *
	 * @param rw
	 *            A revwalk to load the commit graph (if available)
	 * @return the changed path filter
	 * @since 6.7
	 */
	public virtual ChangedPathFilter GetChangedPathFilter(RevWalk rw) {
		if (graphPosition >= 0) {
			return rw.CommitGraph().GetChangedPathFilter(graphPosition);
		}
		return null;
	}

	/*
	 * Reset this commit to allow another RevWalk with the same instances.
	 * <p>
	 * Subclasses <b>must</b> call <code>super.reset()</code> to ensure the
	 * basic information can be correctly cleared out.
	 */
	public virtual void Reset() {
		inDegree = 0;
	}

	/*
	 * Discard the message buffer to reduce memory usage.
	 * <p>
	 * After discarding the memory usage of the {@code RevCommit} is reduced to
	 * only the {@link #getTree()} and {@link #getParents()} pointers and the
	 * time in {@link #getCommitTime()}. Accessing other properties such as
	 * {@link #getAuthorIdent()}, {@link #getCommitterIdent()} or either message
	 * function requires reloading the buffer by invoking
	 * {@link org.eclipse.jgit.revwalk.RevWalk#parseBody(RevObject)}.
	 *
	 * @since 4.0
	 */
	public void DisposeBody() {
		buffer = null;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		s.Append(Constants.TypeString(GetType()));
		s.Append(' ');
		s.Append(Name());
		s.Append(' ');
		s.Append(commitTime);
		s.Append(' ');
		AppendCoreFlags(s);
		return s.ToString();
	}
}
