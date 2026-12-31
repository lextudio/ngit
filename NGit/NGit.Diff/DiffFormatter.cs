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
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using DisabledOutputStream = NGit.Util.Io.DisabledOutputStream;
using EmptyTreeIterator = NGit.Treewalk.EmptyTreeIterator;
using FileHeader = NGit.Patch.FileHeader;
using FileMode = NGit.FileMode;
using FollowFilter = NGit.Revwalk.FollowFilter;
using HunkHeader = NGit.Patch.HunkHeader;
using IProgressMonitor = NGit.IProgressMonitor;
using IndexDiffFilter = NGit.Treewalk.Filter.IndexDiffFilter;
using JGitText = NGit.Internal.JGitText;
using LfsFactory = NGit.Util.LfsFactory;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NotIgnoredFilter = NGit.Treewalk.Filter.NotIgnoredFilter;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using PackConfig = NGit.Storage.Pack.PackConfig;
using QuotedString = NGit.Util.QuotedString;
using Repository = NGit.Repository;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/// <summary>Format a Git style patch script.</summary>
public class DiffFormatter : AutoCloseable {
	[Sharpen.JavaName("DEFAULT_BINARY_FILE_THRESHOLD")] private const int DefaultBinaryFileThreshold = PackConfig.DefaultBigFileThreshold;

	private static readonly byte[] noNewLine = Constants.EncodeASCII("\\ No newline at end of file\n");

	//$NON-NLS-1$
	/// <summary>Magic return content indicating it is empty or no content present.</summary>
	[Sharpen.JavaName("EMPTY")] private static readonly byte[] Empty = new byte[] {  };

	private readonly global::Sharpen.OutputStream @out;

	private ObjectReader reader;

	private bool closeReader;

	private DiffConfig diffCfg;

	private int context = 3;

	private int abbreviationLength = Constants.ObjectIdAbbrevStringLength;

	private DiffAlgorithm diffAlgorithm;

	private RawTextComparator comparator = RawTextComparator.Default;

	private int binaryFileThreshold = DefaultBinaryFileThreshold;

	private string oldPrefix = "a/";

	//$NON-NLS-1$
	private string newPrefix = "b/";

	//$NON-NLS-1$
	private TreeFilter pathFilter = TreeFilter.All;

	private global::NGit.Diff.RenameDetector renameDetector;

	private IProgressMonitor progressMonitor;

	private ContentSource.Pair source;

	private Repository repository;

	private bool? quotePaths;

	/// <summary>Create a new formatter with a default level of context.</summary>
	/// <param name="out">
	/// the stream the formatter will write line data to. This stream
	///            should have buffering arranged by the caller, as many small
	///            writes are performed to it.
	/// </param>
	public DiffFormatter(global::Sharpen.OutputStream @out) {
		this.@out = @out;
	}

	/// <summary>Get output stream</summary>
	/// <value>the stream we are outputting data to</value>
	protected internal virtual global::Sharpen.OutputStream OutputStream => @out;

	/// <summary>
	/// Set the repository the formatter can load object contents from.
	///
	/// Once a repository has been set, the formatter must be released to ensure
	/// the internal ObjectReader is able to release its resources.
	/// </summary>
	/// <param name="repository">source repository holding referenced objects.</param>
	public virtual void SetRepository(Repository repository) {
		this.repository = repository;
		SetReader(repository.NewObjectReader(), repository.GetConfig(), true);
	}

	/// <summary>Set the repository the formatter can load object contents from.</summary>
	/// <param name="reader">
	/// source reader holding referenced objects. Caller is responsible
	///            for closing the reader.
	/// </param>
	/// <param name="cfg">config specifying diff algorithm and rename detection options.</param>
	public virtual void SetReader(ObjectReader reader, Config cfg) {
		SetReader(reader, cfg, false);
	}

