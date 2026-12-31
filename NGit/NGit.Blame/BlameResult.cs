/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Blame;

using Sharpen;
using PersonIdent = NGit.PersonIdent;
using RawText = NGit.Diff.RawText;
using RevCommit = NGit.Revwalk.RevCommit;

/// <summary>Collects line annotations for inspection by applications.</summary>
/// <remarks>
/// <para>
/// A result is usually updated incrementally as the BlameGenerator digs back
/// further through history. Applications that want to lay annotations down text
/// to the original source file in a viewer may find the BlameResult structure an
/// easy way to acquire the information, at the expense of keeping tables in
/// memory tracking every line of the result file.
/// </para><para>
/// This class is not thread-safe.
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
/// </remarks>
public class BlameResult {
	/// <summary>Construct a new BlameResult for a generator.</summary>
	/// <param name="gen">the generator the result will consume records from.</param>
	/// <returns>
	/// the new result object. null if the generator cannot find the path
	///         it starts from.
	/// </returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public static BlameResult Create(BlameGenerator gen) {
		string path = gen.ResultPath;
		RawText contents = gen.ResultContents;
		if (contents == null) {
			gen.Close();
			return null;
		}
		return new BlameResult(gen, path, contents);
	}

	private readonly string resultPath;

	private readonly RevCommit[] sourceCommits;

	private readonly PersonIdent[] sourceAuthors;

	private readonly PersonIdent[] sourceCommitters;

	private readonly string[] sourcePaths;

	/// <summary>Warning: these are actually 1-based.</summary>
	private readonly int[] sourceLines;

	private RawText resultContents;

	private BlameGenerator generator;

	private int lastLength;

	internal BlameResult(BlameGenerator bg, string path, RawText text) {
		generator = bg;
		resultPath = path;
		resultContents = text;
		int cnt = text.Size();
		sourceCommits = new RevCommit[cnt];
		sourceAuthors = new PersonIdent[cnt];
		sourceCommitters = new PersonIdent[cnt];
		sourceLines = new int[cnt];
		sourcePaths = new string[cnt];
	}

	/// <summary>Get result path</summary>
	/// <value>path of the file this result annotates</value>
	public virtual string ResultPath => resultPath;

	/// <summary>Get result contents</summary>
	/// <value>contents of the result file, available for display</value>
	public virtual RawText ResultContents => resultContents;

	/// <summary>Throw away the <see cref="BlameResult.ResultContents"/>.</summary>
	public virtual void DiscardResultContents() {
		resultContents = null;
	}

	/// <summary>Check if the given result line has been annotated yet.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>true if the data has been annotated, false otherwise.</returns>
	public virtual bool HasSourceData(int idx) {
		return sourceLines[idx] != 0;
	}

	/// <summary>Check if the given result line has been annotated yet.</summary>
	/// <param name="start">first index to examine.</param>
	/// <param name="end">last index to examine.</param>
	/// <returns>true if the data has been annotated, false otherwise.</returns>
	public virtual bool HasSourceData(int start, int end) {
		for (; start < end; start++) {
			if (sourceLines[start] == 0) {
				return false;
			}
		}
		return true;
	}

	/// <summary>Get the commit that provided the specified line of the result.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>commit that provided line <c>idx</c>. May be null.</returns>
	/// <remarks>
	/// The source commit may be null if the line was blamed to an uncommitted
	/// revision, such as the working tree copy, or during a reverse blame if the
	/// line survives to the end revision (e.g. the branch tip).
	/// </remarks>
	public virtual RevCommit GetSourceCommit(int idx) {
		return sourceCommits[idx];
	}

	/// <summary>Get the author that provided the specified line of the result.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>author that provided line <c>idx</c>. May be null.</returns>
	public virtual PersonIdent GetSourceAuthor(int idx) {
		return sourceAuthors[idx];
	}

	/// <summary>Get the committer that provided the specified line of the result.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>committer that provided line <c>idx</c>. May be null.</returns>
	public virtual PersonIdent GetSourceCommitter(int idx) {
		return sourceCommitters[idx];
	}

	/// <summary>Get the file path that provided the specified line of the result.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>source file path that provided line <c>idx</c>.</returns>
	public virtual string GetSourcePath(int idx) {
		return sourcePaths[idx];
	}

	/// <summary>Get the corresponding line number in the source file.</summary>
	/// <param name="idx">line to read data of, 0 based.</param>
	/// <returns>matching line number in the source file.</returns>
	public virtual int GetSourceLine(int idx) {
		return sourceLines[idx] - 1;
	}

	/// <summary>Compute all pending information.</summary>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public virtual void ComputeAll() {
		BlameGenerator gen = generator;
		if (gen == null) {
			return;
		}
		try {
			while (gen.Next()) {
				LoadFrom(gen);
			}
		}
		finally {
			gen.Close();
			generator = null;
		}
	}

	/// <summary>Compute the next available segment and return the first index.</summary>
	/// <returns>index that is now available. -1 if no more are available.</returns>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	/// <remarks>
	/// Computes one segment and returns to the caller the first index that is
	/// available. After return the caller can also inspect <see cref="BlameResult.LastLength"/>
	/// to determine how many lines of the result were computed.
	/// </remarks>
	public virtual int ComputeNext() {
		BlameGenerator gen = generator;
		if (gen == null) {
			return -1;
		}
		if (gen.Next()) {
			LoadFrom(gen);
			lastLength = gen.RegionLength;
			return gen.ResultStart;
		}
		gen.Close();
		generator = null;
		return -1;
	}

	/// <summary>Get last length</summary>
	/// <returns>length of the last segment found by <see cref="BlameResult.ComputeNext"/></returns>
	public virtual int LastLength() {
		return lastLength;
	}

	/// <summary>Compute until the entire range has been populated.</summary>
	/// <param name="start">first index to examine (inclusive).</param>
	/// <param name="end">end index (exclusive).</param>
	/// <exception cref="System.IO.IOException">the repository cannot be read.</exception>
	public virtual void ComputeRange(int start, int end) {
		BlameGenerator gen = generator;
		if (gen == null) {
			return;
		}
		if (start == 0 && end == resultContents.Size()) {
			ComputeAll();
			return;
		}
		while (start < end) {
			if (HasSourceData(start, end)) {
				return;
			}
			if (!gen.Next()) {
				gen.Close();
				generator = null;
				return;
			}
			LoadFrom(gen);
			// If the result contains either end of our current range bounds,
			// update the bounds to avoid scanning that section during the
			// next loop iteration.
			int resLine = gen.ResultStart;
			int resEnd = gen.ResultEnd;
			if (resLine <= start && start < resEnd) {
				start = resEnd;
			}
			if (resLine <= end && end < resEnd) {
				end = resLine;
			}
		}
	}

	public override string ToString() {
		StringBuilder r = new StringBuilder();
		r.Append("BlameResult: ");
		//$NON-NLS-1$
		r.Append(ResultPath);
		return r.ToString();
	}

	private void LoadFrom(BlameGenerator gen) {
		RevCommit srcCommit = gen.SourceCommit;
		PersonIdent srcAuthor = gen.SourceAuthor;
		PersonIdent srcCommitter = gen.SourceCommitter;
		string srcPath = gen.SourcePath;
		int srcLine = gen.SourceStart;
		int resLine = gen.ResultStart;
		int resEnd = gen.ResultEnd;
		for (; resLine < resEnd; resLine++) {
			// Reverse blame can generate multiple results for the same line.
			// Favor the first one selected, as this is the oldest and most
			// likely to be nearest to the inquiry made by the user.
			if (sourceLines[resLine] != 0) {
				continue;
			}
			sourceCommits[resLine] = srcCommit;
			sourceAuthors[resLine] = srcAuthor;
			sourceCommitters[resLine] = srcCommitter;
			sourcePaths[resLine] = srcPath;
			// Since sourceLines is 1-based to permit hasSourceData to use 0 to
			// mean the line has not been annotated yet, pre-increment instead
			// of the traditional post-increment when making the assignment.
			sourceLines[resLine] = ++srcLine;
		}
	}
}
