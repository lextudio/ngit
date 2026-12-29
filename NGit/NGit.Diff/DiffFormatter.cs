/*
 * Copyright (C) 2009, Google Inc.
 * Copyright (C) 2008-2020, Johannes E. Schindelin <johannes.schindelin@gmx.de> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using AmbiguousObjectException = NGit.Errors.AmbiguousObjectException;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using AnyObjectId = NGit.AnyObjectId;
using Attribute = NGit.Attributes.Attribute;
using BinaryBlobException = NGit.Errors.BinaryBlobException;
using CanceledException = NGit.Api.Errors.CanceledException;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using FileHeader = NGit.Patch.FileHeader;
using FileMode = NGit.FileMode;
using FollowFilter = NGit.Revwalk.FollowFilter;
using IndexDiffFilter = NGit.Treewalk.Filter.IndexDiffFilter;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NotIgnoredFilter = NGit.Treewalk.Filter.NotIgnoredFilter;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using ProgressMonitor = NGit.ProgressMonitor;
using QuotedString = NGit.Util.QuotedString;
using Repository = NGit.Repository;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * Format a Git style patch script.
 */
public class DiffFormatter : AutoCloseable {
	private const int DEFAULT_BINARY_FILE_THRESHOLD = PackConfig.DEFAULT_BIG_FILE_THRESHOLD;

	private static readonly byte[] noNewLine = Constants.EncodeASCII("\\ No newline at end of file\n");

	//$NON-NLS-1$
	/* Magic return content indicating it is empty or no content present. */
	private static readonly byte[] EMPTY = new byte[] {  };

	private readonly OutputStream @out;

	private ObjectReader reader;

	private bool closeReader;

	private DiffConfig diffCfg;

	private int context = 3;

	private int abbreviationLength = Constants.OBJECT_ID_ABBREV_STRING_LENGTH;

	private DiffAlgorithm diffAlgorithm;

	private RawTextComparator comparator = RawTextComparator.DEFAULT;

	private int binaryFileThreshold = DEFAULT_BINARY_FILE_THRESHOLD;

	private string oldPrefix = "a/";

	//$NON-NLS-1$
	private string newPrefix = "b/";

	//$NON-NLS-1$
	private TreeFilter pathFilter = TreeFilter.ALL;

	private RenameDetector renameDetector;

	private ProgressMonitor progressMonitor;

	private ContentSource.Pair source;

	private Repository repository;

	private bool? quotePaths;

	/*
	 * Create a new formatter with a default level of context.
	 *
	 * @param out
	 *            the stream the formatter will write line data to. This stream
	 *            should have buffering arranged by the caller, as many small
	 *            writes are performed to it.
	 */
	public DiffFormatter(OutputStream @out) {
		this.@out = @out;
	}

	/*
	 * Get output stream
	 *
	 * @return the stream we are outputting data to
	 */
	protected internal virtual OutputStream GetOutputStream() {
		return @out;
	}

	/*
	 * Set the repository the formatter can load object contents from.
	 *
	 * Once a repository has been set, the formatter must be released to ensure
	 * the internal ObjectReader is able to release its resources.
	 *
	 * @param repository
	 *            source repository holding referenced objects.
	 */
	public virtual void SetRepository(Repository repository) {
		this.repository = repository;
		SetReader(repository.NewObjectReader(), repository.GetConfig(), true);
	}

	/*
	 * Set the repository the formatter can load object contents from.
	 *
	 * @param reader
	 *            source reader holding referenced objects. Caller is responsible
	 *            for closing the reader.
	 * @param cfg
	 *            config specifying diff algorithm and rename detection options.
	 * @since 4.5
	 */
	public virtual void SetReader(ObjectReader reader, Config cfg) {
		SetReader(reader, cfg, false);
	}

	private void SetReader(ObjectReader reader, Config cfg, bool closeReader) {
		Close();
		this.closeReader = closeReader;
		this.reader = reader;
		this.diffCfg = cfg.Get<DiffConfig>(DiffConfig.KEY);
		if (quotePaths == null) {
			quotePaths = Boolean.ValueOf(cfg.GetBoolean(ConfigConstants.CONFIG_CORE_SECTION, ConfigConstants.CONFIG_KEY_QUOTE_PATH, true));
		}
		ContentSource cs = ContentSource.Create(reader);
		source = new ContentSource.Pair(cs, cs);
		if (diffCfg.IsNoPrefix()) {
			SetOldPrefix("");
			//$NON-NLS-1$
			SetNewPrefix("");
			//$NON-NLS-1$
		}
		SetDetectRenames(diffCfg.IsRenameDetectionEnabled());
		diffAlgorithm = DiffAlgorithm.GetAlgorithm(cfg.GetEnum<DiffAlgorithm.SupportedAlgorithm>(ConfigConstants.CONFIG_DIFF_SECTION, null, ConfigConstants.CONFIG_KEY_ALGORITHM, DiffAlgorithm.SupportedAlgorithm.HISTOGRAM));
	}

	/*
	 * Change the number of lines of context to display.
	 *
	 * @param lineCount
	 *            number of lines of context to see before the first
	 *            modification and after the last modification within a hunk of
	 *            the modified file.
	 */
	public virtual void SetContext(int lineCount) {
		if (lineCount < 0) {
			throw new System.ArgumentException(JGitText.Get().contextMustBeNonNegative);
		}
		context = lineCount;
	}

