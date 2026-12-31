/*
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2014, André de Oliveira <andre.oliveira@liferay.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Merge;

using Sharpen;
using RawText = NGit.Diff.RawText;

internal class MergeFormatterPass {
	private readonly EolAwareOutputStream @out;

	private readonly MergeResult res;

	private readonly List<string> seqName;

	private readonly Charset charset;

	private readonly bool threeWayMerge;

	private readonly bool writeBase;

	// diff3-style requested
	private string lastConflictingName;

	// is set to non-null whenever we are in
	// a conflict
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> where to write the textual
	///            presentation
	/// </param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="seqName">
	/// When a conflict is reported each conflicting range will get a
	///            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	///            " or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict markers. The
	///            names for the sequences are given in this list
	/// </param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	internal MergeFormatterPass(OutputStream @out, MergeResult res, List<string> seqName, Charset charset) : this(@out, res, seqName, charset, false) {
	}

	/// <param name="out">
	/// the <c>java.io.OutputStream</c> where to write the textual
	///            presentation
	/// </param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="seqName">
	/// When a conflict is reported each conflicting range will get a
	///            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	///            ", "|||||||" or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict
	///            markers. The names for the sequences are given in this list
	/// </param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	/// <param name="writeBase">base's contribution should be written in conflicts</param>
	internal MergeFormatterPass(OutputStream @out, MergeResult res, List<string> seqName, Charset charset, bool writeBase) {
		this.@out = new EolAwareOutputStream(@out);
		this.res = res;
		this.seqName = seqName;
		this.charset = charset;
		this.threeWayMerge = (res.Sequences.Size() == 3);
		this.writeBase = writeBase;
	}

	internal virtual void FormatMerge() {
		bool missingNewlineAtEnd = false;
		foreach (MergeChunk chunk in res) {
			if (!IsBase(chunk) || writeBase) {
				RawText seq = (RawText)(object)res.Sequences.Get(chunk.SequenceIndex);
				WriteConflictMetadata(chunk);
				// the lines with conflict-metadata are written. Now write the
				// chunk
				for (int i = chunk.Begin; i < chunk.End; i++) {
					WriteLine(seq, i);
				}
				missingNewlineAtEnd = seq.IsMissingNewlineAtEnd;
			}
		}
		// one possible leftover: if the merge result ended with a conflict we
		// have to close the last conflict here
		if (lastConflictingName != null) {
			WriteConflictEnd();
		}
		if (!missingNewlineAtEnd) {
			@out.Beginln();
		}
	}

	private void WriteConflictMetadata(MergeChunk chunk) {
		if (lastConflictingName != null && !IsTheirs(chunk) && !IsBase(chunk)) {
			// found the end of a conflict
			WriteConflictEnd();
		}
		if (IsOurs(chunk)) {
			// found the start of a conflict
			WriteConflictStart(chunk);
		}
		else if (IsTheirs(chunk)) {
			// found the theirs conflicting chunk
			WriteConflictChange(chunk);
		}
		else if (IsBase(chunk)) {
			// found the base conflicting chunk
			WriteConflictBase(chunk);
		}
	}

	private void WriteConflictEnd() {
		Writeln(">>>>>>> " + lastConflictingName);
		//$NON-NLS-1$
		lastConflictingName = null;
	}

	private void WriteConflictStart(MergeChunk chunk) {
		lastConflictingName = seqName.Get(chunk.SequenceIndex);
		Writeln("<<<<<<< " + lastConflictingName);
		//$NON-NLS-1$
	}

	private void WriteConflictChange(MergeChunk chunk) {
		/*
		 * In case of a non-three-way merge I'll add the name of the conflicting
		 * chunk behind the equal signs. I also append the name of the last
		 * conflicting chunk after the ending greater-than signs. If somebody
		 * knows a better notation to present non-three-way merges - feel free
		 * to correct here.
		 */
		lastConflictingName = seqName.Get(chunk.SequenceIndex);
		Writeln(threeWayMerge ? "=======" : "======= " + lastConflictingName);
	}

	private void WriteConflictBase(MergeChunk chunk) {
		lastConflictingName = seqName.Get(chunk.SequenceIndex);
		Writeln("||||||| " + lastConflictingName);
		//$NON-NLS-1$
	}

	private void Writeln(string s) {
		@out.Beginln();
		@out.Write((s + "\n").GetBytes(charset));
		//$NON-NLS-1$
	}

	private void WriteLine(RawText seq, int i) {
		@out.Beginln();
		seq.WriteLine(@out, i);
		// still BOL? It was a blank line. But writeLine won't lf, so we do.
		if (@out.IsBeginln) {
			@out.Write('\n');
		}
	}

	private bool IsBase(MergeChunk chunk) {
		return chunk.GetConflictState() == MergeChunk.ConflictState.BASE_CONFLICTING_RANGE;
	}

	private bool IsOurs(MergeChunk chunk) {
		return chunk.GetConflictState() == MergeChunk.ConflictState.FIRST_CONFLICTING_RANGE;
	}

	private bool IsTheirs(MergeChunk chunk) {
		return chunk.GetConflictState() == MergeChunk.ConflictState.NEXT_CONFLICTING_RANGE;
	}
}
