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
using Constants = NGit.Constants;
using ICommitGraph = NGit.Internal.Storage.Commitgraph.ICommitGraph;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;
using PersonIdent = NGit.PersonIdent;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/// <summary>
/// A commit reference to a commit in the DAG.
///
/// The state of the RevCommit isn't populated until the commit is parsed. The
/// newly created RevCommit is unparsed and only has an objectId reference. Other
/// states like parents, trees, commit ident, commit message, etc. are
/// populated/available when the commit is parsed.
/// </summary>
public class RevCommit : RevObject {
	[Sharpen.JavaName("STACK_DEPTH")] private const int StackDepth = 500;

	/// <summary>
	/// Parse a commit from its canonical format.
	///
	/// This method constructs a temporary revision pool, parses the commit as
	/// supplied, and returns it to the caller. Since the commit was built inside
	/// of a private revision pool its parent pointers will be initialized, but
	/// will not have their headers loaded.
	///
	/// Applications are discouraged from using this API. Callers usually need
	/// more than one commit. Use
	/// <see cref="RevWalk.ParseCommit"/> to
	/// obtain a RevCommit from an existing repository.
	/// </summary>
	/// <param name="raw">the canonical formatted commit to be parsed.</param>
	/// <returns>
	/// the parsed commit, in an isolated revision pool that is not
	///         available to the caller.
	/// </returns>
	public static RevCommit Parse(byte[] raw) {
		try {
			return Parse(new RevWalk((ObjectReader)(null)), raw);
		}
		catch (System.IO.IOException ex) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(ex), ex);
		}
	}

	/// <summary>Parse a commit from its canonical format.</summary>
	/// <param name="rw">
	/// the revision pool to allocate the commit within. The commit's
	///            tree and parent pointers will be obtained from this pool.
	/// </param>
	/// <param name="raw">
	/// the canonical formatted commit to be parsed. This buffer will
	///            be retained by the returned <c>RevCommit</c> and must not be
	///            modified by the caller.
	/// </param>
	/// <returns>
	/// the parsed commit, in an isolated revision pool that is not
	///         available to the caller.
	/// </returns>
	/// <exception cref="System.IO.IOException">in case of RevWalk initialization fails</exception>
	/// <remarks>
	/// <para>
	/// This method inserts the commit directly into the caller supplied revision
	/// pool, making it appear as though the commit exists in the repository,
	/// even if it doesn't. The repository under the pool is not affected.
	/// </para><para>
	/// The body of the commit (message, author, committer) is always retained in
	/// the returned <c>RevCommit</c>, even if the supplied <c>RevWalk</c> has
	/// been configured with <c>setRetainBody(false)</c>.</para>
	/// </remarks>
	public static RevCommit Parse(RevWalk rw, byte[] raw) {
		using (ObjectInserter.Formatter fmt = new ObjectInserter.Formatter())
		{
			RevCommit r = rw.LookupCommit(fmt.IdFor(Constants.ObjCommit, raw));
			r.ParseCanonical(rw, raw);
			r.buffer = raw;
			return r;
		}
	}

	[Sharpen.JavaName("NO_PARENTS")] internal static readonly RevCommit[] NoParents = new RevCommit[] {  };

	/// <summary>Tree reference of the commit.</summary>
	protected internal RevTree tree;

	/// <summary>
	/// Avoid accessing this field directly. Use method
	/// <see cref="RevCommit.Parents"/> instead. RevCommit does not allow parents
	/// to be overridden and altering parent(s) is not supported.
	/// </summary>
	protected internal RevCommit[] parents;

	internal int commitTime;

	// An int here for performance, overflows in 2038
	internal int inDegree;

	/// <summary>
	/// Raw unparsed commit body of the commit. Populated only
	/// after <c>parseCanonical(RevWalk, byte[])</c> with
	/// <see cref="RevWalk.RetainBody"/> enable or after
	/// <c>parseBody(RevWalk)</c> and <see cref="RevCommit.Parse"/>.
	/// </summary>
	protected internal byte[] buffer;

	private readonly int graphPosition;

	private int generation = Constants.CommitGenerationUnknown;

	/// <summary>Create a new commit reference.</summary>
	/// <param name="id">object name for the commit.</param>
	protected internal RevCommit(AnyObjectId id) : this(id, -1) {
	}

	/// <summary>Create a new commit reference.</summary>
	/// <param name="id">object name for the commit.</param>
	/// <param name="graphPosition">the position of this commit in the commit graph</param>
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
			if ((flags & RevObject.Parsed) == 0) {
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
			if (walk.RetainBody) {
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
		if (Parents == null) {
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
		if (walk.RetainBody) {
			buffer = raw;
		}
		flags |= RevObject.Parsed;
	}

	internal void ParseInGraph(RevWalk walk) {
		if (!walk.shallowCommitsInitialized) {
			walk.InitializeShallowCommits(this);
		}
		ICommitGraph graph = walk.CommitGraph();
		ICommitGraph.ICommitData data = graph.GetCommitData(graphPosition);
		if (data == null) {
			// parseInGraph was called because we know this commit's
			// position in the commit graph. If now the commit-graph doesn't
			// know about it, something went wrong.
			throw new System.InvalidOperationException();
		}
		this.tree = walk.LookupTree(data.Tree);
		this.commitTime = (int)data.CommitTime;
		this.generation = data.Generation;
		if (Parents == null) {
			int[] pGraphList = data.Parents;
			if (pGraphList.Length == 0) {
				this.parents = NoParents;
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
		if (walk.RetainBody && buffer == null) {
			buffer = walk.GetCachedBytes(this);
		}
		flags |= RevObject.Parsed;
	}

	public sealed override int Type => Constants.ObjCommit;

	internal static void CarryFlags(RevCommit c, int carry) {
		FIFORevQueue q = CarryFlags1(c, carry, 0);
		if (q != null) {
			SlowCarryFlags(q, carry);
		}
	}

	private static FIFORevQueue CarryFlags1(RevCommit c, int carry, int depth) {
		for (; ; ) {
			RevCommit[] pList = c.Parents;
			if (pList == null || pList.Length == 0) {
				return null;
			}
			if (pList.Length != 1) {
				if (depth == StackDepth) {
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
			foreach (RevCommit p in c.Parents) {
				CarryOneStep(q, carry, p);
			}
		}
	}

	private static void CarryOneStep(FIFORevQueue q, int carry, RevCommit c) {
		if ((c.flags & carry) != carry) {
			c.flags |= carry;
			if (c.Parents != null) {
				q.Add(c);
			}
		}
	}

	/// <summary>Carry a RevFlag set on this commit to its parents.</summary>
	/// <param name="flag">the single flag value to carry back onto parents.</param>
	/// <remarks>
	/// If this commit is parsed, has parents, and has the supplied flag set on
	/// it we automatically add it to the parents, grand-parents, and so on until
	/// an unparsed commit or a commit with no parents is discovered. This
	/// permits applications to force a flag through the history chain when
	/// necessary.
	/// </remarks>
	public virtual void Carry(RevFlag flag) {
		int carry = flags & flag.mask;
		if (carry != 0) {
			CarryFlags(this, carry);
		}
	}

	/// <summary>Time from the "committer " line of the buffer.</summary>
	/// <value>commit time</value>
	public int CommitTime => commitTime;

	/// <summary>Get a reference to this commit's tree.</summary>
	/// <value>tree of this commit.</value>
	public RevTree Tree => tree;

	/// <summary>Get the number of parent commits listed in this commit.</summary>
	/// <value>number of parents; always a positive value but can be 0.</value>
	public virtual int ParentCount => parents == null ? 0 : parents.Length;

	/// <summary>Get the nth parent from this commit's parent list.</summary>
	/// <param name="nth">
	/// parent index to obtain. Must be in the range 0 through
	///            <see cref="RevCommit.ParentCount"/>-1.
	/// </param>
	/// <returns>the specified parent.</returns>
	/// <remarks>
	/// Throws <c>java.lang.ArrayIndexOutOfBoundsException</c> an invalid parent index was specified.
	/// </remarks>
	public virtual RevCommit GetParent(int nth) {
		return parents[nth];
	}

	/// <summary>Obtain an array of all parents (NOTE - THIS IS NOT A COPY).</summary>
	/// <value>the array of parents.</value>
	/// <remarks>
	/// This method is exposed only to provide very fast, efficient access to
	/// this commit's parent list. Applications relying on this list should be
	/// very careful to ensure they do not modify its contents during their use
	/// of it.
	/// </remarks>
	public virtual RevCommit[] Parents => parents;

	/// <summary>Obtain the raw unparsed commit body (NOTE - THIS IS NOT A COPY).</summary>
	/// <value>
	/// the raw unparsed commit body. This is NOT A COPY. Altering
	///         the contents of this buffer may alter the walker's knowledge of
	///         this commit, and the results it produces.
	/// </value>
	/// <remarks>
	/// This method is exposed only to provide very fast, efficient access to
	/// this commit's message buffer within a RevFilter. Applications relying on
	/// this buffer should be very careful to ensure they do not modify its
	/// contents during their use of it.
	/// </remarks>
	public byte[] RawBuffer => buffer;

	/// <summary>Parse the gpg signature from the raw buffer.</summary>
	/// <value>contents of the gpg signature; null if the commit was not signed.</value>
	/// <remarks>
	/// <para>
	/// This method parses and returns the raw content of the gpgsig lines. This
	/// method is fairly expensive and produces a new byte[] instance on each
	/// invocation. Callers should invoke this method only if they are certain
	/// they will need, and should cache the return value for as long as
	/// necessary to use all information from it.
	/// </para><para>
	/// RevFilter implementations should try to use
	/// <see cref="RawParseUtils"/> to scan the
	/// <see cref="RevCommit.RawBuffer"/> instead, as this will allow faster evaluation of
	/// commits.</para>
	/// </remarks>
	public byte[] RawGpgSignature {
		get {
			byte[] raw = buffer;
			byte[] header = new byte[] { unchecked((byte)('g')), unchecked((byte)('p')), unchecked((byte)('g')), unchecked((byte)('s')), unchecked((byte)('i')), unchecked((byte)('g')) };
			int start = RawParseUtils.HeaderStart(header, raw, 0);
			if (start < 0) {
				return null;
			}
			int end = RawParseUtils.NextLfSkippingSplitLines(raw, start);
			return RawParseUtils.HeaderValue(raw, start, end);
		}
	}

	/// <summary>Parse the author identity from the raw buffer.</summary>
	/// <value>
	/// identity of the author (name, email) and the time the commit was
	///         made by the author; null if no author line was found.
	/// </value>
	/// <remarks>
	/// <para>
	/// This method parses and returns the content of the author line, after
	/// taking the commit's character set into account and decoding the author
	/// name and email address. This method is fairly expensive and produces a
	/// new PersonIdent instance on each invocation. Callers should invoke this
	/// method only if they are certain they will be outputting the result, and
	/// should cache the return value for as long as necessary to use all
	/// information from it.
	/// </para><para>
	/// RevFilter implementations should try to use
	/// <see cref="RawParseUtils"/> to scan the
	/// <see cref="RevCommit.RawBuffer"/> instead, as this will allow faster evaluation of
	/// commits.</para>
	/// </remarks>
	public PersonIdent AuthorIdent {
		get {
			byte[] raw = buffer;
			int nameB = RawParseUtils.Author(raw, 0);
			if (nameB < 0) {
				return null;
			}
			return RawParseUtils.ParsePersonIdent(raw, nameB);
		}
	}

	/// <summary>Parse the committer identity from the raw buffer.</summary>
	/// <value>
	/// identity of the committer (name, email) and the time the commit
	///         was made by the committer; null if no committer line was found.
	/// </value>
	/// <remarks>
	/// <para>
	/// This method parses and returns the content of the committer line, after
	/// taking the commit's character set into account and decoding the committer
	/// name and email address. This method is fairly expensive and produces a
	/// new PersonIdent instance on each invocation. Callers should invoke this
	/// method only if they are certain they will be outputting the result, and
	/// should cache the return value for as long as necessary to use all
	/// information from it.
	/// </para><para>
	/// RevFilter implementations should try to use
	/// <see cref="RawParseUtils"/> to scan the
	/// <see cref="RevCommit.RawBuffer"/> instead, as this will allow faster evaluation of
	/// commits.</para>
	/// </remarks>
	public PersonIdent CommitterIdent {
		get {
			byte[] raw = buffer;
			int nameB = RawParseUtils.Committer(raw, 0);
			if (nameB < 0) {
				return null;
			}
			return RawParseUtils.ParsePersonIdent(raw, nameB);
		}
	}

	/// <summary>Parse the complete commit message and decode it to a string.</summary>
	/// <value>decoded commit message as a string. Never null.</value>
	/// <remarks>
	/// This method parses and returns the message portion of the commit buffer,
	/// after taking the commit's character set into account and decoding the
	/// buffer using that character set. This method is a fairly expensive
	/// operation and produces a new string on each invocation.
	/// </remarks>
	public string FullMessage {
		get {
			byte[] raw = buffer;
			int msgB = RawParseUtils.CommitMessage(raw, 0);
			if (msgB < 0) {
				return "";
				//$NON-NLS-1$
			}
			return RawParseUtils.Decode(RawParseUtils.GuessEncoding(buffer), raw, msgB, raw.Length);
		}
	}

	/// <summary>Parse the commit message and return the first "line" of it.</summary>
	/// <value>
	/// decoded commit message as a string. Never null. The returned
	///         string does not contain any LFs, even if the first paragraph
	///         spanned multiple lines. Embedded LFs are converted to spaces.
	/// </value>
	/// <remarks>
	/// <para>
	/// The first line is everything up to the first pair of LFs. This is the
	/// "oneline" format, suitable for output in a single line display.
	/// </para><para>
	/// This method parses and returns the message portion of the commit buffer,
	/// after taking the commit's character set into account and decoding the
	/// buffer using that character set. This method is a fairly expensive
	/// operation and produces a new string on each invocation.</para>
	/// </remarks>
	public string ShortMessage {
		get {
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
	}

	internal static bool HasLF(byte[] r, int b, int e) {
		while (b < e) {
			if (r[b++] == '\n') {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// Parse the commit message and return its first line, i.e., everything up
	/// to but not including the first newline, if any.
	/// </summary>
	/// <value>
	/// the first line of the decoded commit message as a string; never
	///         <c>null</c>.
	/// </value>
	public string FirstMessageLine {
		get {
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
	}

	/// <summary>Determine the encoding of the commit message buffer.</summary>
	/// <value>the preferred encoding of <see cref="RevCommit.RawBuffer"/>; or null.</value>
	/// <remarks>
	/// <para>
	/// Locates the "encoding" header (if present) and returns its value. Due to
	/// corruption in the wild this may be an invalid encoding name that is not
	/// recognized by any character encoding library.
	/// </para><para>
	/// If no encoding header is present, null.</para>
	/// </remarks>
	public string EncodingName => RawParseUtils.ParseEncodingName(buffer);

	/// <summary>Determine the encoding of the commit message buffer.</summary>
	/// <value>the preferred encoding of <see cref="RevCommit.RawBuffer"/>.</value>
	/// <remarks>
	/// <para>
	/// Locates the "encoding" header (if present) and then returns the proper
	/// character set to apply to this buffer to evaluate its contents as
	/// character data.
	/// </para><para>
	/// If no encoding header is present <c>UTF-8</c> is assumed.</para><para>Throws <c>IllegalCharsetNameException</c> if the character set requested by the encoding header is
	///             malformed and unsupportable.</para><para>Throws <c>UnsupportedCharsetException</c> if the JRE does not support the character set requested by
	///             the encoding header.</para>
	/// </remarks>
	public Charset Encoding => RawParseUtils.ParseEncoding(buffer);

	/// <summary>Parse the footer lines (e.g. "Signed-off-by") for machine processing.</summary>
	/// <value>ordered list of footer lines; empty list if no footers found.</value>
	/// <remarks>
	/// <para>
	/// This method splits all of the footer lines out of the last paragraph of
	/// the commit message, providing each line as a key-value pair, ordered by
	/// the order of the line's appearance in the commit message itself.
	/// </para><para>
	/// A footer line's key must match the pattern <c>^[A-Za-z0-9-]+:</c>, while
	/// the value is free-form. The Value may be split over multiple lines with
	/// each subsequent line starting with at least one whitespace. Very common
	/// keys seen in the wild are:
	/// </para><list type="bullet">
	/// <item><description><c>Signed-off-by</c> (agrees to Developer Certificate of Origin)
	/// </description></item><item><description><c>Acked-by</c> (thinks change looks sane in context)
	/// </description></item><item><description><c>Reported-by</c> (originally found the issue this change fixes)
	/// </description></item><item><description><c>Tested-by</c> (validated change fixes the issue for them)
	/// </description></item><item><description><c>CC</c>, <c>Cc</c> (copy on all email related to this change)
	/// </description></item><item><description><c>Bug</c> (link to project's bug tracking system)
	/// </description></item></list>
	/// </remarks>
	public List<FooterLine> FooterLines => FooterLine.FromMessage(buffer);

	/// <summary>Get the values of all footer lines with the given key.</summary>
	/// <param name="keyName">footer key to find values of, case-insensitive.</param>
	/// <returns>
	/// values of footers with key of <c>keyName</c>, ordered by their
	///         order of appearance. Duplicates may be returned if the same
	///         footer appeared more than once. Empty list if no footers appear
	///         with the specified key, or there are no footers at all.
	/// </returns>
	/// <seealso cref="RevCommit.FooterLines"/>
	public List<string> GetFooterLines(string keyName) {
		return FooterLine.GetValues(FooterLines, keyName);
	}

	/// <summary>Get the values of all footer lines with the given key.</summary>
	/// <param name="key">footer key to find values of, case-insensitive.</param>
	/// <returns>
	/// values of footers with key of <c>keyName</c>, ordered by their
	///         order of appearance. Duplicates may be returned if the same
	///         footer appeared more than once. Empty list if no footers appear
	///         with the specified key, or there are no footers at all.
	/// </returns>
	/// <seealso cref="RevCommit.FooterLines"/>
	public List<string> GetFooterLines(FooterKey key) {
		return FooterLine.GetValues(FooterLines, key);
	}

	/// <summary>
	/// Get the distance of the commit from the root, as defined in
	/// <see cref="ICommitGraph"/>
	/// </summary>
	/// <value>the generation number</value>
	/// <remarks>
	/// Generation number is
	/// <see cref="Constants.CommitGenerationUnknown"/> when the
	/// commit is not in the commit-graph. If a commit-graph file was written by
	/// a version of Git that did not compute generation numbers, then those
	/// commits in commit-graph will have generation number represented by
	/// <see cref="Constants.CommitGenerationNotComputed"/>.
	/// </remarks>
	internal int Generation => generation;

	/// <summary>
	/// Get the distance of the commit from the root, as defined in
	/// <see cref="ICommitGraph"/>
	/// </summary>
	/// <value>
	/// the generation number, never
	///         <see cref="Constants.CommitGenerationNotComputed"/>
	/// </value>
	/// <remarks>
	/// This method differs from <c>getGeneration()</c> in that it will never
	/// return <see cref="Constants.CommitGenerationNotComputed"/>. If the
	/// Generation number was not calculated for this commit, then
	/// <see cref="Constants.CommitGenerationUnknown"/> will be returned instead.
	/// </remarks>
	internal int EffectiveGeneration {
		get {
			int gen = Generation;
			if (gen == Constants.CommitGenerationNotComputed) {
				return Constants.CommitGenerationUnknown;
			}
			return gen;
		}
	}

	/// <summary>Get the changed path filter of the commit.</summary>
	/// <param name="rw">A revwalk to load the commit graph (if available)</param>
	/// <returns>the changed path filter</returns>
	/// <remarks>
	/// This is null when there is no commit graph file, the commit is not in the
	/// commit graph file, or the commit graph file was generated without changed
	/// path filters.
	/// </remarks>
	public virtual ChangedPathFilter GetChangedPathFilter(RevWalk rw) {
		if (graphPosition >= 0) {
			return rw.CommitGraph().GetChangedPathFilter(graphPosition);
		}
		return null;
	}

	/// <summary>Reset this commit to allow another RevWalk with the same instances.</summary>
	/// <remarks>
	/// Subclasses must call <c>super.reset()</c> to ensure the
	/// basic information can be correctly cleared out.
	/// </remarks>
	public virtual void Reset() {
		inDegree = 0;
	}

	/// <summary>Discard the message buffer to reduce memory usage.</summary>
	/// <remarks>
	/// After discarding the memory usage of the <c>RevCommit</c> is reduced to
	/// only the <see cref="RevCommit.Tree"/> and <see cref="RevCommit.Parents"/> pointers and the
	/// time in <see cref="RevCommit.CommitTime"/>. Accessing other properties such as
	/// <see cref="RevCommit.AuthorIdent"/>, <see cref="RevCommit.CommitterIdent"/> or either message
	/// function requires reloading the buffer by invoking
	/// <see cref="RevWalk.ParseBody"/>.
	/// </remarks>
	public void DisposeBody() {
		buffer = null;
	}

	public override string ToString() {
		StringBuilder s = new StringBuilder();
		s.Append(Constants.TypeString(Type));
		s.Append(' ');
		s.Append(Name());
		s.Append(' ');
		s.Append(commitTime);
		s.Append(' ');
		AppendCoreFlags(s);
		return s.ToString();
	}
}