	private void SetReader(ObjectReader reader, Config cfg, bool closeReader) {
		Close();
		this.closeReader = closeReader;
		this.reader = reader;
		this.diffCfg = cfg.Get<DiffConfig>(DiffConfig.Key);
		if (quotePaths == null) {
			quotePaths = Boolean.ValueOf(cfg.GetBoolean(ConfigConstants.ConfigCoreSection, ConfigConstants.ConfigKeyQuotePath, true));
		}
		ContentSource cs = ContentSource.Create(reader);
		source = new ContentSource.Pair(cs, cs);
		if (diffCfg.IsNoPrefix) {
			OldPrefix = "";
			//$NON-NLS-1$
			NewPrefix = "";
			//$NON-NLS-1$
		}
		IsDetectRenames = diffCfg.IsRenameDetectionEnabled;
		diffAlgorithm = DiffAlgorithm.GetAlgorithm(cfg.GetEnum<DiffAlgorithm.SupportedAlgorithm>(ConfigConstants.ConfigDiffSection, null, ConfigConstants.ConfigKeyAlgorithm, DiffAlgorithm.SupportedAlgorithm.Histogram));
	}

	/// <summary>Change the number of lines of context to display.</summary>
	/// <param name="lineCount">
	/// number of lines of context to see before the first
	///            modification and after the last modification within a hunk of
	///            the modified file.
	/// </param>
	public virtual void SetContext(int lineCount) {
		if (lineCount < 0) {
			throw new System.ArgumentException(JGitText.Get().contextMustBeNonNegative);
		}
		context = lineCount;
	}

	/// <summary>Change the number of digits to show in an ObjectId.</summary>
	/// <param name="count">number of digits to show in an ObjectId.</param>
	public virtual void SetAbbreviationLength(int count) {
		if (count < 0) {
			throw new System.ArgumentException(JGitText.Get().abbreviationLengthMustBeNonNegative);
		}
		abbreviationLength = count;
	}

	/// <summary>Set the algorithm that constructs difference output.</summary>
	/// <param name="alg">the algorithm to produce text file differences.</param>
	/// <seealso cref="HistogramDiff"/>
	public virtual void SetDiffAlgorithm(DiffAlgorithm alg) {
		diffAlgorithm = alg;
	}

	/// <summary>Set the line equivalence function for text file differences.</summary>
	/// <param name="cmp">
	/// The equivalence function used to determine if two lines of
	///            text are identical. The function can be changed to ignore
	///            various types of whitespace.
	/// </param>
	/// <seealso cref="RawTextComparator.Default"/>
	/// <seealso cref="RawTextComparator.WsIgnoreAll"/>
	/// <seealso cref="RawTextComparator.WsIgnoreChange"/>
	/// <seealso cref="RawTextComparator.WsIgnoreLeading"/>
	/// <seealso cref="RawTextComparator.WsIgnoreTrailing"/>
	public virtual void SetDiffComparator(RawTextComparator cmp) {
		comparator = cmp;
	}

	/// <summary>
	/// Set maximum file size for text files.
	///
	/// Files larger than this size will be treated as though they are binary and
	/// not text. Default is <c>#DEFAULT_BINARY_FILE_THRESHOLD</c> .
	/// </summary>
	/// <param name="threshold">
	/// the limit, in bytes. Files larger than this size will be
	///            assumed to be binary, even if they aren't.
	/// </param>
	public virtual void SetBinaryFileThreshold(int threshold) {
		this.binaryFileThreshold = threshold;
	}

	/// <summary>Get the prefix applied in front of old file paths.</summary>
	/// <value>the prefix</value>
	public virtual string OldPrefix {
		get {
			return this.oldPrefix;
		}
		set {
			oldPrefix = value;
		}
	}

	/// <summary>Get the prefix applied in front of new file paths.</summary>
	/// <value>the prefix</value>
	public virtual string NewPrefix {
		get {
			return this.newPrefix;
		}
		set {
			newPrefix = value;
		}
	}