	/*
	 * Change the number of digits to show in an ObjectId.
	 *
	 * @param count
	 *            number of digits to show in an ObjectId.
	 */
	public virtual void SetAbbreviationLength(int count) {
		if (count < 0) {
			throw new System.ArgumentException(JGitText.Get().abbreviationLengthMustBeNonNegative);
		}
		abbreviationLength = count;
	}

	/*
	 * Set the algorithm that constructs difference output.
	 *
	 * @param alg
	 *            the algorithm to produce text file differences.
	 * @see HistogramDiff
	 */
	public virtual void SetDiffAlgorithm(DiffAlgorithm alg) {
		diffAlgorithm = alg;
	}

	/*
	 * Set the line equivalence function for text file differences.
	 *
	 * @param cmp
	 *            The equivalence function used to determine if two lines of
	 *            text are identical. The function can be changed to ignore
	 *            various types of whitespace.
	 * @see RawTextComparator#DEFAULT
	 * @see RawTextComparator#WS_IGNORE_ALL
	 * @see RawTextComparator#WS_IGNORE_CHANGE
	 * @see RawTextComparator#WS_IGNORE_LEADING
	 * @see RawTextComparator#WS_IGNORE_TRAILING
	 */
	public virtual void SetDiffComparator(RawTextComparator cmp) {
		comparator = cmp;
	}

	/*
	 * Set maximum file size for text files.
	 *
	 * Files larger than this size will be treated as though they are binary and
	 * not text. Default is {@value #DEFAULT_BINARY_FILE_THRESHOLD} .
	 *
	 * @param threshold
	 *            the limit, in bytes. Files larger than this size will be
	 *            assumed to be binary, even if they aren't.
	 */
	public virtual void SetBinaryFileThreshold(int threshold) {
		this.binaryFileThreshold = threshold;
	}

	/*
	 * Set the prefix applied in front of old file paths.
	 *
	 * @param prefix
	 *            the prefix in front of old paths. Typically this is the
	 *            standard string {@code "a/"}, but may be any prefix desired by
	 *            the caller. Must not be null. Use the empty string to have no
	 *            prefix at all.
	 */
	public virtual void SetOldPrefix(string prefix) {
		oldPrefix = prefix;
	}

	/*
	 * Get the prefix applied in front of old file paths.
	 *
	 * @return the prefix
	 * @since 2.0
	 */
	public virtual string GetOldPrefix() {
		return this.oldPrefix;
	}

	/*
	 * Set the prefix applied in front of new file paths.
	 *
	 * @param prefix
	 *            the prefix in front of new paths. Typically this is the
	 *            standard string {@code "b/"}, but may be any prefix desired by
	 *            the caller. Must not be null. Use the empty string to have no
	 *            prefix at all.
	 */
	public virtual void SetNewPrefix(string prefix) {
		newPrefix = prefix;
	}

	/*
	 * Get the prefix applied in front of new file paths.
	 *
	 * @return the prefix
	 * @since 2.0
	 */
	public virtual string GetNewPrefix() {
		return this.newPrefix;
	}

	/*
	 * Get if rename detection is enabled
	 *
	 * @return true if rename detection is enabled
	 */
	public virtual bool IsDetectRenames() {
		return renameDetector != null;
	}

	/*
	 * Enable or disable rename detection.
	 *
	 * Before enabling rename detection the repository must be set with
	 * {@link #setRepository(Repository)}. Once enabled the detector can be
	 * configured away from its defaults by obtaining the instance directly from
	 * {@link #getRenameDetector()} and invoking configuration.
	 *
	 * @param on
	 *            if rename detection should be enabled.
	 */
	public virtual void SetDetectRenames(bool on) {
		if (on && renameDetector == null) {
			AssertHaveReader();
			renameDetector = new RenameDetector(reader, diffCfg);
		}
		else if (!on) {
			renameDetector = null;
		}
	}

	/*
	 * Get rename detector
	 *
	 * @return the rename detector if rename detection is enabled
	 */
	public virtual RenameDetector GetRenameDetector() {
		return renameDetector;
	}

	/*
	 * Set the progress monitor for long running rename detection.
	 *
	 * @param pm
	 *            progress monitor to receive rename detection status through.
	 */
	public virtual void SetProgressMonitor(ProgressMonitor pm) {
		progressMonitor = pm;
	}

	/*
	 * Sets whether or not path names should be quoted.
	 * <p>
	 * By default the setting of git config {@code core.quotePath} is active,
	 * but this can be overridden through this method.
	 * </p>
	 *
	 * @param quote
	 *            whether to quote path names
	 * @since 5.6
	 */
	public virtual void SetQuotePaths(bool quote) {
		quotePaths = Boolean.ValueOf(quote);
	}

	/*
	 * Set the filter to produce only specific paths.
	 *
	 * If the filter is an instance of
	 * {@link org.eclipse.jgit.revwalk.FollowFilter}, the filter path will be
	 * updated during successive scan or format invocations. The updated path
	 * can be obtained from {@link #getPathFilter()}.
	 *
	 * @param filter
	 *            the tree filter to apply.
	 */
	public virtual void SetPathFilter(TreeFilter filter) {
		pathFilter = filter != null ? filter : TreeFilter.ALL;
	}

	/*
	 * Get path filter
	 *
	 * @return the current path filter
	 */
	public virtual TreeFilter GetPathFilter() {
		return pathFilter;
	}

