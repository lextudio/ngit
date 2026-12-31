/*
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com>
 * Copyright (C) 2010, Matthias Sohn <matthias.sohn@sap.com>
 * Copyright (C) 2012, 2026, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using AttributesNode = NGit.Attributes.AttributesNode;
using AttributesRule = NGit.Attributes.AttributesRule;
using ByteBufferInputStream = NGit.Util.Io.ByteBufferInputStream;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using DirCache = NGit.Dircache.DirCache;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FS = NGit.Util.FS;
using FastIgnoreRule = NGit.Ignore.FastIgnoreRule;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using FilterFailedException = NGit.Api.Errors.FilterFailedException;
using IO = NGit.Util.IO;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using Paths = NGit.Util.Paths;
using RawParseUtils = NGit.Util.RawParseUtils;
using RawText = NGit.Diff.RawText;
using SHA1 = NGit.Util.Sha1.SHA1;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/// <summary>
/// Walks a working directory tree as part of a
/// <see cref="TreeWalk"/>.
/// </summary>
/// <seealso cref="FileTreeIterator"/>
/// <remarks>
/// Most applications will want to use the standard implementation of this
/// iterator, <see cref="FileTreeIterator"/>, as that does
/// all IO through the standard <c>java.io</c> package. Plugins for a Java
/// based IDE may however wish to create their own implementations of this class
/// to allow traversal of the IDE's project space, as well as benefit from any
/// caching the IDE may have.
/// </remarks>
public abstract class WorkingTreeIterator : AbstractTreeIterator {
	[Sharpen.JavaName("MAX_EXCEPTION_TEXT_SIZE")] private const int MaxExceptionTextSize = 10 * 1024;

	/// <summary>An empty entry array, suitable for <see cref="WorkingTreeIterator.Init"/>.</summary>
	[Sharpen.JavaName("EOF_ENTRIES")] protected internal static readonly WorkingTreeIterator.Entry[] EofEntries = new WorkingTreeIterator.Entry[] {  };

	/// <summary>Size we perform file IO in if we have to read and hash a file.</summary>
	[Sharpen.JavaName("BUFFER_SIZE")] internal const int BufferSize = 2048;

	/// <summary>
	/// Maximum size of files which may be read fully into memory for performance
	/// reasons.
	/// </summary>
	[Sharpen.JavaName("MAXIMUM_FILE_SIZE_TO_READ_FULLY")] private const long MaximumFileSizeToReadFully = 65536;

	/// <summary>Inherited state of this iterator, describing working tree, etc.</summary>
	private readonly WorkingTreeIterator.IteratorState state;

	/// <summary>The <see cref="WorkingTreeIterator.IdBuffer"/> for the current entry.</summary>
	private byte[] contentId;

	/// <summary>Index within <c>entries</c> that <c>contentId</c> came from.</summary>
	private int contentIdFromPtr;

	/// <summary>List of entries obtained from the subclass.</summary>
	private WorkingTreeIterator.Entry[] entries;

	/// <summary>Total number of entries in <c>entries</c> that are valid.</summary>
	private int entryCnt;

	/// <summary>Current position within <c>entries</c>.</summary>
	private int ptr;

	/// <summary>If there is a .gitignore file present, the parsed rules from it.</summary>
	private global::NGit.Ignore.IgnoreNode ignoreNode;

	/// <summary>
	/// cached clean filter command. Use a Ref in order to distinguish between
	/// the ref not cached yet and the value null
	/// </summary>
	private global::NGit.Util.Holder<string> cleanFilterCommandHolder;

	/// <summary>
	/// cached eol stream type. Use a Ref in order to distinguish between the ref
	/// not cached yet and the value null
	/// </summary>
	private global::NGit.Util.Holder<CoreConfig.EolStreamType> eolStreamTypeHolder;

	/// <summary>Repository that is the root level being iterated over</summary>
	protected internal global::NGit.Repository repository;

	/// <summary>Cached canonical length, initialized from <see cref="WorkingTreeIterator.IdBuffer"/></summary>
	private long canonLen = -1;

	/// <summary>The offset of the content id in <see cref="WorkingTreeIterator.IdBuffer"/></summary>
	private int contentIdOffset;

	/// <summary>A comparator for <c>Instant</c>s.</summary>
	private readonly InstantComparator timestampComparator = new InstantComparator();

	/// <summary>Create a new iterator with no parent.</summary>
	/// <param name="options">working tree options to be used</param>
	protected internal WorkingTreeIterator(WorkingTreeOptions options) {
		state = new WorkingTreeIterator.IteratorState(options);
	}

	/// <summary>Create a new iterator with no parent and a prefix.</summary>
	/// <param name="prefix">
	/// position of this iterator in the repository tree. The value
	///            may be null or the empty string to indicate the prefix is the
	///            root of the repository. A trailing slash ('/') is
	///            automatically appended if the prefix does not end in '/'.
	/// </param>
	/// <param name="options">working tree options to be used</param>
	/// <remarks>
	/// The prefix path supplied is inserted in front of all paths generated by
	/// this iterator. It is intended to be used when an iterator is being
	/// created for a subsection of an overall repository and needs to be
	/// combined with other iterators that are created to run over the entire
	/// repository namespace.
	/// </remarks>
	protected internal WorkingTreeIterator(string prefix, WorkingTreeOptions options) : base(prefix) {
		state = new WorkingTreeIterator.IteratorState(options);
	}

	/// <summary>Create an iterator for a subtree of an existing iterator.</summary>
	/// <param name="p">parent tree iterator.</param>
	protected internal WorkingTreeIterator(WorkingTreeIterator p) : base(p) {
		state = p.state;
		repository = p.repository;
	}

	/// <summary>Initialize this iterator for the root level of a repository.</summary>
	/// <param name="repo">the repository.</param>
	/// <remarks>
	/// This method should only be invoked after calling <see cref="WorkingTreeIterator.Init"/>,
	/// and only for the root iterator.
	/// </remarks>
	protected internal virtual void InitRootIterator(global::NGit.Repository repo) {
		repository = repo;
		WorkingTreeIterator.Entry entry;
		if (ignoreNode is WorkingTreeIterator.PerDirectoryIgnoreNode) {
			entry = ((WorkingTreeIterator.PerDirectoryIgnoreNode)ignoreNode).entry;
		}
		else {
			entry = null;
		}
		ignoreNode = new WorkingTreeIterator.RootIgnoreNode(entry, repo);
	}

	/// <summary>
	/// Define the matching <see cref="global::NGit.Dircache.DirCacheIterator"/>,
	/// to optimize ObjectIds.
	///
	/// Once the DirCacheIterator has been set this iterator must only be
	/// advanced by the TreeWalk that is supplied, as it assumes that itself and
	/// the corresponding DirCacheIterator are positioned on the same file path
	/// whenever <see cref="WorkingTreeIterator.IdBuffer"/> is invoked.
	/// </summary>
	/// <param name="walk">the walk that will be advancing this iterator.</param>
	/// <param name="treeId">
	/// index of the matching
	///            <see cref="global::NGit.Dircache.DirCacheIterator"/>.
	/// </param>
	public virtual void SetDirCacheIterator(TreeWalk walk, int treeId) {
		state.walk = walk;
		state.dirCacheTree = treeId;
	}

	/// <summary>
	/// Retrieves the <see cref="global::NGit.Dircache.DirCacheIterator"/> at the current entry if
	/// <see cref="WorkingTreeIterator.SetDirCacheIterator"/> was called.
	/// </summary>
	/// <value>
	/// the DirCacheIterator, or <c>null</c> if not set or not at the
	///         current entry
	/// </value>
	protected internal virtual global::NGit.Dircache.DirCacheIterator DirCacheIterator {
		get {
			if (state.dirCacheTree >= 0 && state.walk != null) {
				return state.walk.GetTree<global::NGit.Dircache.DirCacheIterator>(state.dirCacheTree, typeof(global::NGit.Dircache.DirCacheIterator));
			}
			return null;
		}
	}

	/// <summary>
	/// Defines whether this <see cref="WorkingTreeIterator"/> walks ignored
	/// directories.
	/// </summary>
	/// <param name="includeIgnored">
	/// <c>false</c> to skip ignored directories, if possible;
	///            <c>true</c> to always include them in the walk
	/// </param>
	public virtual void SetWalkIgnoredDirectories(bool includeIgnored) {
		state.walkIgnored = includeIgnored;
	}

	/// <summary>Tells whether this <see cref="WorkingTreeIterator"/> walks ignored directories.</summary>
	/// <returns><c>true</c> if it does, <c>false</c> otherwise</returns>
	public virtual bool WalksIgnoredDirectories() {
		return state.walkIgnored;
	}

	public override bool HasId() {
		if (contentIdFromPtr == ptr) {
			return true;
		}
		return (mode & FileMode.TypeMask) == FileMode.TypeFile;
	}

	public override byte[] IdBuffer() {
		if (contentIdFromPtr == ptr) {
			return contentId;
		}
		if (state.walk != null) {
			// If there is a matching DirCacheIterator, we can reuse
			// its idBuffer, but only if we appear to be clean against
			// the cached index information for the path.
			global::NGit.Dircache.DirCacheIterator i = state.walk.GetTree<global::NGit.Dircache.DirCacheIterator>(state.dirCacheTree, typeof(global::NGit.Dircache.DirCacheIterator));
			if (i != null) {
				DirCacheEntry ent = i.DirCacheEntry;
				if (ent != null && CompareMetadata(ent) == WorkingTreeIterator.MetadataDiff.Equal && ((ent.FileMode.Bits & FileMode.TypeMask) != FileMode.TypeGitlink)) {
					contentIdOffset = i.IdOffset();
					contentIdFromPtr = ptr;
					return contentId = i.IdBuffer();
				}
				contentIdOffset = 0;
			}
			else {
				contentIdOffset = 0;
			}
		}
		switch (mode & FileMode.TypeMask) {
		case FileMode.TypeSymlink:
		case FileMode.TypeFile:
			contentIdFromPtr = ptr;
			return contentId = IdBufferBlob(entries[ptr]);
		case FileMode.TypeGitlink:
			contentIdFromPtr = ptr;
			return contentId = IdSubmodule(entries[ptr]);
		}
		return AbstractTreeIterator.zeroid;
	}

	public override bool IsWorkTree => true;

	/// <summary>Get submodule id for given entry.</summary>
	/// <param name="e">
	/// a <see cref="WorkingTreeIterator.Entry"/>
	///            object.
	/// </param>
	/// <returns>non-null submodule id</returns>
	protected internal virtual byte[] IdSubmodule(WorkingTreeIterator.Entry e) {
		if (repository == null) {
			return AbstractTreeIterator.zeroid;
		}
		File directory;
		try {
			directory = repository.WorkTree;
		}
		catch (NoWorkTreeException nwte) {
			return AbstractTreeIterator.zeroid;
		}
		return IdSubmodule(directory, e);
	}

	/// <summary>
	/// Get submodule id using the repository at the location of the entry
	/// relative to the directory.
	/// </summary>
	/// <param name="directory">a <c>java.io.File</c> object.</param>
	/// <param name="e">
	/// a <see cref="WorkingTreeIterator.Entry"/>
	///            object.
	/// </param>
	/// <returns>non-null submodule id</returns>
	protected internal virtual byte[] IdSubmodule(File directory, WorkingTreeIterator.Entry e) {
		try {
			using (global::NGit.Repository submoduleRepo = SubmoduleWalk.GetSubmoduleRepository(directory, e.Name, repository != null ? repository.FS : FS.Detected))
			{
				if (submoduleRepo == null) {
					return AbstractTreeIterator.zeroid;
				}
				ObjectId head = submoduleRepo.Resolve(Constants.Head);
				if (head == null) {
					return AbstractTreeIterator.zeroid;
				}
				byte[] id = new byte[Constants.ObjectIdLength];
				head.CopyRawTo(id, 0);
				return id;
			}
		}
		catch (System.IO.IOException exception) {
			return AbstractTreeIterator.zeroid;
		}
	}

	private static readonly byte[] digits = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')) };

	private static readonly byte[] hblob = Constants.EncodedTypeString(Constants.ObjBlob);

	private byte[] IdBufferBlob(WorkingTreeIterator.Entry e) {
		try {
			InputStream @is = e.OpenInputStream();
			if (@is == null) {
				return AbstractTreeIterator.zeroid;
			}
			try {
				state.InitializeReadBuffer();
				long len = e.Length;
				InputStream filteredIs = PossiblyFilteredInputStream(e, @is, len);
				return ComputeHash(filteredIs, canonLen);
			}
			finally {
				SafeClose(@is);
			}
		}
		catch (System.IO.IOException err) {
			// Can't read the file? Don't report the failure either.
			return AbstractTreeIterator.zeroid;
		}
	}

	private long PossiblyFilteredLength(WorkingTreeIterator.Entry e, long len) {
		if (CleanFilterCommand == null && GetEolStreamType(TreeWalk.OperationType.CheckinOp) == CoreConfig.EolStreamType.Direct) {
			return len;
		}
		if (len <= MaximumFileSizeToReadFully) {
			InputStream @is = e.OpenInputStream();
			try {
				ByteBuffer filteredData = IO.ReadWholeStream(FilterClean(@is), (int)len);
				return filteredData.Remaining();
			}
			finally {
				SafeClose(@is);
			}
		}
		if (CleanFilterCommand == null && IsBinary(e)) {
			return len;
		}
		InputStream is_1 = FilterClean(e.OpenInputStream());
		try {
			return ComputeLength(is_1);
		}
		finally {
			SafeClose(is_1);
		}
	}

	private InputStream PossiblyFilteredInputStream(WorkingTreeIterator.Entry e, InputStream @is, long len) {
		if (CleanFilterCommand == null && GetEolStreamType(TreeWalk.OperationType.CheckinOp) == CoreConfig.EolStreamType.Direct) {
			canonLen = len;
			return @is;
		}
		if (len <= MaximumFileSizeToReadFully) {
			ByteBuffer filteredData = IO.ReadWholeStream(FilterClean(@is), (int)len);
			canonLen = filteredData.Remaining();
			return new ByteBufferInputStream(filteredData);
		}
		if (CleanFilterCommand == null && IsBinary(e)) {
			canonLen = len;
			return @is;
		}
		InputStream lenIs = FilterClean(e.OpenInputStream());
		try {
			canonLen = ComputeLength(lenIs);
		}
		finally {
			SafeClose(lenIs);
		}
		return FilterClean(@is);
	}

	private static void SafeClose(InputStream @in) {
		try {
			@in.Close();
		}
		catch (System.IO.IOException err2) {
			// Suppress any error related to closing an input
			// stream. We don't care, we should not have any
			// outstanding data to flush or anything like that.
		}
	}

	private static bool IsBinary(WorkingTreeIterator.Entry entry) {
		InputStream @in = entry.OpenInputStream();
		try {
			return RawText.IsBinary(@in);
		}
		finally {
			SafeClose(@in);
		}
	}

	private InputStream FilterClean(InputStream @in) {
		@in = EolStreamTypeUtil.WrapInputStream(@in, GetEolStreamType(TreeWalk.OperationType.CheckinOp));
		string filterCommand = CleanFilterCommand;
		if (filterCommand != null) {
			if (FilterCommandRegistry.IsRegistered(filterCommand)) {
				TemporaryBuffer.LocalFile buffer = new TemporaryBuffer.LocalFile(null);
				FilterCommand command = FilterCommandRegistry.CreateFilterCommand(filterCommand, repository, @in, buffer);
				while (command.Run() != -1) {
					// loop as long as command.run() tells there is work to do
				}
				return buffer.OpenInputStreamWithAutoDestroy();
			}
			FS fs = repository.FS;
			ProcessBuilder filterProcessBuilder = fs.RunInShell(filterCommand, new string[0]);
			filterProcessBuilder.Directory(repository.WorkTree);
			filterProcessBuilder.Environment().Put(Constants.GitDirKey, repository.Directory.GetAbsolutePath());
			filterProcessBuilder.Environment().Put(Constants.GitCommonDirKey, repository.CommonDirectory.GetAbsolutePath());
			FS.ExecutionResult result;
			try {
				result = fs.Execute(filterProcessBuilder, @in);
			}
			catch (System.IO.IOException e) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, EntryPathString)), new FilterFailedException(e, filterCommand, EntryPathString));
			}
			catch (System.Threading.ThreadInterruptedException e) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, EntryPathString)), new FilterFailedException(e, filterCommand, EntryPathString));
			}
			int rc = result.Rc;
			if (rc != 0) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(rc, filterCommand, EntryPathString, result.Stdout.ToByteArray(MaxExceptionTextSize), result.Stderr.ToString(MaxExceptionTextSize))), new FilterFailedException(rc, filterCommand, EntryPathString, result.Stdout.ToByteArray(MaxExceptionTextSize), result.Stderr.ToString(MaxExceptionTextSize)));
			}
			return result.Stdout.OpenInputStreamWithAutoDestroy();
		}
		return @in;
	}

	/// <summary>Returns the working tree options used by this iterator.</summary>
	/// <value>working tree options</value>
	public virtual WorkingTreeOptions Options => state.options;

	/// <summary>
	/// Retrieves the <see cref="global::NGit.Repository"/> this <see cref="WorkingTreeIterator"/>
	/// operates on.
	/// </summary>
	/// <value>the <see cref="global::NGit.Repository"/></value>
	public virtual global::NGit.Repository Repository => repository;

	public override int IdOffset() {
		return contentIdOffset;
	}

	public override void Reset() {
		if (!First()) {
			ptr = 0;
			if (!Eof()) {
				ParseEntry();
			}
		}
	}

	public override bool First() {
		return ptr == 0;
	}

	public override bool Eof() {
		return ptr == entryCnt;
	}

	public override void Next(int delta) {
		ptr += delta;
		if (!Eof()) {
			ParseEntry();
		}
	}

	public override void Back(int delta) {
		ptr -= delta;
		ParseEntry();
	}

	private void ParseEntry() {
		WorkingTreeIterator.Entry e = entries[ptr];
		mode = e.Mode.Bits;
		int nameLen = e.encodedNameLen;
		EnsurePathCapacity(pathOffset + nameLen, pathOffset);
		JavaSystem.Arraycopy(e.encodedName, 0, path, pathOffset, nameLen);
		pathLen = pathOffset + nameLen;
		canonLen = -1;
		cleanFilterCommandHolder = null;
		eolStreamTypeHolder = null;
	}

	/// <summary>Get the raw byte length of this entry.</summary>
	/// <value>size of this file, in bytes.</value>
	public virtual long EntryLength => Current().Length;

	/// <summary>Get the filtered input length of this entry</summary>
	/// <returns>size of the content, in bytes</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual long GetEntryContentLength() {
		if (canonLen == -1) {
			long rawLen = EntryLength;
			if (rawLen == 0) {
				canonLen = 0;
			}
			else {
				canonLen = PossiblyFilteredLength(Current(), Current().Length);
			}
		}
		return canonLen;
	}

	/// <summary>Get the last modified time of this entry.</summary>
	/// <value>last modified time of this file</value>
	public virtual Instant EntryLastModifiedInstant => Current().LastModifiedInstant;

	/// <summary>Obtain an input stream to read the file content.</summary>
	/// <returns>a stream to read from the file.</returns>
	/// <exception cref="System.IO.IOException">the file could not be opened for reading.</exception>
	/// <remarks>
	/// <para>
	/// Efficient implementations are not required. The caller will usually
	/// obtain the stream only once per entry, if at all.
	/// </para><para>
	/// The input stream should not use buffering if the implementation can avoid
	/// it. The caller will buffer as necessary to perform efficient block IO
	/// operations.
	/// </para><para>
	/// The caller will close the stream once complete.</para>
	/// </remarks>
	public virtual InputStream OpenEntryStream() {
		InputStream rawis = Current().OpenInputStream();
		if (CleanFilterCommand == null && GetEolStreamType(TreeWalk.OperationType.CheckinOp) == CoreConfig.EolStreamType.Direct) {
			return rawis;
		}
		return FilterClean(rawis);
	}

	/// <summary>Determine if the current entry path is ignored by an ignore rule.</summary>
	/// <returns>true if the entry was ignored by an ignore rule file.</returns>
	/// <exception cref="System.IO.IOException">a relevant ignore rule file exists but cannot be read.</exception>
	public virtual bool IsEntryIgnored() {
		return IsEntryIgnored(pathLen);
	}

	/// <summary>Determine if the entry path is ignored by an ignore rule.</summary>
	/// <param name="pLen">the length of the path in the path buffer.</param>
	/// <returns>true if the entry is ignored by an ignore rule.</returns>
	/// <exception cref="System.IO.IOException">a relevant ignore rule file exists but cannot be read.</exception>
	protected internal virtual bool IsEntryIgnored(int pLen) {
		return IsEntryIgnored(pLen, mode);
	}

	/// <summary>Determine if the entry path is ignored by an ignore rule.</summary>
	/// <param name="pLen">the length of the path in the path buffer.</param>
	/// <param name="fileMode">the original iterator file mode</param>
	/// <returns>true if the entry is ignored by an ignore rule.</returns>
	/// <exception cref="System.IO.IOException">a relevant ignore rule file exists but cannot be read.</exception>
	private bool IsEntryIgnored(int pLen, int fileMode) {
		// The ignore code wants path to start with a '/' if possible.
		// If we have the '/' in our path buffer because we are inside
		// a sub-directory include it in the range we convert to string.
		//
		int pOff = 0 < pathOffset ? pathOffset - 1 : pathOffset;
		string pathRel = TreeWalk.PathOf(this.path, pOff, pLen);
		string parentRel = GetParentPath(pathRel);
		// CGit is processing .gitignore files by starting at the root of the
		// repository and then recursing into subdirectories. With this
		// approach, top-level ignored directories will be processed first which
		// allows to skip entire subtrees and further .gitignore-file processing
		// within these subtrees.
		//
		// We will follow the same approach by marking directories as "ignored"
		// here. This allows to have a simplified FastIgnore.checkIgnore()
		// implementation (both in terms of code and computational complexity):
		//
		// Without the "ignored" flag, we would have to apply the ignore-check
		// to a path and all of its parents always(!), to determine whether a
		// path is ignored directly or by one of its parent directories; with
		// the "ignored" flag, we know at this point that the parent directory
		// is definitely not ignored, thus the path can only become ignored if
		// there is a rule matching the path itself.
		if (IsDirectoryIgnored(parentRel)) {
			return true;
		}
		global::NGit.Ignore.IgnoreNode rules = IgnoreNode;
		bool? ignored = rules != null ? rules.CheckIgnored(pathRel, FileMode.Tree.Equals(fileMode)) : null;
		if (ignored != null) {
			return ignored.BooleanValue();
		}
		return parent is WorkingTreeIterator && ((WorkingTreeIterator)parent).IsEntryIgnored(pLen, fileMode);
	}

	private global::NGit.Ignore.IgnoreNode IgnoreNode {
		get {
			if (ignoreNode is WorkingTreeIterator.PerDirectoryIgnoreNode) {
				ignoreNode = ((WorkingTreeIterator.PerDirectoryIgnoreNode)ignoreNode).Load();
			}
			return ignoreNode;
		}
	}

	/// <summary>
	/// Retrieves the <see cref="AttributesNode"/> for the
	/// current entry.
	/// </summary>
	/// <value>
	/// the <see cref="AttributesNode"/> for the
	///         current entry.
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual AttributesNode EntryAttributesNode {
		get {
			if (attributesNode is WorkingTreeIterator.PerDirectoryAttributesNode) {
				attributesNode = ((WorkingTreeIterator.PerDirectoryAttributesNode)attributesNode).Load();
			}
			return attributesNode;
		}
	}

	[Sharpen.JavaName("ENTRY_CMP")] private static readonly Comparator<WorkingTreeIterator.Entry> EntryCmp = new ComparatorLambda<WorkingTreeIterator.Entry>((a, b) => Paths.Compare(a.encodedName, 0, a.encodedNameLen, a.Mode.Bits, b.encodedName, 0, b.encodedNameLen, b.Mode.Bits));

	/// <summary>Constructor helper.</summary>
	/// <param name="list">
	/// files in the subtree of the work tree this iterator operates
	///            on
	/// </param>
	protected internal virtual void Init(WorkingTreeIterator.Entry[] list) {
		// Filter out nulls, . and .. as these are not valid tree entries,
		// also cache the encoded forms of the path names for efficient use
		// later on during sorting and iteration.
		//
		entries = list;
		int i;
		int o;
		CharsetEncoder nameEncoder = state.nameEncoder;
		for (i = 0, o = 0; i < entries.Length; i++) {
			WorkingTreeIterator.Entry e = entries[i];
			if (e == null) {
				continue;
			}
			string name = e.Name;
			if (".".Equals(name) || "..".Equals(name)) {
				continue;
			}
			if (Constants.DotGit.Equals(name)) {
				continue;
			}
			if (Constants.DotGitIgnore.Equals(name) && IsAcceptableFile(e.Mode)) {
				ignoreNode = new WorkingTreeIterator.PerDirectoryIgnoreNode(TreeWalk.PathOf(path, 0, pathOffset) + Constants.DotGitIgnore, e);
			}
			if (Constants.DotGitAttributes.Equals(name) && IsAcceptableFile(e.Mode)) {
				attributesNode = new WorkingTreeIterator.PerDirectoryAttributesNode(e);
			}
			if (i != o) {
				entries[o] = e;
			}
			e.EncodeName(nameEncoder);
			o++;
		}
		entryCnt = o;
		Arrays.Sort<WorkingTreeIterator.Entry>(entries, 0, entryCnt, EntryCmp);
		contentIdFromPtr = -1;
		ptr = 0;
		if (!Eof()) {
			ParseEntry();
		}
		else if (pathLen == 0) {
			pathLen = pathOffset;
		}
	}

	private static bool IsAcceptableFile(FileMode mode) {
		// An executable .gitignore doesn't make much sense but we accepted
		// it before. Keep it for backwards compatibility.
		return FileMode.RegularFile.Equals(mode) || FileMode.ExecutableFile.Equals(mode);
	}

	/// <summary>Obtain the current entry from this iterator.</summary>
	/// <returns>the currently selected entry.</returns>
	protected internal virtual WorkingTreeIterator.Entry Current() {
		return entries[ptr];
	}

	/// <summary>
	/// The result of a metadata-comparison between the current entry and a
	/// <see cref="DirCacheEntry"/>
	/// </summary>
	public class MetadataDiff : Sharpen.Enum {
		/// <summary>
		/// The entries are equal by metaData (mode, length,
		/// modification-timestamp) or the <c>assumeValid</c> attribute of
		/// the index entry is set
		/// </summary>
		[Sharpen.JavaName("EQUAL")] public static readonly MetadataDiff Equal = (MetadataDiff)new MetadataDiff().Init("EQUAL", 0);

		/// <summary>
		/// The entries are not equal by metaData (mode, length) or the
		/// <c>isUpdateNeeded</c> attribute of the index entry is set
		/// </summary>
		[Sharpen.JavaName("DIFFER_BY_METADATA")] public static readonly MetadataDiff DifferByMetadata = (MetadataDiff)new MetadataDiff().Init("DIFFER_BY_METADATA", 1);

		/// <summary>index entry is smudged - can't use that entry for comparison</summary>
		[Sharpen.JavaName("SMUDGED")] public static readonly MetadataDiff Smudged = (MetadataDiff)new MetadataDiff().Init("SMUDGED", 2);

		/// <summary>
		/// The entries are equal by metaData (mode, length) but differ by
		/// modification-timestamp.
		/// </summary>
		[Sharpen.JavaName("DIFFER_BY_TIMESTAMP")] public static readonly MetadataDiff DifferByTimestamp = (MetadataDiff)new MetadataDiff().Init("DIFFER_BY_TIMESTAMP", 3);

		private static readonly MetadataDiff[] values_ = { Equal, DifferByMetadata, Smudged, DifferByTimestamp };

		public static MetadataDiff[] Values() {
			return (MetadataDiff[])values_.Clone();
		}

		public static MetadataDiff ValueOf(string name) {
			return (MetadataDiff)Sharpen.Enum.ValueOf(typeof(MetadataDiff), name);
		}
	}

	/// <summary>Is the file mode of the current entry different than the given raw mode?</summary>
	/// <param name="rawMode">an int.</param>
	/// <returns>true if different, false otherwise</returns>
	public virtual bool IsModeDifferent(int rawMode) {
		// Determine difference in mode-bits of file and index-entry. In the
		// bitwise presentation of modeDiff we'll have a '1' when the two modes
		// differ at this position.
		int modeDiff = EntryRawMode ^ rawMode;
		if (modeDiff == 0) {
			return false;
		}
		// Do not rely on filemode differences in case of symbolic links
		if (Options.SymLinks == CoreConfig.SymLinks.False) {
			if (FileMode.Symlink.Equals(rawMode)) {
				return false;
			}
		}
		// Ignore the executable file bits if WorkingTreeOptions tell me to
		// do so. Ignoring is done by setting the bits representing a
		// EXECUTABLE_FILE to '0' in modeDiff
		if (!state.options.IsFileMode) {
			modeDiff &= ~FileMode.ExecutableFile.Bits;
		}
		return modeDiff != 0;
	}

	/// <summary>
	/// Compare the metadata (mode, length, modification-timestamp) of the
	/// current entry and a <see cref="DirCacheEntry"/>
	/// </summary>
	/// <param name="entry">
	/// the <see cref="DirCacheEntry"/> to compare
	///            with
	/// </param>
	/// <returns>
	/// a
	///         <see cref="WorkingTreeIterator.MetadataDiff"/>
	///         which tells whether and how the entries metadata differ
	/// </returns>
	public virtual WorkingTreeIterator.MetadataDiff CompareMetadata(DirCacheEntry entry) {
		if (entry.IsAssumeValid) {
			return WorkingTreeIterator.MetadataDiff.Equal;
		}
		if (entry.UpdateNeeded) {
			return WorkingTreeIterator.MetadataDiff.DifferByMetadata;
		}
		if (IsModeDifferent(entry.RawMode)) {
			return WorkingTreeIterator.MetadataDiff.DifferByMetadata;
		}
		// Don't check for length or lastmodified on folders
		int type = mode & FileMode.TypeMask;
		if (type == FileMode.TypeTree || type == FileMode.TypeGitlink) {
			return WorkingTreeIterator.MetadataDiff.Equal;
		}
		if (!entry.IsSmudged() && entry.Length != (int)EntryLength) {
			return WorkingTreeIterator.MetadataDiff.DifferByMetadata;
		}
		// Cache and file timestamps may differ in resolution. Therefore don't
		// compare instants directly but use a comparator that compares only
		// up to the lower apparent resolution of either timestamp.
		//
		// If core.checkstat is set to "minimal", compare only the seconds part.
		Instant cacheLastModified = entry.LastModifiedInstant;
		Instant fileLastModified = EntryLastModifiedInstant;
		if (timestampComparator.Compare(cacheLastModified, fileLastModified, Options.CheckStat == CoreConfig.CheckStat.Minimal) != 0) {
			return WorkingTreeIterator.MetadataDiff.DifferByTimestamp;
		}
		if (entry.IsSmudged()) {
			return WorkingTreeIterator.MetadataDiff.Smudged;
		}
		// The file is clean when when comparing timestamps
		return WorkingTreeIterator.MetadataDiff.Equal;
	}

	/// <summary>
	/// Checks whether this entry differs from a given entry from the
	/// <see cref="DirCache"/>.
	///
	/// File status information is used and if status is same we consider the
	/// file identical to the state in the working directory. Native git uses
	/// more stat fields than we have accessible in Java.
	/// </summary>
	/// <param name="entry">the entry from the dircache we want to compare against</param>
	/// <param name="forceContentCheck">
	/// True if the actual file content should be checked if
	///            modification time differs.
	/// </param>
	/// <param name="reader">access to repository objects if necessary. Should not be null.</param>
	/// <returns>true if content is most likely different.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual bool IsModified(DirCacheEntry entry, bool forceContentCheck, ObjectReader reader) {
		if (entry == null) {
			return !FileMode.Missing.Equals(EntryFileMode);
		}
		WorkingTreeIterator.MetadataDiff diff = CompareMetadata(entry);
		switch (diff.Ordinal()) {
		case 3 /* DIFFER_BY_TIMESTAMP */:
			if (forceContentCheck) {
				// But we are told to look at content even though timestamps
				// tell us about modification
				return ContentCheck(entry, reader);
			}
			// We are told to assume a modification if timestamps differs
			return true;
		case 2 /* SMUDGED */:
			// The file is clean by timestamps but the entry was smudged.
			// Lets do a content check
			return ContentCheck(entry, reader);
		case 0 /* EQUAL */:
			if (mode == FileMode.Symlink.Bits) {
				return ContentCheck(entry, reader);
			}
			return false;
		case 1 /* DIFFER_BY_METADATA */:
			if (mode == FileMode.Tree.Bits && entry.FileMode.Equals(FileMode.Gitlink)) {
				byte[] idBuffer = IdBuffer();
				int idOffset = IdOffset();
				if (entry.ObjectId.CompareTo(idBuffer, idOffset) == 0) {
					return true;
				}
				else if (ObjectId.ZeroId().CompareTo(idBuffer, idOffset) == 0) {
					Path p = repository.WorkTree.ToPath().Resolve(entry.PathString);
					return FileUtils.HasFiles(p);
				}
				return false;
			}
			else if (mode == FileMode.Symlink.Bits) {
				return ContentCheck(entry, reader);
			}
			return true;
		default:
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().unexpectedCompareResult, diff.Name()));
		}
	}

	/// <summary>
	/// Get the file mode to use for the current entry when it is to be updated
	/// in the index.
	/// </summary>
	/// <param name="indexIter">
	/// <see cref="global::NGit.Dircache.DirCacheIterator"/> positioned
	///            at the same entry as this iterator or null if no
	///            <see cref="global::NGit.Dircache.DirCacheIterator"/> is
	///            available at this iterator's current entry
	/// </param>
	/// <returns>index file mode</returns>
	public virtual FileMode GetIndexFileMode(global::NGit.Dircache.DirCacheIterator indexIter) {
		FileMode wtMode = EntryFileMode;
		if (indexIter == null) {
			return wtMode;
		}
		FileMode iMode = indexIter.EntryFileMode;
		if (iMode == FileMode.Symlink && Options.SymLinks == CoreConfig.SymLinks.False && (wtMode == FileMode.RegularFile || wtMode == FileMode.ExecutableFile)) {
			return iMode;
		}
		if (Options.IsFileMode && iMode != FileMode.Gitlink && iMode != FileMode.Tree) {
			return wtMode;
		}
		if (!Options.IsFileMode) {
			if (FileMode.RegularFile == wtMode && FileMode.ExecutableFile == iMode) {
				return iMode;
			}
			if (FileMode.ExecutableFile == wtMode && FileMode.RegularFile == iMode) {
				return iMode;
			}
		}
		if (FileMode.Gitlink == iMode && FileMode.Tree == wtMode && !Options.IsDirNoGitLinks) {
			return iMode;
		}
		if (FileMode.Tree == iMode && FileMode.Gitlink == wtMode) {
			return iMode;
		}
		return wtMode;
	}

	/// <summary>
	/// Compares the entries content with the content in the filesystem.
	/// Unsmudges the entry when it is detected that it is clean.
	/// </summary>
	/// <param name="entry">the entry to be checked</param>
	/// <param name="reader">acccess to repository data if necessary</param>
	/// <returns>
	/// <c>true</c> if the content doesn't match,
	///         <c>false</c> if it matches
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private bool ContentCheck(DirCacheEntry entry, ObjectReader reader) {
		if (GetEntryObjectId().Equals(entry.ObjectId)) {
			// Content has not changed
			// We know the entry can't be racily clean because it's still clean.
			// Therefore we unsmudge the entry!
			// If by any chance we now unsmudge although we are still in the
			// same time-slot as the last modification to the index file the
			// next index write operation will smudge again.
			// Caution: we are unsmudging just by setting the length of the
			// in-memory entry object. It's the callers task to detect that we
			// have modified the entry and to persist the modified index.
			entry.Length = (int)EntryLength;
			return false;
		}
		if (mode == FileMode.Symlink.Bits) {
			return !(new File(ReadSymlinkTarget(Current()))).Equals(new File(ReadContentAsNormalizedString(entry, reader)));
		}
		// Content differs: that's a real change
		return true;
	}

	private static string ReadContentAsNormalizedString(DirCacheEntry entry, ObjectReader reader) {
		ObjectLoader open = reader.Open(entry.ObjectId);
		byte[] cachedBytes = open.CachedBytes;
		return FS.Detect().Normalize(RawParseUtils.Decode(cachedBytes));
	}

	/// <summary>
	/// Reads the target of a symlink as a string. This default implementation
	/// fully reads the entry's input stream and converts it to a normalized
	/// string. Subclasses may override to provide more specialized
	/// implementations.
	/// </summary>
	/// <param name="entry">to read</param>
	/// <returns>the entry's content as a normalized string</returns>
	/// <exception cref="System.IO.IOException">if the entry cannot be read or does not denote a symlink</exception>
	protected internal virtual string ReadSymlinkTarget(WorkingTreeIterator.Entry entry) {
		if (!entry.Mode.Equals(FileMode.Symlink)) {
			throw new NotLinkException(entry.Name);
		}
		long length = entry.Length;
		byte[] content = new byte[(int)length];
		using (InputStream @is = entry.OpenInputStream())
		{
			int bytesRead = IO.ReadFully(@is, content, 0);
			return FS.Detect().Normalize(RawParseUtils.Decode(content, 0, bytesRead));
		}
	}

	private static long ComputeLength(InputStream @in) {
		// Since we only care about the length, use skip. The stream
		// may be able to more efficiently wade through its data.
		//
		long length = 0;
		for (; ; ) {
			long n = @in.Skip(1 << 20);
			if (n <= 0) {
				break;
			}
			length += n;
		}
		return length;
	}

	private byte[] ComputeHash(InputStream @in, long length) {
		SHA1 contentDigest = SHA1.NewInstance();
		byte[] contentReadBuffer = state.contentReadBuffer;
		contentDigest.Update(hblob);
		contentDigest.Update(unchecked((byte)(' ')));
		long sz = length;
		if (sz == 0) {
			contentDigest.Update(unchecked((byte)('0')));
		}
		else {
			int bufn = contentReadBuffer.Length;
			int p = bufn;
			do {
				contentReadBuffer[--p] = digits[(int)(sz % 10)];
				sz /= 10;
			} while (sz > 0);
			contentDigest.Update(contentReadBuffer, p, bufn - p);
		}
		contentDigest.Update(unchecked((byte)(0)));
		for (; ; ) {
			int r = @in.Read(contentReadBuffer);
			if (r <= 0) {
				break;
			}
			contentDigest.Update(contentReadBuffer, 0, r);
			sz += r;
		}
		if (sz != length) {
			return AbstractTreeIterator.zeroid;
		}
		return contentDigest.Digest();
	}

	/// <summary>A single entry within a working directory tree.</summary>
	public abstract class Entry {
		internal byte[] encodedName;

		internal int encodedNameLen;

		internal virtual void EncodeName(CharsetEncoder enc) {
			ByteBuffer b;
			try {
				b = enc.Encode(CharBuffer.Wrap(Strings.Chars(Name)));
			}
			catch (CharacterCodingException e) {
				// This should so never happen.
				throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().unencodeableFile, Name), e);
			}
			encodedNameLen = b.Limit();
			if (b.HasArray() && b.ArrayOffset() == 0) {
				encodedName = b.Array();
			}
			else {
				b.Get(encodedName = new byte[encodedNameLen]);
			}
		}

		public override string ToString() {
			return Mode.ToString() + " " + Name;
			//$NON-NLS-1$
		}

		/// <summary>Get the type of this entry.</summary>
		/// <value>a file mode constant from <see cref="FileMode"/>.</value>
		/// <remarks>
		/// <para>
		/// Note: Efficient implementation required.
		/// </para><para>
		/// The implementation of this method must be efficient. If a subclass
		/// needs to compute the value they should cache the reference within an
		/// instance member instead.</para>
		/// </remarks>
		public abstract FileMode Mode { get; }

		/// <summary>Get the byte length of this entry.</summary>
		/// <value>size of this file, in bytes.</value>
		/// <remarks>
		/// <para>
		/// Note: Efficient implementation required.
		/// </para><para>
		/// The implementation of this method must be efficient. If a subclass
		/// needs to compute the value they should cache the reference within an
		/// instance member instead.</para>
		/// </remarks>
		public abstract long Length { get; }

		/// <summary>Get the last modified time of this entry.</summary>
		/// <value>time of the last change.</value>
		/// <remarks>
		/// <para>
		/// Note: Efficient implementation required.
		/// </para><para>
		/// The implementation of this method must be efficient. If a subclass
		/// needs to compute the value they should cache the reference within an
		/// instance member instead.</para>
		/// </remarks>
		public abstract Instant LastModifiedInstant { get; }

		/// <summary>Get the name of this entry within its directory.</summary>
		/// <value>name of the entry.</value>
		/// <remarks>
		/// Efficient implementations are not required. The caller will obtain
		/// the name only once and cache it once obtained.
		/// </remarks>
		public abstract string Name { get; }

		/// <summary>Obtain an input stream to read the file content.</summary>
		/// <returns>a stream to read from the file.</returns>
		/// <exception cref="System.IO.IOException">the file could not be opened for reading.</exception>
		/// <remarks>
		/// <para>
		/// Efficient implementations are not required. The caller will usually
		/// obtain the stream only once per entry, if at all.
		/// </para><para>
		/// The input stream should not use buffering if the implementation can
		/// avoid it. The caller will buffer as necessary to perform efficient
		/// block IO operations.
		/// </para><para>
		/// The caller will close the stream once complete.</para>
		/// </remarks>
		public abstract InputStream OpenInputStream();
	}

	/// <summary>Magic type indicating we know rules exist, but they aren't loaded.</summary>
	internal class PerDirectoryIgnoreNode : global::NGit.Ignore.IgnoreNode {
		protected internal readonly WorkingTreeIterator.Entry entry;

		internal readonly string name;

		internal PerDirectoryIgnoreNode(string name, WorkingTreeIterator.Entry entry) : base(Collections.EmptyList<FastIgnoreRule>()) {
			this.name = name;
			this.entry = entry;
		}

		internal virtual global::NGit.Ignore.IgnoreNode Load() {
			return Load(null);
		}

		internal virtual global::NGit.Ignore.IgnoreNode Load(global::NGit.Ignore.IgnoreNode parent) {
			WorkingTreeIterator.IgnoreNodeWithParent r = new WorkingTreeIterator.IgnoreNodeWithParent(parent);
			using (InputStream @in = entry.OpenInputStream())
			{
				r.Parse(name, @in);
			}
			return r.Rules.IsEmpty() && parent == null ? null : r;
		}
	}

	/// <summary>Magic type indicating there may be rules for the top level.</summary>
	internal class RootIgnoreNode : WorkingTreeIterator.PerDirectoryIgnoreNode {
		internal readonly global::NGit.Repository repository;

		internal RootIgnoreNode(WorkingTreeIterator.Entry entry, global::NGit.Repository repository) : base(entry != null ? entry.Name : null, entry) {
			this.repository = repository;
		}

		internal override global::NGit.Ignore.IgnoreNode Load(global::NGit.Ignore.IgnoreNode parent) {
			global::NGit.Ignore.IgnoreNode coreExclude = new WorkingTreeIterator.IgnoreNodeWithParent(parent);
			FS fs = repository.FS;
			Path path = repository.GetConfig().GetPath(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyExcludesfile, fs, repository.WorkTree, null);
			if (path != null) {
				if (Files.Exists(path)) {
					LoadRulesFromFile(coreExclude, path.ToFile());
				}
			}
			else {
				LoadRulesFromDefaultFile(coreExclude, fs);
			}
			if (coreExclude.Rules.IsEmpty()) {
				coreExclude = parent;
			}
			global::NGit.Ignore.IgnoreNode infoExclude = new WorkingTreeIterator.IgnoreNodeWithParent(coreExclude);
			File exclude = fs.Resolve(repository.CommonDirectory, Constants.InfoExclude);
			if (fs.Exists(exclude)) {
				LoadRulesFromFile(infoExclude, exclude);
			}
			if (infoExclude.Rules.IsEmpty()) {
				infoExclude = null;
			}
			global::NGit.Ignore.IgnoreNode parentNode = infoExclude != null ? infoExclude : coreExclude;
			global::NGit.Ignore.IgnoreNode r;
			if (entry != null) {
				r = base.Load(parentNode);
				if (r == null) {
					return null;
				}
			}
			else {
				return parentNode;
			}
			return r.Rules.IsEmpty() ? parentNode : r;
		}

		internal static void LoadRulesFromFile(global::NGit.Ignore.IgnoreNode r, File exclude) {
			using (FileInputStream @in = new FileInputStream(exclude))
			{
				r.Parse(exclude.GetAbsolutePath(), @in);
			}
		}

		internal static void LoadRulesFromDefaultFile(global::NGit.Ignore.IgnoreNode r, FS fileSystem) {
			Path cfg = SystemReader.GetInstance().GetXdgConfigDirectory(fileSystem);
			if (cfg != null) {
				Path cfgPath = cfg.Resolve("git").Resolve("ignore");
				//$NON-NLS-1$ //$NON-NLS-2$
				if (Files.Exists(cfgPath)) {
					LoadRulesFromFile(r, cfgPath.ToFile());
				}
			}
		}
	}

	internal class IgnoreNodeWithParent : global::NGit.Ignore.IgnoreNode {
		internal readonly global::NGit.Ignore.IgnoreNode parent;

		internal IgnoreNodeWithParent(global::NGit.Ignore.IgnoreNode parent) {
			this.parent = parent;
		}

		public override bool? CheckIgnored(string path, bool isDirectory) {
			bool? result = base.CheckIgnored(path, isDirectory);
			if (result == null && parent != null) {
				return parent.CheckIgnored(path, isDirectory);
			}
			return result;
		}
	}

	/// <summary>Magic type indicating we know rules exist, but they aren't loaded.</summary>
	internal class PerDirectoryAttributesNode : AttributesNode {
		internal readonly WorkingTreeIterator.Entry entry;

		internal PerDirectoryAttributesNode(WorkingTreeIterator.Entry entry) : base(Collections.EmptyList<AttributesRule>()) {
			this.entry = entry;
		}

		internal virtual AttributesNode Load() {
			AttributesNode r = new AttributesNode();
			using (InputStream @in = entry.OpenInputStream())
			{
				r.Parse(@in);
			}
			return r.Rules.IsEmpty() ? null : r;
		}
	}

	internal sealed class IteratorState {
		/// <summary>Options used to process the working tree.</summary>
		internal readonly WorkingTreeOptions options;

		/// <summary>File name character encoder.</summary>
		internal readonly CharsetEncoder nameEncoder;

		/// <summary>Buffer used to perform <c>contentId</c> computations.</summary>
		internal byte[] contentReadBuffer;

		/// <summary>TreeWalk with a (supposedly) matching DirCacheIterator.</summary>
		internal TreeWalk walk;

		/// <summary>Position of the matching <see cref="global::NGit.Dircache.DirCacheIterator"/>.</summary>
		internal int dirCacheTree = -1;

		/// <summary>Whether the iterator shall walk ignored directories.</summary>
		internal bool walkIgnored = false;

		internal readonly Map<string, bool?> directoryToIgnored = new HashMap<string, bool?>();

		internal IteratorState(WorkingTreeOptions options) {
			this.options = options;
			this.nameEncoder = StandardCharsets.UTF_8.NewEncoder();
		}

		internal void InitializeReadBuffer() {
			if (contentReadBuffer == null) {
				contentReadBuffer = new byte[BufferSize];
			}
		}
	}

	/// <summary>Get the clean filter command for the current entry.</summary>
	/// <value>
	/// the clean filter command for the current entry or
	///         <c>null</c> if no such command is defined
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string CleanFilterCommand {
		get {
			if (cleanFilterCommandHolder == null) {
				string cmd = null;
				if (state.walk != null) {
					cmd = state.walk.GetFilterCommand(Constants.AttrFilterTypeClean);
				}
				cleanFilterCommandHolder = new global::NGit.Util.Holder<string>(cmd);
			}
			return cleanFilterCommandHolder.Get();
		}
	}

	/// <summary>Get the eol stream type for the current entry.</summary>
	/// <returns>
	/// the eol stream type for the current entry or <c>null</c> if
	///         it cannot be determined. When state or state.walk is null or the
	///         <see cref="TreeWalk"/> is not based on a
	///         <see cref="global::NGit.Repository"/> then null is returned.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual CoreConfig.EolStreamType GetEolStreamType() {
		return GetEolStreamType(null);
	}

	/// <param name="opType">The operationtype (checkin/checkout) which should be used</param>
	/// <returns>
	/// the eol stream type for the current entry or <c>null</c> if
	///         it cannot be determined. When state or state.walk is null or the
	///         <see cref="TreeWalk"/> is not based on a <see cref="global::NGit.Repository"/> then null
	///         is returned.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private CoreConfig.EolStreamType GetEolStreamType(TreeWalk.OperationType opType) {
		if (eolStreamTypeHolder == null) {
			CoreConfig.EolStreamType type = null;
			if (state.walk != null) {
				type = state.walk.GetEolStreamType(opType);
				TreeWalk.OperationType operationType = opType != null ? opType : state.walk.GetOperationType();
				if (TreeWalk.OperationType.CheckinOp.Equals(operationType) && CoreConfig.EolStreamType.AutoLf.Equals(type) && HasCrLfInIndex(DirCacheIterator)) {
					// If text=auto (or core.autocrlf=true) and the file has
					// already been committed with CR/LF, then don't convert.
					type = CoreConfig.EolStreamType.Direct;
				}
			}
			else {
				switch (Options.AutoCRLF.Ordinal()) {
				case 0 /* FALSE */:
					type = CoreConfig.EolStreamType.Direct;
					break;
				case 1 /* TRUE */:
				case 2 /* INPUT */:
					type = CoreConfig.EolStreamType.AutoLf;
					break;
				}
			}
			eolStreamTypeHolder = new global::NGit.Util.Holder<CoreConfig.EolStreamType>(type);
		}
		return eolStreamTypeHolder.Get();
	}

	/// <summary>
	/// Determines whether the file was committed un-normalized. If the iterator
	/// points to a conflict entry, checks the "ours" version.
	/// </summary>
	/// <param name="dirCache">
	/// iterator pointing to the current entry for the file in the
	///            index
	/// </param>
	/// <returns>
	/// <c>true</c> if the file in the index is not binary and has CR/LF
	///         line endings, <c>false</c> otherwise
	/// </returns>
	private bool HasCrLfInIndex(global::NGit.Dircache.DirCacheIterator dirCache) {
		if (dirCache == null) {
			return false;
		}
		// Read blob from index and check for CR/LF-delimited text.
		DirCacheEntry entry = dirCache.DirCacheEntry;
		if ((entry.RawMode & FileMode.TypeMask) == FileMode.TypeFile) {
			ObjectId blobId = entry.ObjectId;
			if (entry.Stage > 0 && entry.Stage != DirCacheEntry.Stage2) {
				blobId = null;
				// Merge conflict: check ours (stage 2)
				byte[] name = entry.RawPath;
				int i = 0;
				while (!dirCache.Eof()) {
					dirCache.Next(1);
					i++;
					entry = dirCache.DirCacheEntry;
					if (entry == null || !Arrays.Equals(name, entry.RawPath)) {
						break;
					}
					if (entry.Stage == DirCacheEntry.Stage2) {
						if ((entry.RawMode & FileMode.TypeMask) == FileMode.TypeFile) {
							blobId = entry.ObjectId;
						}
						break;
					}
				}
				dirCache.Back(i);
			}
			if (blobId != null) {
				try {
					using (ObjectReader reader = repository.NewObjectReader())
					{
						ObjectLoader loader = reader.Open(blobId, Constants.ObjBlob);
						try {
							byte[] raw = loader.CachedBytes;
							return RawText.IsCrLfText(raw, raw.Length, true);
						}
						catch (LargeObjectException e) {
							using (InputStream @in = loader.OpenStream())
							{
								return RawText.IsCrLfText(@in);
							}
						}
					}
				}
				catch (System.IO.IOException e) {
					// Ignore and return false below
				}
			}
		}
		return false;
	}

	private bool IsDirectoryIgnored(string pathRel) {
		int pOff = 0 < pathOffset ? pathOffset - 1 : pathOffset;
		string @base = TreeWalk.PathOf(this.path, 0, pOff);
		string pathAbs = ConcatPath(@base, pathRel);
		return IsDirectoryIgnored(pathRel, pathAbs);
	}

	private bool IsDirectoryIgnored(string pathRel, string pathAbs) {
		System.Diagnostics.Debug.Assert(pathRel.Length == 0 || (pathRel[0] != '/' && pathRel[pathRel.Length - 1] != '/'));
		System.Diagnostics.Debug.Assert(pathAbs.Length == 0 || (pathAbs[0] != '/' && pathAbs[pathAbs.Length - 1] != '/'));
		System.Diagnostics.Debug.Assert(pathAbs.EndsWithOrdinal(pathRel));
		bool? ignored = state.directoryToIgnored.Get(pathAbs);
		if (ignored != null) {
			return ignored.BooleanValue();
		}
		string parentRel = GetParentPath(pathRel);
		if (parentRel != null && IsDirectoryIgnored(parentRel)) {
			state.directoryToIgnored.Put(pathAbs, Boolean.TRUE);
			return true;
		}
		global::NGit.Ignore.IgnoreNode node = IgnoreNode;
		for (string p = pathRel; node != null && !"".Equals(p); p = GetParentPath(p)) {
			//$NON-NLS-1$
			ignored = node.CheckIgnored(p, true);
			if (ignored != null) {
				state.directoryToIgnored.Put(pathAbs, ignored);
				return ignored.BooleanValue();
			}
		}
		if (!(this.parent is WorkingTreeIterator)) {
			state.directoryToIgnored.Put(pathAbs, Boolean.FALSE);
			return false;
		}
		WorkingTreeIterator wtParent = (WorkingTreeIterator)this.parent;
		string parentRelPath = ConcatPath(TreeWalk.PathOf(this.path, wtParent.pathOffset, pathOffset - 1), pathRel);
		System.Diagnostics.Debug.Assert(ConcatPath(TreeWalk.PathOf(wtParent.path, 0, JavaMath.Max(0, wtParent.pathOffset - 1)), parentRelPath).Equals(pathAbs));
		return wtParent.IsDirectoryIgnored(parentRelPath, pathAbs);
	}

	private static string GetParentPath(string path) {
		int slashIndex = path.LastIndexOfOrdinal('/', path.Length - 2);
		if (slashIndex > 0) {
			return path.SubstringTo(path[0] == '/' ? 1 : 0, slashIndex);
		}
		return path.Length > 0 ? "" : null;
		//$NON-NLS-1$
	}

	private static string ConcatPath(string p1, string p2) {
		return p1 + (p1.Length > 0 && p2.Length > 0 ? "/" : "") + p2;
		//$NON-NLS-1$ //$NON-NLS-2$
	}
}
