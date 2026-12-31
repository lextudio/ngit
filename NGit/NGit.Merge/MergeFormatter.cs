/*
 * Copyright (C) 2009, Christian Halstrick <christian.halstrick@sap.com> and others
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

/// <summary>A class to convert merge results into a Git conformant textual presentation</summary>
public class MergeFormatter {
	/// <summary>
	/// Formats the results of a merge of <see cref="RawText"/>
	/// objects in a Git conformant way. This method also assumes that the
	/// <see cref="RawText"/> objects being merged are line
	/// oriented files which use LF as delimiter. This method will also use LF to
	/// separate chunks and conflict metadata, therefore it fits only to texts
	/// that are LF-separated lines.
	/// </summary>
	/// <param name="out">the output stream where to write the textual presentation</param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="seqName">
	/// When a conflict is reported each conflicting range will get a
	///            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	///            " or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict markers. The
	///            names for the sequences are given in this list
	/// </param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void FormatMerge(OutputStream @out, MergeResult res, List<string> seqName, Charset charset) {
		(new MergeFormatterPass(@out, res, seqName, charset)).FormatMerge();
	}

	/// <summary>
	/// Formats the results of a merge of <see cref="RawText"/>
	/// objects in a Git conformant way using diff3 style. This method also
	/// assumes that the <see cref="RawText"/> objects being
	/// merged are line oriented files which use LF as delimiter. This method
	/// will also use LF to separate chunks and conflict metadata, therefore it
	/// fits only to texts that are LF-separated lines.
	/// </summary>
	/// <param name="out">the output stream where to write the textual presentation</param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="seqName">
	/// When a conflict is reported each conflicting range will get a
	///            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	///            ", "|||||||" or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict
	///            markers. The names for the sequences are given in this list
	/// </param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void FormatMergeDiff3(OutputStream @out, MergeResult res, List<string> seqName, Charset charset) {
		(new MergeFormatterPass(@out, res, seqName, charset, true)).FormatMerge();
	}

	/// <summary>
	/// Formats the results of a merge of exactly two
	/// <see cref="RawText"/> objects in a Git conformant way.
	/// This convenience method accepts the names for the three sequences (base
	/// and the two merged sequences) as explicit parameters and doesn't require
	/// the caller to specify a List
	/// </summary>
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> where to write the textual
	///            presentation
	/// </param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="baseName">the name ranges from the base should get</param>
	/// <param name="oursName">the name ranges from ours should get</param>
	/// <param name="theirsName">the name ranges from theirs should get</param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void FormatMerge(OutputStream @out, MergeResult res, string baseName, string oursName, string theirsName, Charset charset) {
		List<string> names = new ArrayList<string>(3);
		names.Add(baseName);
		names.Add(oursName);
		names.Add(theirsName);
		FormatMerge(@out, res, names, charset);
	}

	/// <summary>
	/// Formats the results of a merge of three
	/// <see cref="RawText"/> objects in a Git conformant way,
	/// using diff-3 style. This convenience method accepts the names for the
	/// three sequences (base and the two merged sequences) as explicit
	/// parameters and doesn't require the caller to specify a List
	/// </summary>
	/// <param name="out">
	/// the <c>java.io.OutputStream</c> where to write the textual
	///            presentation
	/// </param>
	/// <param name="res">the merge result which should be presented</param>
	/// <param name="baseName">the name ranges from the base should get</param>
	/// <param name="oursName">the name ranges from ours should get</param>
	/// <param name="theirsName">the name ranges from theirs should get</param>
	/// <param name="charset">the character set used when writing conflict metadata</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void FormatMergeDiff3(OutputStream @out, MergeResult res, string baseName, string oursName, string theirsName, Charset charset) {
		List<string> names = new ArrayList<string>(3);
		names.Add(baseName);
		names.Add(oursName);
		names.Add(theirsName);
		FormatMergeDiff3(@out, res, names, charset);
	}
}