	/*
	 * Flush the underlying output stream of this formatter.
	 *
	 * @throws java.io.IOException
	 *             the stream's own flush method threw an exception.
	 */
	public virtual void Flush() {
		@out.Flush();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Release the internal ObjectReader state.
	 *
	 * @since 4.0
	 */
	public virtual void Close() {
		if (reader != null && closeReader) {
			reader.Close();
		}
	}

	/*
	 * Determine the differences between two trees.
	 *
	 * No output is created, instead only the file paths that are different are
	 * returned. Callers may choose to format these paths themselves, or convert
	 * them into {@link org.eclipse.jgit.patch.FileHeader} instances with a
	 * complete edit list by calling {@link #toFileHeader(DiffEntry)}.
	 * <p>
	 * Either side may be null to indicate that the tree has beed added or
	 * removed. The diff will be computed against nothing.
	 *
	 * @param a
	 *            the old (or previous) side or null
	 * @param b
	 *            the new (or updated) side or null
	 * @return the paths that are different.
	 * @throws java.io.IOException
	 *             trees cannot be read or file contents cannot be read.
	 */
	public virtual List<DiffEntry> Scan(AnyObjectId a, AnyObjectId b) {
		AssertHaveReader();
		using (RevWalk rw = new RevWalk(reader))
		{
			RevTree aTree = a != null ? rw.ParseTree(a) : null;
			RevTree bTree = b != null ? rw.ParseTree(b) : null;
			return Scan(aTree, bTree);
		}
	}

	/*
	 * Determine the differences between two trees.
	 *
	 * No output is created, instead only the file paths that are different are
	 * returned. Callers may choose to format these paths themselves, or convert
	 * them into {@link org.eclipse.jgit.patch.FileHeader} instances with a
	 * complete edit list by calling {@link #toFileHeader(DiffEntry)}.
	 * <p>
	 * Either side may be null to indicate that the tree has beed added or
	 * removed. The diff will be computed against nothing.
	 *
	 * @param a
	 *            the old (or previous) side or null
	 * @param b
	 *            the new (or updated) side or null
	 * @return the paths that are different.
	 * @throws java.io.IOException
	 *             trees cannot be read or file contents cannot be read.
	 */
	public virtual List<DiffEntry> Scan(RevTree a, RevTree b) {
		AssertHaveReader();
		AbstractTreeIterator aIterator = MakeIteratorFromTreeOrNull(a);
		AbstractTreeIterator bIterator = MakeIteratorFromTreeOrNull(b);
		return Scan(aIterator, bIterator);
	}

	private AbstractTreeIterator MakeIteratorFromTreeOrNull(RevTree tree) {
		if (tree != null) {
			CanonicalTreeParser parser = new CanonicalTreeParser();
			parser.Reset(reader, tree);
			return parser;
		}
		return new EmptyTreeIterator();
	}

	/*
	 * Determine the differences between two trees.
	 *
	 * No output is created, instead only the file paths that are different are
	 * returned. Callers may choose to format these paths themselves, or convert
	 * them into {@link org.eclipse.jgit.patch.FileHeader} instances with a
	 * complete edit list by calling {@link #toFileHeader(DiffEntry)}.
	 *
	 * @param a
	 *            the old (or previous) side.
	 * @param b
	 *            the new (or updated) side.
	 * @return the paths that are different.
	 * @throws java.io.IOException
	 *             trees cannot be read or file contents cannot be read.
	 */
	public virtual List<DiffEntry> Scan(AbstractTreeIterator a, AbstractTreeIterator b) {
		AssertHaveReader();
		TreeWalk walk = new TreeWalk(repository, reader);
		int aIndex = walk.AddTree(a);
		int bIndex = walk.AddTree(b);
		if (repository != null) {
			if (a is WorkingTreeIterator && b is DirCacheIterator) {
				((WorkingTreeIterator)a).SetDirCacheIterator(walk, bIndex);
			}
			else if (b is WorkingTreeIterator && a is DirCacheIterator) {
				((WorkingTreeIterator)b).SetDirCacheIterator(walk, aIndex);
			}
		}
		walk.SetRecursive(true);
		TreeFilter filter = GetDiffTreeFilterFor(a, b);
		if (pathFilter is FollowFilter) {
			walk.SetFilter(AndTreeFilter.Create(PathFilter.Create(((FollowFilter)pathFilter).GetPath()), filter));
		}
		else {
			walk.SetFilter(AndTreeFilter.Create(pathFilter, filter));
		}
		source = new ContentSource.Pair(Source(a), Source(b));
		List<DiffEntry> files = DiffEntry.Scan(walk);
		if (pathFilter is FollowFilter && IsAdd(files)) {
			// The file we are following was added here, find where it
			// came from so we can properly show the rename or copy,
			// then continue digging backwards.
			//
			a.Reset();
			b.Reset();
			walk.Reset();
			walk.AddTree(a);
			walk.AddTree(b);
			walk.SetFilter(filter);
			if (renameDetector == null) {
				SetDetectRenames(true);
			}
			files = UpdateFollowFilter(DetectRenames(DiffEntry.Scan(walk)));
		}
		else if (renameDetector != null) {
			files = DetectRenames(files);
		}
		return files;
	}

	private static TreeFilter GetDiffTreeFilterFor(AbstractTreeIterator a, AbstractTreeIterator b) {
		if (a is DirCacheIterator && b is WorkingTreeIterator) {
			return new IndexDiffFilter(0, 1);
		}
		if (a is WorkingTreeIterator && b is DirCacheIterator) {
			return new IndexDiffFilter(1, 0);
		}
		TreeFilter filter = TreeFilter.ANY_DIFF;
		if (a is WorkingTreeIterator) {
			filter = AndTreeFilter.Create(new NotIgnoredFilter(0), filter);
		}
		if (b is WorkingTreeIterator) {
			filter = AndTreeFilter.Create(new NotIgnoredFilter(1), filter);
		}
		return filter;
	}

	private ContentSource Source(AbstractTreeIterator iterator) {
		if (iterator is WorkingTreeIterator) {
			return ContentSource.Create((WorkingTreeIterator)iterator);
		}
		return ContentSource.Create(reader);
	}

	private List<DiffEntry> DetectRenames(List<DiffEntry> files) {
		renameDetector.Reset();
		renameDetector.AddAll(files);
		try {
			return renameDetector.Compute(reader, progressMonitor);
		}
		catch (CanceledException e) {
			// TODO: consider propagating once bug 536323 is tackled
			// (making DiffEntry.scan() and DiffFormatter.scan() and
			// format() cancellable).
			return Collections.EmptyList<DiffEntry>();
		}
	}

	private bool IsAdd(List<DiffEntry> files) {
		string oldPath = ((FollowFilter)pathFilter).GetPath();
		foreach (DiffEntry ent in files) {
			if (ent.GetChangeType() == DiffEntry.ChangeType.ADD && ent.GetNewPath().Equals(oldPath)) {
				return true;
			}
		}
		return false;
	}

	private List<DiffEntry> UpdateFollowFilter(List<DiffEntry> files) {
		string oldPath = ((FollowFilter)pathFilter).GetPath();
		foreach (DiffEntry ent in files) {
			if (IsRename(ent) && ent.GetNewPath().Equals(oldPath)) {
				pathFilter = FollowFilter.Create(ent.GetOldPath(), diffCfg);
				return Collections.SingletonList<DiffEntry>(ent);
			}
		}
		return Collections.EmptyList<DiffEntry>();
	}

	private static bool IsRename(DiffEntry ent) {
		return ent.GetChangeType() == DiffEntry.ChangeType.RENAME || ent.GetChangeType() == DiffEntry.ChangeType.COPY;
	}

	/*
	 * Format the differences between two trees.
	 *
	 * The patch is expressed as instructions to modify {@code a} to make it
	 * {@code b}.
	 * <p>
	 * Either side may be null to indicate that the tree has beed added or
	 * removed. The diff will be computed against nothing.
	 *
	 * @param a
	 *            the old (or previous) side or null
	 * @param b
	 *            the new (or updated) side or null
	 * @throws java.io.IOException
	 *             trees cannot be read, file contents cannot be read, or the
	 *             patch cannot be output.
	 */
	public virtual void Format(AnyObjectId a, AnyObjectId b) {
		Format(Scan(a, b));
	}

	/*
	 * Format the differences between two trees.
	 *
	 * The patch is expressed as instructions to modify {@code a} to make it
	 * {@code b}.
	 *
	 * <p>
	 * Either side may be null to indicate that the tree has beed added or
	 * removed. The diff will be computed against nothing.
	 *
	 * @param a
	 *            the old (or previous) side or null
	 * @param b
	 *            the new (or updated) side or null
	 * @throws java.io.IOException
	 *             trees cannot be read, file contents cannot be read, or the
	 *             patch cannot be output.
	 */
	public virtual void Format(RevTree a, RevTree b) {
		Format(Scan(a, b));
	}

	/*
	 * Format the differences between two trees.
	 *
	 * The patch is expressed as instructions to modify {@code a} to make it
	 * {@code b}.
	 * <p>
	 * Either side may be null to indicate that the tree has beed added or
	 * removed. The diff will be computed against nothing.
	 *
	 * @param a
	 *            the old (or previous) side or null
	 * @param b
	 *            the new (or updated) side or null
	 * @throws java.io.IOException
	 *             trees cannot be read, file contents cannot be read, or the
	 *             patch cannot be output.
	 */
	public virtual void Format(AbstractTreeIterator a, AbstractTreeIterator b) {
		Format(Scan(a, b));
	}

	/*
	 * Format a patch script from a list of difference entries. Requires
	 * {@link #scan(AbstractTreeIterator, AbstractTreeIterator)} to have been
	 * called first.
	 *
	 * @param entries
	 *            entries describing the affected files.
	 * @throws java.io.IOException
	 *             a file's content cannot be read, or the output stream cannot
	 *             be written to.
	 */
	public virtual void Format<T0_>(List<T0_> entries) where T0_ : DiffEntry {
		foreach (DiffEntry ent in entries) {
			Format(ent);
		}
	}

	/*
	 * Format a patch script for one file entry.
	 *
	 * @param ent
	 *            the entry to be formatted.
	 * @throws java.io.IOException
	 *             a file's content cannot be read, or the output stream cannot
	 *             be written to.
	 */
	public virtual void Format(DiffEntry ent) {
		DiffFormatter.FormatResult res = CreateFormatResult(ent);
		Format(res.header, res.a, res.b, GetDiffDriver(ent));
	}

	private static byte[] WriteGitLinkText(AbbreviatedObjectId id) {
		if (ObjectId.ZeroId().Equals(id.ToObjectId())) {
			return EMPTY;
		}
		return Constants.EncodeASCII("Subproject commit " + id.Name() + "\n");
		//$NON-NLS-1$
	}

	private string Format(AbbreviatedObjectId id) {
		if (id.IsComplete() && reader != null) {
			try {
				id = reader.Abbreviate(id.ToObjectId(), abbreviationLength);
			}
			catch (System.IO.IOException cannotAbbreviate) {
				// Ignore this. We'll report the full identity.
			}
		}
		return id.Name();
	}

	private string QuotePath(string path) {
		if (quotePaths == null || quotePaths.BooleanValue()) {
			return QuotedString.GIT_PATH.Quote(path);
		}
		return QuotedString.GIT_PATH_MINIMAL.Quote(path);
	}

	/*
	 * Format a patch script, reusing a previously parsed FileHeader.
	 * <p>
	 * This formatter is primarily useful for editing an existing patch script
	 * to increase or reduce the number of lines of context within the script.
	 * All header lines are reused as-is from the supplied FileHeader.
	 *
	 * @param head
	 *            existing file header containing the header lines to copy.
	 * @param a
	 *            text source for the pre-image version of the content. This
	 *            must match the content of
	 *            {@link org.eclipse.jgit.patch.FileHeader#getOldId()}.
	 * @param b
	 *            text source for the post-image version of the content. This
	 *            must match the content of
	 *            {@link org.eclipse.jgit.patch.FileHeader#getNewId()}.
	 * @param diffDriver
	 *            the diff driver used to obtain function names in hunk headers
	 * @throws java.io.IOException
	 *            writing to the supplied stream failed.
	 * @since 6.10.1
	 */
	public virtual void Format(FileHeader head, RawText a, RawText b, DiffDriver diffDriver) {
		// Reuse the existing FileHeader as-is by blindly copying its
		// header lines, but avoiding its hunks. Instead we recreate
		// the hunks from the text instances we have been supplied.
		//
		int start = head.GetStartOffset();
		int end = head.GetEndOffset();
		if (!head.GetHunks().IsEmpty()) {
			end = head.GetHunks().Get(0).GetStartOffset();
		}
		@out.Write(head.GetBuffer(), start, end - start);
		if (head.GetPatchType() == FileHeader.PatchType.UNIFIED) {
			Format(head.ToEditList(), a, b, diffDriver);
		}
	}

	/*
	 * Format a patch script, reusing a previously parsed FileHeader.
	 * <p>
	 * This formatter is primarily useful for editing an existing patch script
	 * to increase or reduce the number of lines of context within the script.
	 * All header lines are reused as-is from the supplied FileHeader.
	 *
	 * @param head
	 * 		existing file header containing the header lines to copy.
	 * @param a
	 * 		text source for the pre-image version of the content. This must match
	 * 		the content of {@link org.eclipse.jgit.patch.FileHeader#getOldId()}.
	 * @param b
	 * 		text source for the post-image version of the content. This must match
	 * 		the content of {@link org.eclipse.jgit.patch.FileHeader#getNewId()}.
	 * @throws java.io.IOException
	 * 		writing to the supplied stream failed.
	 */
	public virtual void Format(FileHeader head, RawText a, RawText b) {
		Format(head, a, b, null);
	}

	/*
	 * Formats a list of edits in unified diff format
	 *
	 * @param edits
	 * 		some differences which have been calculated between A and B
	 * @param a
	 * 		the text A which was compared
	 * @param b
	 * 		the text B which was compared
	 * @throws java.io.IOException
	 * 		if an IO error occurred
	 */
	public virtual void Format(EditList edits, RawText a, RawText b) {
		Format(edits, a, b, null);
	}

	/*
	 * Formats a list of edits in unified diff format
	 *
	 * @param edits
	 *            some differences which have been calculated between A and B
	 * @param a
	 *            the text A which was compared
	 * @param b
	 *            the text B which was compared
	 * @param diffDriver
	 *            the diff driver used to obtain function names in hunk headers
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 6.10.1
	 */
	public virtual void Format(EditList edits, RawText a, RawText b, DiffDriver diffDriver) {
		for (int curIdx = 0; curIdx < edits.Size(); ) {
			Edit curEdit = edits.Get(curIdx);
			int endIdx = FindCombinedEnd(edits, curIdx);
			Edit endEdit = edits.Get(endIdx);
			int aCur = (int)JavaMath.Max(0, (long)curEdit.GetBeginA() - context);
			int bCur = (int)JavaMath.Max(0, (long)curEdit.GetBeginB() - context);
			int aEnd = (int)JavaMath.Min(a.Size(), (long)endEdit.GetEndA() + context);
			int bEnd = (int)JavaMath.Min(b.Size(), (long)endEdit.GetEndB() + context);
			WriteHunkHeader(aCur, aEnd, bCur, bEnd, GetFuncName(a, aCur - 1, diffDriver));
			while (aCur < aEnd || bCur < bEnd) {
				if (aCur < curEdit.GetBeginA() || endIdx + 1 < curIdx) {
					WriteContextLine(a, aCur);
					if (IsEndOfLineMissing(a, aCur)) {
						@out.Write(noNewLine);
					}
					aCur++;
					bCur++;
				}
				else if (aCur < curEdit.GetEndA()) {
					WriteRemovedLine(a, aCur);
					if (IsEndOfLineMissing(a, aCur)) {
						@out.Write(noNewLine);
					}
					aCur++;
				}
				else if (bCur < curEdit.GetEndB()) {
					WriteAddedLine(b, bCur);
					if (IsEndOfLineMissing(b, bCur)) {
						@out.Write(noNewLine);
					}
					bCur++;
				}
				if (End(curEdit, aCur, bCur) && ++curIdx < edits.Size()) {
					curEdit = edits.Get(curIdx);
				}
			}
		}
	}

	/*
	 * Output a line of context (unmodified line).
	 *
	 * @param text
	 *            RawText for accessing raw data
	 * @param line
	 *            the line number within text
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual void WriteContextLine(RawText text, int line) {
		WriteLine(' ', text, line);
	}

	private static bool IsEndOfLineMissing(RawText text, int line) {
		return line + 1 == text.Size() && text.IsMissingNewlineAtEnd();
	}

	/*
	 * Output an added line.
	 *
	 * @param text
	 *            RawText for accessing raw data
	 * @param line
	 *            the line number within text
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual void WriteAddedLine(RawText text, int line) {
		WriteLine('+', text, line);
	}

	/*
	 * Output a removed line
	 *
	 * @param text
	 *            RawText for accessing raw data
	 * @param line
	 *            the line number within text
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual void WriteRemovedLine(RawText text, int line) {
		WriteLine('-', text, line);
	}

	/*
	 * Output a hunk header
	 *
	 * @param aStartLine
	 *            within first source
	 * @param aEndLine
	 *            within first source
	 * @param bStartLine
	 *            within second source
	 * @param bEndLine
	 *            within second source
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	protected internal virtual void WriteHunkHeader(int aStartLine, int aEndLine, int bStartLine, int bEndLine) {
		WriteHunkHeader(aStartLine, aEndLine, bStartLine, bEndLine, null);
	}

	/*
	 * Output a hunk header
	 *
	 * @param aStartLine
	 *            within first source
	 * @param aEndLine
	 *            within first source
	 * @param bStartLine
	 *            within second source
	 * @param bEndLine
	 *            within second source
	 * @param funcName
	 *            function name of this hunk
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 6.10.1
	 */
	protected internal virtual void WriteHunkHeader(int aStartLine, int aEndLine, int bStartLine, int bEndLine, string funcName) {
		@out.Write('@');
		@out.Write('@');
		WriteRange('-', aStartLine + 1, aEndLine - aStartLine);
		WriteRange('+', bStartLine + 1, bEndLine - bStartLine);
		@out.Write(' ');
		@out.Write('@');
		@out.Write('@');
		if (funcName != null) {
			@out.Write(' ');
			@out.Write(funcName.GetBytes());
		}
		@out.Write('\n');
	}

	private void WriteRange(char prefix, int begin, int cnt) {
		@out.Write(' ');
		@out.Write(prefix);
		switch (cnt) {
		case 0:
			// If the range is empty, its beginning number must be the
			// line just before the range, or 0 if the range is at the
			// start of the file stream. Here, begin is always 1 based,
			// so an empty file would produce "0,0".
			//
			@out.Write(Constants.EncodeASCII(begin - 1));
			@out.Write(',');
			@out.Write('0');
			break;
		case 1:
			// If the range is exactly one line, produce only the number.
			//
			@out.Write(Constants.EncodeASCII(begin));
			break;
		default:
			@out.Write(Constants.EncodeASCII(begin));
			@out.Write(',');
			@out.Write(Constants.EncodeASCII(cnt));
			break;
		}
	}

	/*
	 * Write a standard patch script line.
	 *
	 * @param prefix
	 *            prefix before the line, typically '-', '+', ' '.
	 * @param text
	 *            the text object to obtain the line from.
	 * @param cur
	 *            line number to output.
	 * @throws java.io.IOException
	 *             the stream threw an exception while writing to it.
	 */
	protected internal virtual void WriteLine(char prefix, RawText text, int cur) {
		@out.Write(prefix);
		text.WriteLine(@out, cur);
		@out.Write('\n');
	}

	/*
	 * Creates a {@link org.eclipse.jgit.patch.FileHeader} representing the
	 * given {@link org.eclipse.jgit.diff.DiffEntry}
	 * <p>
	 * This method does not use the OutputStream associated with this
	 * DiffFormatter instance. It is therefore safe to instantiate this
	 * DiffFormatter instance with a
	 * {@link org.eclipse.jgit.util.io.DisabledOutputStream} if this method is
	 * the only one that will be used.
	 *
	 * @param ent
	 *            the DiffEntry to create the FileHeader for
	 * @return a FileHeader representing the DiffEntry. The FileHeader's buffer
	 *         will contain only the header of the diff output. It will also
	 *         contain one {@link org.eclipse.jgit.patch.HunkHeader}.
	 * @throws java.io.IOException
	 *             the stream threw an exception while writing to it, or one of
	 *             the blobs referenced by the DiffEntry could not be read.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             one of the blobs referenced by the DiffEntry is corrupt.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             one of the blobs referenced by the DiffEntry is missing.
	 */
	public virtual FileHeader ToFileHeader(DiffEntry ent) {
		return CreateFormatResult(ent).header;
	}

	internal class FormatResult {
		internal FileHeader header;

		internal RawText a;

		internal RawText b;
	}

	private DiffFormatter.FormatResult CreateFormatResult(DiffEntry ent) {
		DiffFormatter.FormatResult res = new DiffFormatter.FormatResult();
		ByteArrayOutputStream buf = new ByteArrayOutputStream();
		EditList editList;
		FileHeader.PatchType type;
		FormatHeader(buf, ent);
		if (ent.GetOldId() == null || ent.GetNewId() == null) {
			// Content not changed (e.g. only mode, pure rename)
			editList = new EditList();
			type = FileHeader.PatchType.UNIFIED;
			res.header = new FileHeader(buf.ToByteArray(), editList, type);
			return res;
		}
		AssertHaveReader();
		RawText aRaw = null;
		RawText bRaw = null;
		if (ent.GetOldMode() == FileMode.GITLINK || ent.GetNewMode() == FileMode.GITLINK) {
			aRaw = new RawText(WriteGitLinkText(ent.GetOldId()));
			bRaw = new RawText(WriteGitLinkText(ent.GetNewId()));
		}
		else {
			try {
				aRaw = Open(DiffEntry.Side.OLD, ent);
				bRaw = Open(DiffEntry.Side.NEW, ent);
			}
			catch (BinaryBlobException e) {
				// Do nothing; we check for null below.
				FormatOldNewPaths(buf, ent);
				buf.Write(Constants.EncodeASCII("Binary files differ\n"));
				//$NON-NLS-1$
				editList = new EditList();
				type = FileHeader.PatchType.BINARY;
				res.header = new FileHeader(buf.ToByteArray(), editList, type);
				return res;
			}
		}
		res.a = aRaw;
		res.b = bRaw;
		editList = Diff(res.a, res.b);
		type = FileHeader.PatchType.UNIFIED;
		switch (ent.GetChangeType().Ordinal()) {
		case 3 /* RENAME */:
		case 4 /* COPY */:
			if (!editList.IsEmpty()) {
				FormatOldNewPaths(buf, ent);
			}
			break;
		default:
			FormatOldNewPaths(buf, ent);
			break;
		}
		res.header = new FileHeader(buf.ToByteArray(), editList, type);
		return res;
	}

	private EditList Diff(RawText a, RawText b) {
		return diffAlgorithm.Diff<RawText>(comparator, a, b);
	}

	private void AssertHaveReader() {
		if (reader == null) {
			throw new System.InvalidOperationException(JGitText.Get().readerIsRequired);
		}
	}

	private RawText Open(DiffEntry.Side side, DiffEntry entry) {
		if (entry.GetMode(side) == FileMode.MISSING) {
			return RawText.EMPTY_TEXT;
		}
		if (entry.GetMode(side).GetObjectType() != Constants.OBJ_BLOB) {
			return RawText.EMPTY_TEXT;
		}
		AbbreviatedObjectId id = entry.GetId(side);
		if (!id.IsComplete()) {
			Collection<ObjectId> ids = reader.Resolve(id);
			if (ids.Size() == 1) {
				id = AbbreviatedObjectId.FromObjectId(ids.Iterator().Next());
				switch (side.Ordinal()) {
				case 0 /* OLD */:
					entry.oldId = id;
					break;
				case 1 /* NEW */:
					entry.newId = id;
					break;
				}
			}
			else if (ids.IsEmpty()) {
				throw new MissingObjectException(id, Constants.OBJ_BLOB);
			}
			else {
				throw new AmbiguousObjectException(id, ids);
			}
		}
		ObjectLoader ldr = LfsFactory.GetInstance().ApplySmudgeFilter(repository, source.Open(side, entry), entry.GetDiffAttribute());
		return RawText.Load(ldr, binaryFileThreshold);
	}

	/*
	 * Output the first header line
	 *
	 * @param o
	 *            The stream the formatter will write the first header line to
	 * @param type
	 *            The {@link org.eclipse.jgit.diff.DiffEntry.ChangeType}
	 * @param oldPath
	 *            old path to the file
	 * @param newPath
	 *            new path to the file
	 * @throws java.io.IOException
	 *             the stream threw an exception while writing to it.
	 */
	protected internal virtual void FormatGitDiffFirstHeaderLine(ByteArrayOutputStream o, DiffEntry.ChangeType type, string oldPath, string newPath) {
		o.Write(Constants.EncodeASCII("diff --git "));
		//$NON-NLS-1$
		o.Write(Constants.Encode(QuotePath(oldPrefix + (type == DiffEntry.ChangeType.ADD ? newPath : oldPath))));
		o.Write(' ');
		o.Write(Constants.Encode(QuotePath(newPrefix + (type == DiffEntry.ChangeType.DELETE ? oldPath : newPath))));
		o.Write('\n');
	}

	private void FormatHeader(ByteArrayOutputStream o, DiffEntry ent) {
		DiffEntry.ChangeType type = ent.GetChangeType();
		string oldp = ent.GetOldPath();
		string newp = ent.GetNewPath();
		FileMode oldMode = ent.GetOldMode();
		FileMode newMode = ent.GetNewMode();
		FormatGitDiffFirstHeaderLine(o, type, oldp, newp);
		if ((type == DiffEntry.ChangeType.MODIFY || type == DiffEntry.ChangeType.COPY || type == DiffEntry.ChangeType.RENAME) && !oldMode.Equals(newMode)) {
			o.Write(Constants.EncodeASCII("old mode "));
			//$NON-NLS-1$
			oldMode.CopyTo(o);
			o.Write('\n');
			o.Write(Constants.EncodeASCII("new mode "));
			//$NON-NLS-1$
			newMode.CopyTo(o);
			o.Write('\n');
		}
		switch (type.Ordinal()) {
		case 0 /* ADD */:
			o.Write(Constants.EncodeASCII("new file mode "));
			//$NON-NLS-1$
			newMode.CopyTo(o);
			o.Write('\n');
			break;
		case 2 /* DELETE */:
			o.Write(Constants.EncodeASCII("deleted file mode "));
			//$NON-NLS-1$
			oldMode.CopyTo(o);
			o.Write('\n');
			break;
		case 3 /* RENAME */:
			o.Write(Constants.EncodeASCII("similarity index " + ent.GetScore() + "%"));
			//$NON-NLS-1$ //$NON-NLS-2$
			o.Write('\n');
			o.Write(Constants.Encode("rename from " + QuotePath(oldp)));
			//$NON-NLS-1$
			o.Write('\n');
			o.Write(Constants.Encode("rename to " + QuotePath(newp)));
			//$NON-NLS-1$
			o.Write('\n');
			break;
		case 4 /* COPY */:
			o.Write(Constants.EncodeASCII("similarity index " + ent.GetScore() + "%"));
			//$NON-NLS-1$ //$NON-NLS-2$
			o.Write('\n');
			o.Write(Constants.Encode("copy from " + QuotePath(oldp)));
			//$NON-NLS-1$
			o.Write('\n');
			o.Write(Constants.Encode("copy to " + QuotePath(newp)));
			//$NON-NLS-1$
			o.Write('\n');
			break;
		case 1 /* MODIFY */:
			if (0 < ent.GetScore()) {
				o.Write(Constants.EncodeASCII("dissimilarity index " + (100 - ent.GetScore()) + "%"));
				//$NON-NLS-1$
				o.Write('\n');
			}
			break;
		}
		if (ent.GetOldId() != null && !ent.GetOldId().Equals(ent.GetNewId())) {
			FormatIndexLine(o, ent);
		}
	}

	/*
	 * Format index line
	 *
	 * @param o
	 *            the stream the formatter will write line data to
	 * @param ent
	 *            the DiffEntry to create the FileHeader for
	 * @throws java.io.IOException
	 *             writing to the supplied stream failed.
	 */
	protected internal virtual void FormatIndexLine(OutputStream o, DiffEntry ent) {
		o.Write(Constants.EncodeASCII("index " + Format(ent.GetOldId()) + ".." + Format(ent.GetNewId())));
		if (ent.GetOldMode().Equals(ent.GetNewMode())) {
			o.Write(' ');
			ent.GetNewMode().CopyTo(o);
		}
		o.Write('\n');
	}

	private void FormatOldNewPaths(ByteArrayOutputStream o, DiffEntry ent) {
		if (ent.oldId.Equals(ent.newId)) {
			return;
		}
		string oldp;
		string newp;
		switch (ent.GetChangeType().Ordinal()) {
		case 0 /* ADD */:
			oldp = DiffEntry.DEV_NULL;
			newp = QuotePath(newPrefix + ent.GetNewPath());
			break;
		case 2 /* DELETE */:
			oldp = QuotePath(oldPrefix + ent.GetOldPath());
			newp = DiffEntry.DEV_NULL;
			break;
		default:
			oldp = QuotePath(oldPrefix + ent.GetOldPath());
			newp = QuotePath(newPrefix + ent.GetNewPath());
			break;
		}
		o.Write(Constants.Encode("--- " + oldp + "\n"));
		//$NON-NLS-1$ //$NON-NLS-2$
		o.Write(Constants.Encode("+++ " + newp + "\n"));
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	private int FindCombinedEnd(List<Edit> edits, int i) {
		int end = i + 1;
		while (end < edits.Size() && (CombineA(edits, end) || CombineB(edits, end))) {
			end++;
		}
		return end - 1;
	}

	private bool CombineA(List<Edit> e, int i) {
		return e.Get(i).GetBeginA() - e.Get(i - 1).GetEndA() <= 2 * context;
	}

	private bool CombineB(List<Edit> e, int i) {
		return e.Get(i).GetBeginB() - e.Get(i - 1).GetEndB() <= 2 * context;
	}

	private static bool End(Edit edit, int a, int b) {
		return edit.GetEndA() <= a && edit.GetEndB() <= b;
	}

	private string GetFuncName(RawText text, int startAt, DiffDriver diffDriver) {
		if (diffDriver != null) {
			while (startAt > 0) {
				string line = text.GetString(startAt);
				startAt--;
				if (MatchesAny(diffDriver.GetNegatePatterns(), line)) {
					continue;
				}
				if (MatchesAny(diffDriver.GetMatchPatterns(), line)) {
					string funcName = line.ReplaceAll("^[ \\t]+", "");
					//$NON-NLS-1$//$NON-NLS-2$
					return funcName.SubstringTo(0, JavaMath.Min(funcName.Length, 80)).TrimAscii();
				}
			}
		}
		return null;
	}

	private bool MatchesAny(List<Pattern> patterns, string text) {
		if (patterns != null) {
			foreach (Pattern p in patterns) {
				if (p.Matcher(Strings.Chars(text)).Find()) {
					return true;
				}
			}
		}
		return false;
	}

	private DiffDriver GetDiffDriver(DiffEntry entry) {
		Attribute diffAttr = entry.GetDiffAttribute();
		if (diffAttr == null) {
			return null;
		}
		string diffAttrValue = diffAttr.GetValue();
		if (diffAttrValue == null) {
			return null;
		}
		try {
			return DiffDriver.ValueOf(diffAttrValue);
		}
		catch (System.ArgumentException e) {
			return null;
		}
	}
}