	/// <summary>Get if rename detection is enabled</summary>
	/// <value>true if rename detection is enabled</value>
	public virtual bool IsDetectRenames {
		get {
			return renameDetector != null;
		}
		set {
			if (value && renameDetector == null) {
				AssertHaveReader();
				renameDetector = new global::NGit.Diff.RenameDetector(reader, diffCfg);
			}
			else if (!value) {
				renameDetector = null;
			}
		}
	}

	/// <summary>Get rename detector</summary>
	/// <value>the rename detector if rename detection is enabled</value>
	public virtual global::NGit.Diff.RenameDetector RenameDetector => renameDetector;

	/// <summary>Set the progress monitor for long running rename detection.</summary>
	/// <param name="pm">progress monitor to receive rename detection status through.</param>
	public virtual void SetProgressMonitor(IProgressMonitor pm) {
		progressMonitor = pm;
	}

	/// <summary>Sets whether or not path names should be quoted.</summary>
	/// <param name="quote">whether to quote path names</param>
	/// <remarks>
	/// By default the setting of git config <c>core.quotePath</c> is active,
	/// but this can be overridden through this method.
	/// </remarks>
	public virtual void SetQuotePaths(bool quote) {
		quotePaths = Boolean.ValueOf(quote);
	}

	/// <summary>Get path filter</summary>
	/// <value>the current path filter</value>
	public virtual TreeFilter PathFilter {
		get {
			return pathFilter;
		}
		set {
			pathFilter = value != null ? value : TreeFilter.All;
		}
	}

	/// <summary>Flush the underlying output stream of this formatter.</summary>
	/// <exception cref="System.IO.IOException">the stream's own flush method threw an exception.</exception>
	public virtual void Flush() {
		@out.Flush();
	}

	/// <summary>Release the internal ObjectReader state.</summary>
	public virtual void Close() {
		if (reader != null && closeReader) {
			reader.Close();
		}
	}

	/// <summary>
	/// Determine the differences between two trees.
	///
	/// No output is created, instead only the file paths that are different are
	/// returned. Callers may choose to format these paths themselves, or convert
	/// them into <see cref="FileHeader"/> instances with a
	/// complete edit list by calling <see cref="DiffFormatter.ToFileHeader"/>.
	/// </summary>
	/// <param name="a">the old (or previous) side or null</param>
	/// <param name="b">the new (or updated) side or null</param>
	/// <returns>the paths that are different.</returns>
	/// <exception cref="System.IO.IOException">trees cannot be read or file contents cannot be read.</exception>
	/// <remarks>
	/// Either side may be null to indicate that the tree has beed added or
	/// removed. The diff will be computed against nothing.
	/// </remarks>
	public virtual List<DiffEntry> Scan(AnyObjectId a, AnyObjectId b) {
		AssertHaveReader();
		using (RevWalk rw = new RevWalk(reader))
		{
			RevTree aTree = a != null ? rw.ParseTree(a) : null;
			RevTree bTree = b != null ? rw.ParseTree(b) : null;
			return Scan(aTree, bTree);
		}
	}

	/// <summary>
	/// Determine the differences between two trees.
	///
	/// No output is created, instead only the file paths that are different are
	/// returned. Callers may choose to format these paths themselves, or convert
	/// them into <see cref="FileHeader"/> instances with a
	/// complete edit list by calling <see cref="DiffFormatter.ToFileHeader"/>.
	/// </summary>
	/// <param name="a">the old (or previous) side or null</param>
	/// <param name="b">the new (or updated) side or null</param>
	/// <returns>the paths that are different.</returns>
	/// <exception cref="System.IO.IOException">trees cannot be read or file contents cannot be read.</exception>
	/// <remarks>
	/// Either side may be null to indicate that the tree has beed added or
	/// removed. The diff will be computed against nothing.
	/// </remarks>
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

