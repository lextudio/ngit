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

/*
 * A class to convert merge results into a Git conformant textual presentation
 */
public class MergeFormatter {
	/*
	 * Formats the results of a merge of {@link org.eclipse.jgit.diff.RawText}
	 * objects in a Git conformant way. This method also assumes that the
	 * {@link org.eclipse.jgit.diff.RawText} objects being merged are line
	 * oriented files which use LF as delimiter. This method will also use LF to
	 * separate chunks and conflict metadata, therefore it fits only to texts
	 * that are LF-separated lines.
	 *
	 * @param out
	 *            the output stream where to write the textual presentation
	 * @param res
	 *            the merge result which should be presented
	 * @param seqName
	 *            When a conflict is reported each conflicting range will get a
	 *            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	 *            " or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict markers. The
	 *            names for the sequences are given in this list
	 * @param charset
	 *            the character set used when writing conflict metadata
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 5.2
	 */
	public virtual void FormatMerge(OutputStream @out, MergeResult res, List<string> seqName, Charset charset) {
		(new MergeFormatterPass(@out, res, seqName, charset)).FormatMerge();
	}

	/*
	 * Formats the results of a merge of {@link org.eclipse.jgit.diff.RawText}
	 * objects in a Git conformant way using diff3 style. This method also
	 * assumes that the {@link org.eclipse.jgit.diff.RawText} objects being
	 * merged are line oriented files which use LF as delimiter. This method
	 * will also use LF to separate chunks and conflict metadata, therefore it
	 * fits only to texts that are LF-separated lines.
	 *
	 * @param out
	 *            the output stream where to write the textual presentation
	 * @param res
	 *            the merge result which should be presented
	 * @param seqName
	 *            When a conflict is reported each conflicting range will get a
	 *            name. This name is following the "&lt;&lt;&lt;&lt;&lt;&lt;&lt;
	 *            ", "|||||||" or "&gt;&gt;&gt;&gt;&gt;&gt;&gt; " conflict
	 *            markers. The names for the sequences are given in this list
	 * @param charset
	 *            the character set used when writing conflict metadata
	 * @throws java.io.IOException
	 *            if an IO error occurred
	 * @since 6.7
	 */
	public virtual void FormatMergeDiff3(OutputStream @out, MergeResult res, List<string> seqName, Charset charset) {
		(new MergeFormatterPass(@out, res, seqName, charset, true)).FormatMerge();
	}

	/*
	 * Formats the results of a merge of exactly two
	 * {@link org.eclipse.jgit.diff.RawText} objects in a Git conformant way.
	 * This convenience method accepts the names for the three sequences (base
	 * and the two merged sequences) as explicit parameters and doesn't require
	 * the caller to specify a List
	 *
	 * @param out
	 *            the {@link java.io.OutputStream} where to write the textual
	 *            presentation
	 * @param res
	 *            the merge result which should be presented
	 * @param baseName
	 *            the name ranges from the base should get
	 * @param oursName
	 *            the name ranges from ours should get
	 * @param theirsName
	 *            the name ranges from theirs should get
	 * @param charset
	 *            the character set used when writing conflict metadata
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 5.2
	 */
	public virtual void FormatMerge(OutputStream @out, MergeResult res, string baseName, string oursName, string theirsName, Charset charset) {
		List<string> names = new ArrayList<string>(3);
		names.Add(baseName);
		names.Add(oursName);
		names.Add(theirsName);
		FormatMerge(@out, res, names, charset);
	}

	/*
	 * Formats the results of a merge of three
	 * {@link org.eclipse.jgit.diff.RawText} objects in a Git conformant way,
	 * using diff-3 style. This convenience method accepts the names for the
	 * three sequences (base and the two merged sequences) as explicit
	 * parameters and doesn't require the caller to specify a List
	 *
	 * @param out
	 *            the {@link java.io.OutputStream} where to write the textual
	 *            presentation
	 * @param res
	 *            the merge result which should be presented
	 * @param baseName
	 *            the name ranges from the base should get
	 * @param oursName
	 *            the name ranges from ours should get
	 * @param theirsName
	 *            the name ranges from theirs should get
	 * @param charset
	 *            the character set used when writing conflict metadata
	 * @throws java.io.IOException
	 *            if an IO error occurred
	 * @since 6.7
	 */
	public virtual void FormatMergeDiff3(OutputStream @out, MergeResult res, string baseName, string oursName, string theirsName, Charset charset) {
		List<string> names = new ArrayList<string>(3);
		names.Add(baseName);
		names.Add(oursName);
		names.Add(theirsName);
		FormatMergeDiff3(@out, res, names, charset);
	}
}