	/// <summary>
	/// Determine the differences between two trees.
	///
	/// No output is created, instead only the file paths that are different are
	/// returned. Callers may choose to format these paths themselves, or convert
	/// them into <see cref="FileHeader"/> instances with a
	/// complete edit list by calling <see cref="DiffFormatter.ToFileHeader"/>.
	/// </summary>
	/// <param name="a">the old (or previous) side.</param>
	/// <param name="b">the new (or updated) side.</param>
	/// <returns>the paths that are different.</returns>
	/// <exception cref="System.IO.IOException">trees cannot be read or file contents cannot be read.</exception>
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
		walk.IsRecursive = true;
		TreeFilter filter = GetDiffTreeFilterFor(a, b);
		if (pathFilter is FollowFilter) {
			walk.Filter = AndTreeFilter.Create(global::NGit.Treewalk.Filter.PathFilter.Create(((FollowFilter)pathFilter).Path), filter);
		}
		else {
			walk.Filter = AndTreeFilter.Create(pathFilter, filter);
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
			walk.Filter = filter;
			if (renameDetector == null) {
				IsDetectRenames = true;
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
		TreeFilter filter = TreeFilter.AnyDiff;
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
		string oldPath = ((FollowFilter)pathFilter).Path;
		foreach (DiffEntry ent in files) {
			if (ent.GetChangeType() == DiffEntry.ChangeType.Add && ent.NewPath.Equals(oldPath)) {
				return true;
			}
		}
		return false;
	}

	private List<DiffEntry> UpdateFollowFilter(List<DiffEntry> files) {
		string oldPath = ((FollowFilter)pathFilter).Path;
		foreach (DiffEntry ent in files) {
			if (IsRename(ent) && ent.NewPath.Equals(oldPath)) {
				pathFilter = FollowFilter.Create(ent.OldPath, diffCfg);
				return Collections.SingletonList<DiffEntry>(ent);
			}
		}
		return Collections.EmptyList<DiffEntry>();
	}

	private static bool IsRename(DiffEntry ent) {
		return ent.GetChangeType() == DiffEntry.ChangeType.Rename || ent.GetChangeType() == DiffEntry.ChangeType.Copy;
	}

	/// <summary>
	/// Format the differences between two trees.
	///
	/// The patch is expressed as instructions to modify <c>a</c> to make it
	/// <c>b</c>.
	/// </summary>
	/// <param name="a">the old (or previous) side or null</param>
	/// <param name="b">the new (or updated) side or null</param>
	/// <exception cref="System.IO.IOException">
	/// trees cannot be read, file contents cannot be read, or the
	///             patch cannot be output.
	/// </exception>
	/// <remarks>
	/// Either side may be null to indicate that the tree has beed added or
	/// removed. The diff will be computed against nothing.
	/// </remarks>
	public virtual void Format(AnyObjectId a, AnyObjectId b) {
		Format(Scan(a, b));
	}

	/// <summary>
	/// Format the differences between two trees.
	///
	/// The patch is expressed as instructions to modify <c>a</c> to make it
	/// <c>b</c>.
	/// </summary>
	/// <param name="a">the old (or previous) side or null</param>
	/// <param name="b">the new (or updated) side or null</param>
	/// <exception cref="System.IO.IOException">
	/// trees cannot be read, file contents cannot be read, or the
	///             patch cannot be output.
	/// </exception>
	/// <remarks>
	/// Either side may be null to indicate that the tree has beed added or
	/// removed. The diff will be computed against nothing.
	/// </remarks>
	public virtual void Format(RevTree a, RevTree b) {
		Format(Scan(a, b));
	}

	/// <summary>
	/// Format the differences between two trees.
	///
	/// The patch is expressed as instructions to modify <c>a</c> to make it
	/// <c>b</c>.
	/// </summary>
	/// <param name="a">the old (or previous) side or null</param>
	/// <param name="b">the new (or updated) side or null</param>
	/// <exception cref="System.IO.IOException">
	/// trees cannot be read, file contents cannot be read, or the
	///             patch cannot be output.
	/// </exception>
	/// <remarks>
	/// Either side may be null to indicate that the tree has beed added or
	/// removed. The diff will be computed against nothing.
	/// </remarks>
	public virtual void Format(AbstractTreeIterator a, AbstractTreeIterator b) {
		Format(Scan(a, b));
	}

	/// <summary>
	/// Format a patch script from a list of difference entries. Requires
	/// <see cref="DiffFormatter.Scan"/> to have been
	/// called first.
	/// </summary>
	/// <param name="entries">entries describing the affected files.</param>
	/// <exception cref="System.IO.IOException">
	/// a file's content cannot be read, or the output stream cannot
	///             be written to.
	/// </exception>
	public virtual void Format<T0_>(List<T0_> entries) where T0_ : DiffEntry {
		foreach (DiffEntry ent in entries) {
			Format(ent);
		}
	}

	/// <summary>Format a patch script for one file entry.</summary>
	/// <param name="ent">the entry to be formatted.</param>
	/// <exception cref="System.IO.IOException">
	/// a file's content cannot be read, or the output stream cannot
	///             be written to.
	/// </exception>
	public virtual void Format(DiffEntry ent) {
		DiffFormatter.FormatResult res = CreateFormatResult(ent);
		Format(res.header, res.a, res.b, GetDiffDriver(ent));
	}

	private static byte[] WriteGitLinkText(AbbreviatedObjectId id) {
		if (ObjectId.ZeroId().Equals(id.ToObjectId())) {
			return Empty;
		}
		return Constants.EncodeASCII("Subproject commit " + id.Name() + "\n");
		//$NON-NLS-1$
	}

	private string Format(AbbreviatedObjectId id) {
		if (id.IsComplete && reader != null) {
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
			return QuotedString.GitPath.Quote(path);
		}
		return QuotedString.GitPathMinimal.Quote(path);
	}

	/// <summary>Format a patch script, reusing a previously parsed FileHeader.</summary>
	/// <param name="head">existing file header containing the header lines to copy.</param>
	/// <param name="a">
	/// text source for the pre-image version of the content. This
	///            must match the content of
	///            <see cref="DiffEntry.OldId"/>.
	/// </param>
	/// <param name="b">
	/// text source for the post-image version of the content. This
	///            must match the content of
	///            <see cref="DiffEntry.NewId"/>.
	/// </param>
	/// <param name="diffDriver">the diff driver used to obtain function names in hunk headers</param>
	/// <exception cref="System.IO.IOException">writing to the supplied stream failed.</exception>
	/// <remarks>
	/// This formatter is primarily useful for editing an existing patch script
	/// to increase or reduce the number of lines of context within the script.
	/// All header lines are reused as-is from the supplied FileHeader.
	/// </remarks>
	public virtual void Format(FileHeader head, RawText a, RawText b, DiffDriver diffDriver) {
		// Reuse the existing FileHeader as-is by blindly copying its
		// header lines, but avoiding its hunks. Instead we recreate
		// the hunks from the text instances we have been supplied.
		//
		int start = head.StartOffset;
		int end = head.EndOffset;
		if (!head.Hunks.IsEmpty()) {
			end = head.Hunks.Get(0).StartOffset;
		}
		@out.Write(head.Buffer, start, end - start);
		if (head.GetPatchType() == FileHeader.PatchType.Unified) {
			Format(head.ToEditList(), a, b, diffDriver);
		}
	}

	/// <summary>Format a patch script, reusing a previously parsed FileHeader.</summary>
	/// <param name="head">existing file header containing the header lines to copy.</param>
	/// <param name="a">
	/// text source for the pre-image version of the content. This must match
	/// 		the content of <see cref="DiffEntry.OldId"/>.
	/// </param>
	/// <param name="b">
	/// text source for the post-image version of the content. This must match
	/// 		the content of <see cref="DiffEntry.NewId"/>.
	/// </param>
	/// <exception cref="System.IO.IOException">writing to the supplied stream failed.</exception>
	/// <remarks>
	/// This formatter is primarily useful for editing an existing patch script
	/// to increase or reduce the number of lines of context within the script.
	/// All header lines are reused as-is from the supplied FileHeader.
	/// </remarks>
	public virtual void Format(FileHeader head, RawText a, RawText b) {
		Format(head, a, b, null);
	}

	/// <summary>Formats a list of edits in unified diff format</summary>
	/// <param name="edits">some differences which have been calculated between A and B</param>
	/// <param name="a">the text A which was compared</param>
	/// <param name="b">the text B which was compared</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Format(EditList edits, RawText a, RawText b) {
		Format(edits, a, b, null);
	}

	/// <summary>Formats a list of edits in unified diff format</summary>
	/// <param name="edits">some differences which have been calculated between A and B</param>
	/// <param name="a">the text A which was compared</param>
	/// <param name="b">the text B which was compared</param>
	/// <param name="diffDriver">the diff driver used to obtain function names in hunk headers</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Format(EditList edits, RawText a, RawText b, DiffDriver diffDriver) {
		for (int curIdx = 0; curIdx < edits.Size(); ) {
			Edit curEdit = edits.Get(curIdx);
			int endIdx = FindCombinedEnd(edits, curIdx);
			Edit endEdit = edits.Get(endIdx);
			int aCur = (int)JavaMath.Max(0, (long)curEdit.BeginA - context);
			int bCur = (int)JavaMath.Max(0, (long)curEdit.BeginB - context);
			int aEnd = (int)JavaMath.Min(a.Size(), (long)endEdit.EndA + context);
			int bEnd = (int)JavaMath.Min(b.Size(), (long)endEdit.EndB + context);
			WriteHunkHeader(aCur, aEnd, bCur, bEnd, GetFuncName(a, aCur - 1, diffDriver));
			while (aCur < aEnd || bCur < bEnd) {
				if (aCur < curEdit.BeginA || endIdx + 1 < curIdx) {
					WriteContextLine(a, aCur);
					if (IsEndOfLineMissing(a, aCur)) {
						@out.Write(noNewLine);
					}
					aCur++;
					bCur++;
				}
				else if (aCur < curEdit.EndA) {
					WriteRemovedLine(a, aCur);
					if (IsEndOfLineMissing(a, aCur)) {
						@out.Write(noNewLine);
					}
					aCur++;
				}
				else if (bCur < curEdit.EndB) {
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

	/// <summary>Output a line of context (unmodified line).</summary>
	/// <param name="text">RawText for accessing raw data</param>
	/// <param name="line">the line number within text</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual void WriteContextLine(RawText text, int line) {
		WriteLine(' ', text, line);
	}

	private static bool IsEndOfLineMissing(RawText text, int line) {
		return line + 1 == text.Size() && text.IsMissingNewlineAtEnd;
	}

	/// <summary>Output an added line.</summary>
	/// <param name="text">RawText for accessing raw data</param>
	/// <param name="line">the line number within text</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual void WriteAddedLine(RawText text, int line) {
		WriteLine('+', text, line);
	}

	/// <summary>Output a removed line</summary>
	/// <param name="text">RawText for accessing raw data</param>
	/// <param name="line">the line number within text</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual void WriteRemovedLine(RawText text, int line) {
		WriteLine('-', text, line);
	}

	/// <summary>Output a hunk header</summary>
	/// <param name="aStartLine">within first source</param>
	/// <param name="aEndLine">within first source</param>
	/// <param name="bStartLine">within second source</param>
	/// <param name="bEndLine">within second source</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	protected internal virtual void WriteHunkHeader(int aStartLine, int aEndLine, int bStartLine, int bEndLine) {
		WriteHunkHeader(aStartLine, aEndLine, bStartLine, bEndLine, null);
	}

	/// <summary>Output a hunk header</summary>
	/// <param name="aStartLine">within first source</param>
	/// <param name="aEndLine">within first source</param>
	/// <param name="bStartLine">within second source</param>
	/// <param name="bEndLine">within second source</param>
	/// <param name="funcName">function name of this hunk</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Write a standard patch script line.</summary>
	/// <param name="prefix">prefix before the line, typically '-', '+', ' '.</param>
	/// <param name="text">the text object to obtain the line from.</param>
	/// <param name="cur">line number to output.</param>
	/// <exception cref="System.IO.IOException">the stream threw an exception while writing to it.</exception>
	protected internal virtual void WriteLine(char prefix, RawText text, int cur) {
		@out.Write(prefix);
		text.WriteLine(@out, cur);
		@out.Write('\n');
	}

	/// <summary>
	/// Creates a <see cref="FileHeader"/> representing the
	/// given <see cref="DiffEntry"/>
	/// </summary>
	/// <param name="ent">the DiffEntry to create the FileHeader for</param>
	/// <returns>
	/// a FileHeader representing the DiffEntry. The FileHeader's buffer
	///         will contain only the header of the diff output. It will also
	///         contain one <see cref="HunkHeader"/>.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// the stream threw an exception while writing to it, or one of
	///             the blobs referenced by the DiffEntry could not be read.
	/// </exception>
	/// <exception cref="CorruptObjectException">one of the blobs referenced by the DiffEntry is corrupt.</exception>
	/// <exception cref="MissingObjectException">one of the blobs referenced by the DiffEntry is missing.</exception>
	/// <remarks>
	/// This method does not use the OutputStream associated with this
	/// DiffFormatter instance. It is therefore safe to instantiate this
	/// DiffFormatter instance with a
	/// <see cref="DisabledOutputStream"/> if this method is
	/// the only one that will be used.
	/// </remarks>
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
		if (ent.OldId == null || ent.NewId == null) {
			// Content not changed (e.g. only mode, pure rename)
			editList = new EditList();
			type = FileHeader.PatchType.Unified;
			res.header = new FileHeader(buf.ToByteArray(), editList, type);
			return res;
		}
		AssertHaveReader();
		RawText aRaw = null;
		RawText bRaw = null;
		if (ent.OldMode == FileMode.Gitlink || ent.NewMode == FileMode.Gitlink) {
			aRaw = new RawText(WriteGitLinkText(ent.OldId));
			bRaw = new RawText(WriteGitLinkText(ent.NewId));
		}
		else {
			try {
				aRaw = Open(DiffEntry.Side.Old, ent);
				bRaw = Open(DiffEntry.Side.New, ent);
			}
			catch (BinaryBlobException e) {
				// Do nothing; we check for null below.
				FormatOldNewPaths(buf, ent);
				buf.Write(Constants.EncodeASCII("Binary files differ\n"));
				//$NON-NLS-1$
				editList = new EditList();
				type = FileHeader.PatchType.Binary;
				res.header = new FileHeader(buf.ToByteArray(), editList, type);
				return res;
			}
		}
		res.a = aRaw;
		res.b = bRaw;
		editList = Diff(res.a, res.b);
		type = FileHeader.PatchType.Unified;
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
		if (entry.GetMode(side) == FileMode.Missing) {
			return RawText.EmptyText;
		}
		if (entry.GetMode(side).ObjectType != Constants.ObjBlob) {
			return RawText.EmptyText;
		}
		AbbreviatedObjectId id = entry.GetId(side);
		if (!id.IsComplete) {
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
				throw new MissingObjectException(id, Constants.ObjBlob);
			}
			else {
				throw new AmbiguousObjectException(id, ids);
			}
		}
		ObjectLoader ldr = LfsFactory.GetInstance().ApplySmudgeFilter(repository, source.Open(side, entry), entry.DiffAttribute);
		return RawText.Load(ldr, binaryFileThreshold);
	}

	/// <summary>Output the first header line</summary>
	/// <param name="o">The stream the formatter will write the first header line to</param>
	/// <param name="type">The <see cref="DiffEntry.ChangeType"/></param>
	/// <param name="oldPath">old path to the file</param>
	/// <param name="newPath">new path to the file</param>
	/// <exception cref="System.IO.IOException">the stream threw an exception while writing to it.</exception>
	protected internal virtual void FormatGitDiffFirstHeaderLine(ByteArrayOutputStream o, DiffEntry.ChangeType type, string oldPath, string newPath) {
		o.Write(Constants.EncodeASCII("diff --git "));
		//$NON-NLS-1$
		o.Write(Constants.Encode(QuotePath(oldPrefix + (type == DiffEntry.ChangeType.Add ? newPath : oldPath))));
		o.Write(' ');
		o.Write(Constants.Encode(QuotePath(newPrefix + (type == DiffEntry.ChangeType.Delete ? oldPath : newPath))));
		o.Write('\n');
	}

	private void FormatHeader(ByteArrayOutputStream o, DiffEntry ent) {
		DiffEntry.ChangeType type = ent.GetChangeType();
		string oldp = ent.OldPath;
		string newp = ent.NewPath;
		FileMode oldMode = ent.OldMode;
		FileMode newMode = ent.NewMode;
		FormatGitDiffFirstHeaderLine(o, type, oldp, newp);
		if ((type == DiffEntry.ChangeType.Modify || type == DiffEntry.ChangeType.Copy || type == DiffEntry.ChangeType.Rename) && !oldMode.Equals(newMode)) {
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
			o.Write(Constants.EncodeASCII("similarity index " + ent.Score + "%"));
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
			o.Write(Constants.EncodeASCII("similarity index " + ent.Score + "%"));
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
			if (0 < ent.Score) {
				o.Write(Constants.EncodeASCII("dissimilarity index " + (100 - ent.Score) + "%"));
				//$NON-NLS-1$
				o.Write('\n');
			}
			break;
		}
		if (ent.OldId != null && !ent.OldId.Equals(ent.NewId)) {
			FormatIndexLine(o, ent);
		}
	}

	/// <summary>Format index line</summary>
	/// <param name="o">the stream the formatter will write line data to</param>
	/// <param name="ent">the DiffEntry to create the FileHeader for</param>
	/// <exception cref="System.IO.IOException">writing to the supplied stream failed.</exception>
	protected internal virtual void FormatIndexLine(global::Sharpen.OutputStream o, DiffEntry ent) {
		o.Write(Constants.EncodeASCII("index " + Format(ent.OldId) + ".." + Format(ent.NewId)));
		if (ent.OldMode.Equals(ent.NewMode)) {
			o.Write(' ');
			ent.NewMode.CopyTo(o);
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
			oldp = DiffEntry.DevNull;
			newp = QuotePath(newPrefix + ent.NewPath);
			break;
		case 2 /* DELETE */:
			oldp = QuotePath(oldPrefix + ent.OldPath);
			newp = DiffEntry.DevNull;
			break;
		default:
			oldp = QuotePath(oldPrefix + ent.OldPath);
			newp = QuotePath(newPrefix + ent.NewPath);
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
		return e.Get(i).BeginA - e.Get(i - 1).EndA <= 2 * context;
	}

	private bool CombineB(List<Edit> e, int i) {
		return e.Get(i).BeginB - e.Get(i - 1).EndB <= 2 * context;
	}

	private static bool End(Edit edit, int a, int b) {
		return edit.EndA <= a && edit.EndB <= b;
	}

	private string GetFuncName(RawText text, int startAt, DiffDriver diffDriver) {
		if (diffDriver != null) {
			while (startAt > 0) {
				string line = text.GetString(startAt);
				startAt--;
				if (MatchesAny(diffDriver.NegatePatterns, line)) {
					continue;
				}
				if (MatchesAny(diffDriver.MatchPatterns, line)) {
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
		Attribute diffAttr = entry.DiffAttribute;
		if (diffAttr == null) {
			return null;
		}
		string diffAttrValue = diffAttr.Value;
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
