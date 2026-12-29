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
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FS = NGit.Util.FS;
using FastIgnoreRule = NGit.Ignore.FastIgnoreRule;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using FilterCommand = NGit.Attributes.FilterCommand;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using FilterFailedException = NGit.Api.Errors.FilterFailedException;
using IO = NGit.Util.IO;
using IgnoreNode = NGit.Ignore.IgnoreNode;
using JGitText = NGit.Internal.JGitText;
using LargeObjectException = NGit.Errors.LargeObjectException;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectReader = NGit.ObjectReader;
using Paths = NGit.Util.Paths;
using RawParseUtils = NGit.Util.RawParseUtils;
using RawText = NGit.Diff.RawText;
using Repository = NGit.Repository;
using SHA1 = NGit.Util.Sha1.SHA1;
using SubmoduleWalk = NGit.Submodule.SubmoduleWalk;
using SystemReader = NGit.Util.SystemReader;
using TemporaryBuffer = NGit.Util.TemporaryBuffer;

/*
 * Walks a working directory tree as part of a
 * {@link org.eclipse.jgit.treewalk.TreeWalk}.
 * <p>
 * Most applications will want to use the standard implementation of this
 * iterator, {@link org.eclipse.jgit.treewalk.FileTreeIterator}, as that does
 * all IO through the standard <code>java.io</code> package. Plugins for a Java
 * based IDE may however wish to create their own implementations of this class
 * to allow traversal of the IDE's project space, as well as benefit from any
 * caching the IDE may have.
 *
 * @see FileTreeIterator
 */
public abstract class WorkingTreeIterator : AbstractTreeIterator {
	private const int MAX_EXCEPTION_TEXT_SIZE = 10 * 1024;

	/* An empty entry array, suitable for {@link #init(Entry[])}. */
	protected internal static readonly WorkingTreeIterator.Entry[] EOF_ENTRIES = new WorkingTreeIterator.Entry[] {  };

	/* Size we perform file IO in if we have to read and hash a file. */
	internal const int BUFFER_SIZE = 2048;

	/*
	 * Maximum size of files which may be read fully into memory for performance
	 * reasons.
	 */
	private const long MAXIMUM_FILE_SIZE_TO_READ_FULLY = 65536;

	/* Inherited state of this iterator, describing working tree, etc. */
	private readonly WorkingTreeIterator.IteratorState state;

	/* The {@link #idBuffer()} for the current entry. */
	private byte[] contentId;

	/* Index within {@link #entries} that {@link #contentId} came from. */
	private int contentIdFromPtr;

	/* List of entries obtained from the subclass. */
	private WorkingTreeIterator.Entry[] entries;

	/* Total number of entries in {@link #entries} that are valid. */
	private int entryCnt;

	/* Current position within {@link #entries}. */
	private int ptr;

	/* If there is a .gitignore file present, the parsed rules from it. */
	private IgnoreNode ignoreNode;

	/*
	 * cached clean filter command. Use a Ref in order to distinguish between
	 * the ref not cached yet and the value null
	 */
	private global::NGit.Util.Holder<string> cleanFilterCommandHolder;

	/*
	 * cached eol stream type. Use a Ref in order to distinguish between the ref
	 * not cached yet and the value null
	 */
	private global::NGit.Util.Holder<CoreConfig.EolStreamType> eolStreamTypeHolder;

	/* Repository that is the root level being iterated over */
	protected internal Repository repository;

	/* Cached canonical length, initialized from {@link #idBuffer()} */
	private long canonLen = -1;

	/* The offset of the content id in {@link #idBuffer()} */
	private int contentIdOffset;

	/* A comparator for {@link Instant}s. */
	private readonly InstantComparator timestampComparator = new InstantComparator();

	/*
	 * Create a new iterator with no parent.
	 *
	 * @param options
	 *            working tree options to be used
	 */
	protected internal WorkingTreeIterator(WorkingTreeOptions options) {
		state = new WorkingTreeIterator.IteratorState(options);
	}

	/*
	 * Create a new iterator with no parent and a prefix.
	 * <p>
	 * The prefix path supplied is inserted in front of all paths generated by
	 * this iterator. It is intended to be used when an iterator is being
	 * created for a subsection of an overall repository and needs to be
	 * combined with other iterators that are created to run over the entire
	 * repository namespace.
	 *
	 * @param prefix
	 *            position of this iterator in the repository tree. The value
	 *            may be null or the empty string to indicate the prefix is the
	 *            root of the repository. A trailing slash ('/') is
	 *            automatically appended if the prefix does not end in '/'.
	 * @param options
	 *            working tree options to be used
	 */
	protected internal WorkingTreeIterator(string prefix, WorkingTreeOptions options) : base(prefix) {
		state = new WorkingTreeIterator.IteratorState(options);
	}

	/*
	 * Create an iterator for a subtree of an existing iterator.
	 *
	 * @param p
	 *            parent tree iterator.
	 */
	protected internal WorkingTreeIterator(WorkingTreeIterator p) : base(p) {
		state = p.state;
		repository = p.repository;
	}

	/*
	 * Initialize this iterator for the root level of a repository.
	 * <p>
	 * This method should only be invoked after calling {@link #init(Entry[])},
	 * and only for the root iterator.
	 *
	 * @param repo
	 *            the repository.
	 */
	protected internal virtual void InitRootIterator(Repository repo) {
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

	/*
	 * Define the matching {@link org.eclipse.jgit.dircache.DirCacheIterator},
	 * to optimize ObjectIds.
	 *
	 * Once the DirCacheIterator has been set this iterator must only be
	 * advanced by the TreeWalk that is supplied, as it assumes that itself and
	 * the corresponding DirCacheIterator are positioned on the same file path
	 * whenever {@link #idBuffer()} is invoked.
	 *
	 * @param walk
	 *            the walk that will be advancing this iterator.
	 * @param treeId
	 *            index of the matching
	 *            {@link org.eclipse.jgit.dircache.DirCacheIterator}.
	 */
	public virtual void SetDirCacheIterator(TreeWalk walk, int treeId) {
		state.walk = walk;
		state.dirCacheTree = treeId;
	}

	/*
	 * Retrieves the {@link DirCacheIterator} at the current entry if
	 * {@link #setDirCacheIterator(TreeWalk, int)} was called.
	 *
	 * @return the DirCacheIterator, or {@code null} if not set or not at the
	 *         current entry
	 * @since 5.0
	 */
	protected internal virtual DirCacheIterator GetDirCacheIterator() {
		if (state.dirCacheTree >= 0 && state.walk != null) {
			return state.walk.GetTree<DirCacheIterator>(state.dirCacheTree, typeof(DirCacheIterator));
		}
		return null;
	}

	/*
	 * Defines whether this {@link WorkingTreeIterator} walks ignored
	 * directories.
	 *
	 * @param includeIgnored
	 *            {@code false} to skip ignored directories, if possible;
	 *            {@code true} to always include them in the walk
	 * @since 5.0
	 */
	public virtual void SetWalkIgnoredDirectories(bool includeIgnored) {
		state.walkIgnored = includeIgnored;
	}

	/*
	 * Tells whether this {@link WorkingTreeIterator} walks ignored directories.
	 *
	 * @return {@code true} if it does, {@code false} otherwise
	 * @since 5.0
	 */
	public virtual bool WalksIgnoredDirectories() {
		return state.walkIgnored;
	}

	public override bool HasId() {
		if (contentIdFromPtr == ptr) {
			return true;
		}
		return (mode & FileMode.TYPE_MASK) == FileMode.TYPE_FILE;
	}

	public override byte[] IdBuffer() {
		if (contentIdFromPtr == ptr) {
			return contentId;
		}
		if (state.walk != null) {
			// If there is a matching DirCacheIterator, we can reuse
			// its idBuffer, but only if we appear to be clean against
			// the cached index information for the path.
			DirCacheIterator i = state.walk.GetTree<DirCacheIterator>(state.dirCacheTree, typeof(DirCacheIterator));
			if (i != null) {
				DirCacheEntry ent = i.GetDirCacheEntry();
				if (ent != null && CompareMetadata(ent) == WorkingTreeIterator.MetadataDiff.EQUAL && ((ent.GetFileMode().GetBits() & FileMode.TYPE_MASK) != FileMode.TYPE_GITLINK)) {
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
		switch (mode & FileMode.TYPE_MASK) {
		case FileMode.TYPE_SYMLINK:
		case FileMode.TYPE_FILE:
			contentIdFromPtr = ptr;
			return contentId = IdBufferBlob(entries[ptr]);
		case FileMode.TYPE_GITLINK:
			contentIdFromPtr = ptr;
			return contentId = IdSubmodule(entries[ptr]);
		}
		return AbstractTreeIterator.zeroid;
	}

	public override bool IsWorkTree() {
		return true;
	}

	/*
	 * Get submodule id for given entry.
	 *
	 * @param e
	 *            a {@link org.eclipse.jgit.treewalk.WorkingTreeIterator.Entry}
	 *            object.
	 * @return non-null submodule id
	 */
	protected internal virtual byte[] IdSubmodule(WorkingTreeIterator.Entry e) {
		if (repository == null) {
			return AbstractTreeIterator.zeroid;
		}
		File directory;
		try {
			directory = repository.GetWorkTree();
		}
		catch (NoWorkTreeException nwte) {
			return AbstractTreeIterator.zeroid;
		}
		return IdSubmodule(directory, e);
	}

	/*
	 * Get submodule id using the repository at the location of the entry
	 * relative to the directory.
	 *
	 * @param directory
	 *            a {@link java.io.File} object.
	 * @param e
	 *            a {@link org.eclipse.jgit.treewalk.WorkingTreeIterator.Entry}
	 *            object.
	 * @return non-null submodule id
	 */
	protected internal virtual byte[] IdSubmodule(File directory, WorkingTreeIterator.Entry e) {
		try {
			using (Repository submoduleRepo = SubmoduleWalk.GetSubmoduleRepository(directory, e.GetName(), repository != null ? repository.GetFS() : FS.DETECTED))
			{
				if (submoduleRepo == null) {
					return AbstractTreeIterator.zeroid;
				}
				ObjectId head = submoduleRepo.Resolve(Constants.HEAD);
				if (head == null) {
					return AbstractTreeIterator.zeroid;
				}
				byte[] id = new byte[Constants.OBJECT_ID_LENGTH];
				head.CopyRawTo(id, 0);
				return id;
			}
		}
		catch (System.IO.IOException exception) {
			return AbstractTreeIterator.zeroid;
		}
	}

	private static readonly byte[] digits = new byte[] { unchecked((byte)('0')), unchecked((byte)('1')), unchecked((byte)('2')), unchecked((byte)('3')), unchecked((byte)('4')), unchecked((byte)('5')), unchecked((byte)('6')), unchecked((byte)('7')), unchecked((byte)('8')), unchecked((byte)('9')) };

	private static readonly byte[] hblob = Constants.EncodedTypeString(Constants.OBJ_BLOB);

	private byte[] IdBufferBlob(WorkingTreeIterator.Entry e) {
		try {
			InputStream @is = e.OpenInputStream();
			if (@is == null) {
				return AbstractTreeIterator.zeroid;
			}
			try {
				state.InitializeReadBuffer();
				long len = e.GetLength();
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
		if (GetCleanFilterCommand() == null && GetEolStreamType(TreeWalk.OperationType.CHECKIN_OP) == CoreConfig.EolStreamType.DIRECT) {
			return len;
		}
		if (len <= MAXIMUM_FILE_SIZE_TO_READ_FULLY) {
			InputStream @is = e.OpenInputStream();
			try {
				ByteBuffer filteredData = IO.ReadWholeStream(FilterClean(@is), (int)len);
				return filteredData.Remaining();
			}
			finally {
				SafeClose(@is);
			}
		}
		if (GetCleanFilterCommand() == null && IsBinary(e)) {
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
		if (GetCleanFilterCommand() == null && GetEolStreamType(TreeWalk.OperationType.CHECKIN_OP) == CoreConfig.EolStreamType.DIRECT) {
			canonLen = len;
			return @is;
		}
		if (len <= MAXIMUM_FILE_SIZE_TO_READ_FULLY) {
			ByteBuffer filteredData = IO.ReadWholeStream(FilterClean(@is), (int)len);
			canonLen = filteredData.Remaining();
			return new ByteBufferInputStream(filteredData);
		}
		if (GetCleanFilterCommand() == null && IsBinary(e)) {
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
		@in = EolStreamTypeUtil.WrapInputStream(@in, GetEolStreamType(TreeWalk.OperationType.CHECKIN_OP));
		string filterCommand = GetCleanFilterCommand();
		if (filterCommand != null) {
			if (FilterCommandRegistry.IsRegistered(filterCommand)) {
				TemporaryBuffer.LocalFile buffer = new TemporaryBuffer.LocalFile(null);
				FilterCommand command = FilterCommandRegistry.CreateFilterCommand(filterCommand, repository, @in, buffer);
				while (command.Run() != -1) {
					// loop as long as command.run() tells there is work to do
				}
				return buffer.OpenInputStreamWithAutoDestroy();
			}
			FS fs = repository.GetFS();
			ProcessBuilder filterProcessBuilder = fs.RunInShell(filterCommand, new string[0]);
			filterProcessBuilder.Directory(repository.GetWorkTree());
			filterProcessBuilder.Environment().Put(Constants.GIT_DIR_KEY, repository.GetDirectory().GetAbsolutePath());
			filterProcessBuilder.Environment().Put(Constants.GIT_COMMON_DIR_KEY, repository.GetCommonDirectory().GetAbsolutePath());
			FS.ExecutionResult result;
			try {
				result = fs.Execute(filterProcessBuilder, @in);
			}
			catch (System.IO.IOException e) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, GetEntryPathString())), new FilterFailedException(e, filterCommand, GetEntryPathString()));
			}
			catch (System.Threading.ThreadInterruptedException e) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(e, filterCommand, GetEntryPathString())), new FilterFailedException(e, filterCommand, GetEntryPathString()));
			}
			int rc = result.GetRc();
			if (rc != 0) {
				throw new System.IO.IOException(Throwables.TextOf(new FilterFailedException(rc, filterCommand, GetEntryPathString(), result.GetStdout().ToByteArray(MAX_EXCEPTION_TEXT_SIZE), result.GetStderr().ToString(MAX_EXCEPTION_TEXT_SIZE))), new FilterFailedException(rc, filterCommand, GetEntryPathString(), result.GetStdout().ToByteArray(MAX_EXCEPTION_TEXT_SIZE), result.GetStderr().ToString(MAX_EXCEPTION_TEXT_SIZE)));
			}
			return result.GetStdout().OpenInputStreamWithAutoDestroy();
		}
		return @in;
	}

	/*
	 * Returns the working tree options used by this iterator.
	 *
	 * @return working tree options
	 */
	public virtual WorkingTreeOptions GetOptions() {
		return state.options;
	}

	/*
	 * Retrieves the {@link Repository} this {@link WorkingTreeIterator}
	 * operates on.
	 *
	 * @return the {@link Repository}
	 * @since 5.9
	 */
	public virtual Repository GetRepository() {
		return repository;
	}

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
		mode = e.GetMode().GetBits();
		int nameLen = e.encodedNameLen;
		EnsurePathCapacity(pathOffset + nameLen, pathOffset);
		JavaSystem.Arraycopy(e.encodedName, 0, path, pathOffset, nameLen);
		pathLen = pathOffset + nameLen;
		canonLen = -1;
		cleanFilterCommandHolder = null;
		eolStreamTypeHolder = null;
	}

	/*
	 * Get the raw byte length of this entry.
	 *
	 * @return size of this file, in bytes.
	 */
	public virtual long GetEntryLength() {
		return Current().GetLength();
	}

	/*
	 * Get the filtered input length of this entry
	 *
	 * @return size of the content, in bytes
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual long GetEntryContentLength() {
		if (canonLen == -1) {
			long rawLen = GetEntryLength();
			if (rawLen == 0) {
				canonLen = 0;
			}
			else {
				canonLen = PossiblyFilteredLength(Current(), Current().GetLength());
			}
		}
		return canonLen;
	}

	/*
	 * Get the last modified time of this entry.
	 *
	 * @return last modified time of this file
	 * @since 5.1.9
	 */
	public virtual Instant GetEntryLastModifiedInstant() {
		return Current().GetLastModifiedInstant();
	}

	/*
	 * Obtain an input stream to read the file content.
	 * <p>
	 * Efficient implementations are not required. The caller will usually
	 * obtain the stream only once per entry, if at all.
	 * <p>
	 * The input stream should not use buffering if the implementation can avoid
	 * it. The caller will buffer as necessary to perform efficient block IO
	 * operations.
	 * <p>
	 * The caller will close the stream once complete.
	 *
	 * @return a stream to read from the file.
	 * @throws java.io.IOException
	 *             the file could not be opened for reading.
	 */
	public virtual InputStream OpenEntryStream() {
		InputStream rawis = Current().OpenInputStream();
		if (GetCleanFilterCommand() == null && GetEolStreamType(TreeWalk.OperationType.CHECKIN_OP) == CoreConfig.EolStreamType.DIRECT) {
			return rawis;
		}
		return FilterClean(rawis);
	}

	/*
	 * Determine if the current entry path is ignored by an ignore rule.
	 *
	 * @return true if the entry was ignored by an ignore rule file.
	 * @throws java.io.IOException
	 *             a relevant ignore rule file exists but cannot be read.
	 */
	public virtual bool IsEntryIgnored() {
		return IsEntryIgnored(pathLen);
	}

	/*
	 * Determine if the entry path is ignored by an ignore rule.
	 *
	 * @param pLen
	 *            the length of the path in the path buffer.
	 * @return true if the entry is ignored by an ignore rule.
	 * @throws java.io.IOException
	 *             a relevant ignore rule file exists but cannot be read.
	 */
	protected internal virtual bool IsEntryIgnored(int pLen) {
		return IsEntryIgnored(pLen, mode);
	}

	/*
	 * Determine if the entry path is ignored by an ignore rule.
	 *
	 * @param pLen
	 *            the length of the path in the path buffer.
	 * @param fileMode
	 *            the original iterator file mode
	 * @return true if the entry is ignored by an ignore rule.
	 * @throws IOException
	 *             a relevant ignore rule file exists but cannot be read.
	 */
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
		IgnoreNode rules = GetIgnoreNode();
		bool? ignored = rules != null ? rules.CheckIgnored(pathRel, FileMode.TREE.Equals(fileMode)) : null;
		if (ignored != null) {
			return ignored.BooleanValue();
		}
		return parent is WorkingTreeIterator && ((WorkingTreeIterator)parent).IsEntryIgnored(pLen, fileMode);
	}

	private IgnoreNode GetIgnoreNode() {
		if (ignoreNode is WorkingTreeIterator.PerDirectoryIgnoreNode) {
			ignoreNode = ((WorkingTreeIterator.PerDirectoryIgnoreNode)ignoreNode).Load();
		}
		return ignoreNode;
	}

	/*
	 * Retrieves the {@link org.eclipse.jgit.attributes.AttributesNode} for the
	 * current entry.
	 *
	 * @return the {@link org.eclipse.jgit.attributes.AttributesNode} for the
	 *         current entry.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual AttributesNode GetEntryAttributesNode() {
		if (attributesNode is WorkingTreeIterator.PerDirectoryAttributesNode) {
			attributesNode = ((WorkingTreeIterator.PerDirectoryAttributesNode)attributesNode).Load();
		}
		return attributesNode;
	}

	private static readonly Comparator<WorkingTreeIterator.Entry> ENTRY_CMP = new ComparatorLambda<WorkingTreeIterator.Entry>((a, b) => Paths.Compare(a.encodedName, 0, a.encodedNameLen, a.GetMode().GetBits(), b.encodedName, 0, b.encodedNameLen, b.GetMode().GetBits()));

	/*
	 * Constructor helper.
	 *
	 * @param list
	 *            files in the subtree of the work tree this iterator operates
	 *            on
	 */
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
			string name = e.GetName();
			if (".".Equals(name) || "..".Equals(name)) {
				continue;
			}
			if (Constants.DOT_GIT.Equals(name)) {
				continue;
			}
			if (Constants.DOT_GIT_IGNORE.Equals(name) && IsAcceptableFile(e.GetMode())) {
				ignoreNode = new WorkingTreeIterator.PerDirectoryIgnoreNode(TreeWalk.PathOf(path, 0, pathOffset) + Constants.DOT_GIT_IGNORE, e);
			}
			if (Constants.DOT_GIT_ATTRIBUTES.Equals(name) && IsAcceptableFile(e.GetMode())) {
				attributesNode = new WorkingTreeIterator.PerDirectoryAttributesNode(e);
			}
			if (i != o) {
				entries[o] = e;
			}
			e.EncodeName(nameEncoder);
			o++;
		}
		entryCnt = o;
		Arrays.Sort<WorkingTreeIterator.Entry>(entries, 0, entryCnt, ENTRY_CMP);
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
		return FileMode.REGULAR_FILE.Equals(mode) || FileMode.EXECUTABLE_FILE.Equals(mode);
	}

	/*
	 * Obtain the current entry from this iterator.
	 *
	 * @return the currently selected entry.
	 */
	protected internal virtual WorkingTreeIterator.Entry Current() {
		return entries[ptr];
	}

	/*
	 * The result of a metadata-comparison between the current entry and a
	 * {@link DirCacheEntry}
	 */
	public class MetadataDiff : Sharpen.Enum {
		/*
		 * The entries are equal by metaData (mode, length,
		 * modification-timestamp) or the <code>assumeValid</code> attribute of
		 * the index entry is set
		 */
		public static readonly MetadataDiff EQUAL = (MetadataDiff)new MetadataDiff().Init("EQUAL", 0);

		/*
		 * The entries are not equal by metaData (mode, length) or the
		 * <code>isUpdateNeeded</code> attribute of the index entry is set
		 */
		public static readonly MetadataDiff DIFFER_BY_METADATA = (MetadataDiff)new MetadataDiff().Init("DIFFER_BY_METADATA", 1);

		/* index entry is smudged - can't use that entry for comparison */
		public static readonly MetadataDiff SMUDGED = (MetadataDiff)new MetadataDiff().Init("SMUDGED", 2);

		/*
		 * The entries are equal by metaData (mode, length) but differ by
		 * modification-timestamp.
		 */
		public static readonly MetadataDiff DIFFER_BY_TIMESTAMP = (MetadataDiff)new MetadataDiff().Init("DIFFER_BY_TIMESTAMP", 3);

		private static readonly MetadataDiff[] values_ = { EQUAL, DIFFER_BY_METADATA, SMUDGED, DIFFER_BY_TIMESTAMP };

		public static MetadataDiff[] Values() {
			return (MetadataDiff[])values_.Clone();
		}

		public static MetadataDiff ValueOf(string name) {
			return (MetadataDiff)Sharpen.Enum.ValueOf(typeof(MetadataDiff), name);
		}
	}

	/*
	 * Is the file mode of the current entry different than the given raw mode?
	 *
	 * @param rawMode
	 *            an int.
	 * @return true if different, false otherwise
	 */
	public virtual bool IsModeDifferent(int rawMode) {
		// Determine difference in mode-bits of file and index-entry. In the
		// bitwise presentation of modeDiff we'll have a '1' when the two modes
		// differ at this position.
		int modeDiff = GetEntryRawMode() ^ rawMode;
		if (modeDiff == 0) {
			return false;
		}
		// Do not rely on filemode differences in case of symbolic links
		if (GetOptions().GetSymLinks() == CoreConfig.SymLinks.FALSE) {
			if (FileMode.SYMLINK.Equals(rawMode)) {
				return false;
			}
		}
		// Ignore the executable file bits if WorkingTreeOptions tell me to
		// do so. Ignoring is done by setting the bits representing a
		// EXECUTABLE_FILE to '0' in modeDiff
		if (!state.options.IsFileMode()) {
			modeDiff &= ~FileMode.EXECUTABLE_FILE.GetBits();
		}
		return modeDiff != 0;
	}

	/*
	 * Compare the metadata (mode, length, modification-timestamp) of the
	 * current entry and a {@link org.eclipse.jgit.dircache.DirCacheEntry}
	 *
	 * @param entry
	 *            the {@link org.eclipse.jgit.dircache.DirCacheEntry} to compare
	 *            with
	 * @return a
	 *         {@link org.eclipse.jgit.treewalk.WorkingTreeIterator.MetadataDiff}
	 *         which tells whether and how the entries metadata differ
	 */
	public virtual WorkingTreeIterator.MetadataDiff CompareMetadata(DirCacheEntry entry) {
		if (entry.IsAssumeValid()) {
			return WorkingTreeIterator.MetadataDiff.EQUAL;
		}
		if (entry.IsUpdateNeeded()) {
			return WorkingTreeIterator.MetadataDiff.DIFFER_BY_METADATA;
		}
		if (IsModeDifferent(entry.GetRawMode())) {
			return WorkingTreeIterator.MetadataDiff.DIFFER_BY_METADATA;
		}
		// Don't check for length or lastmodified on folders
		int type = mode & FileMode.TYPE_MASK;
		if (type == FileMode.TYPE_TREE || type == FileMode.TYPE_GITLINK) {
			return WorkingTreeIterator.MetadataDiff.EQUAL;
		}
		if (!entry.IsSmudged() && entry.GetLength() != (int)GetEntryLength()) {
			return WorkingTreeIterator.MetadataDiff.DIFFER_BY_METADATA;
		}
		// Cache and file timestamps may differ in resolution. Therefore don't
		// compare instants directly but use a comparator that compares only
		// up to the lower apparent resolution of either timestamp.
		//
		// If core.checkstat is set to "minimal", compare only the seconds part.
		Instant cacheLastModified = entry.GetLastModifiedInstant();
		Instant fileLastModified = GetEntryLastModifiedInstant();
		if (timestampComparator.Compare(cacheLastModified, fileLastModified, GetOptions().GetCheckStat() == CoreConfig.CheckStat.MINIMAL) != 0) {
			return WorkingTreeIterator.MetadataDiff.DIFFER_BY_TIMESTAMP;
		}
		if (entry.IsSmudged()) {
			return WorkingTreeIterator.MetadataDiff.SMUDGED;
		}
		// The file is clean when when comparing timestamps
		return WorkingTreeIterator.MetadataDiff.EQUAL;
	}

	/*
	 * Checks whether this entry differs from a given entry from the
	 * {@link org.eclipse.jgit.dircache.DirCache}.
	 *
	 * File status information is used and if status is same we consider the
	 * file identical to the state in the working directory. Native git uses
	 * more stat fields than we have accessible in Java.
	 *
	 * @param entry
	 *            the entry from the dircache we want to compare against
	 * @param forceContentCheck
	 *            True if the actual file content should be checked if
	 *            modification time differs.
	 * @param reader
	 *            access to repository objects if necessary. Should not be null.
	 * @return true if content is most likely different.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.3
	 */
	public virtual bool IsModified(DirCacheEntry entry, bool forceContentCheck, ObjectReader reader) {
		if (entry == null) {
			return !FileMode.MISSING.Equals(GetEntryFileMode());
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
			if (mode == FileMode.SYMLINK.GetBits()) {
				return ContentCheck(entry, reader);
			}
			return false;
		case 1 /* DIFFER_BY_METADATA */:
			if (mode == FileMode.TREE.GetBits() && entry.GetFileMode().Equals(FileMode.GITLINK)) {
				byte[] idBuffer = IdBuffer();
				int idOffset = IdOffset();
				if (entry.GetObjectId().CompareTo(idBuffer, idOffset) == 0) {
					return true;
				}
				else if (ObjectId.ZeroId().CompareTo(idBuffer, idOffset) == 0) {
					Path p = repository.GetWorkTree().ToPath().Resolve(entry.GetPathString());
					return FileUtils.HasFiles(p);
				}
				return false;
			}
			else if (mode == FileMode.SYMLINK.GetBits()) {
				return ContentCheck(entry, reader);
			}
			return true;
		default:
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().unexpectedCompareResult, diff.Name()));
		}
	}

	/*
	 * Get the file mode to use for the current entry when it is to be updated
	 * in the index.
	 *
	 * @param indexIter
	 *            {@link org.eclipse.jgit.dircache.DirCacheIterator} positioned
	 *            at the same entry as this iterator or null if no
	 *            {@link org.eclipse.jgit.dircache.DirCacheIterator} is
	 *            available at this iterator's current entry
	 * @return index file mode
	 */
	public virtual FileMode GetIndexFileMode(DirCacheIterator indexIter) {
		FileMode wtMode = GetEntryFileMode();
		if (indexIter == null) {
			return wtMode;
		}
		FileMode iMode = indexIter.GetEntryFileMode();
		if (iMode == FileMode.SYMLINK && GetOptions().GetSymLinks() == CoreConfig.SymLinks.FALSE && (wtMode == FileMode.REGULAR_FILE || wtMode == FileMode.EXECUTABLE_FILE)) {
			return iMode;
		}
		if (GetOptions().IsFileMode() && iMode != FileMode.GITLINK && iMode != FileMode.TREE) {
			return wtMode;
		}
		if (!GetOptions().IsFileMode()) {
			if (FileMode.REGULAR_FILE == wtMode && FileMode.EXECUTABLE_FILE == iMode) {
				return iMode;
			}
			if (FileMode.EXECUTABLE_FILE == wtMode && FileMode.REGULAR_FILE == iMode) {
				return iMode;
			}
		}
		if (FileMode.GITLINK == iMode && FileMode.TREE == wtMode && !GetOptions().IsDirNoGitLinks()) {
			return iMode;
		}
		if (FileMode.TREE == iMode && FileMode.GITLINK == wtMode) {
			return iMode;
		}
		return wtMode;
	}

	/*
	 * Compares the entries content with the content in the filesystem.
	 * Unsmudges the entry when it is detected that it is clean.
	 *
	 * @param entry
	 *            the entry to be checked
	 * @param reader
	 *            acccess to repository data if necessary
	 * @return <code>true</code> if the content doesn't match,
	 *         <code>false</code> if it matches
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private bool ContentCheck(DirCacheEntry entry, ObjectReader reader) {
		if (GetEntryObjectId().Equals(entry.GetObjectId())) {
			// Content has not changed
			// We know the entry can't be racily clean because it's still clean.
			// Therefore we unsmudge the entry!
			// If by any chance we now unsmudge although we are still in the
			// same time-slot as the last modification to the index file the
			// next index write operation will smudge again.
			// Caution: we are unsmudging just by setting the length of the
			// in-memory entry object. It's the callers task to detect that we
			// have modified the entry and to persist the modified index.
			entry.SetLength((int)GetEntryLength());
			return false;
		}
		if (mode == FileMode.SYMLINK.GetBits()) {
			return !(new File(ReadSymlinkTarget(Current()))).Equals(new File(ReadContentAsNormalizedString(entry, reader)));
		}
		// Content differs: that's a real change
		return true;
	}

	private static string ReadContentAsNormalizedString(DirCacheEntry entry, ObjectReader reader) {
		ObjectLoader open = reader.Open(entry.GetObjectId());
		byte[] cachedBytes = open.GetCachedBytes();
		return FS.Detect().Normalize(RawParseUtils.Decode(cachedBytes));
	}

	/*
	 * Reads the target of a symlink as a string. This default implementation
	 * fully reads the entry's input stream and converts it to a normalized
	 * string. Subclasses may override to provide more specialized
	 * implementations.
	 *
	 * @param entry
	 *            to read
	 * @return the entry's content as a normalized string
	 * @throws java.io.IOException
	 *             if the entry cannot be read or does not denote a symlink
	 * @since 4.6
	 */
	protected internal virtual string ReadSymlinkTarget(WorkingTreeIterator.Entry entry) {
		if (!entry.GetMode().Equals(FileMode.SYMLINK)) {
			throw new NotLinkException(entry.GetName());
		}
		long length = entry.GetLength();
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

	/*
	 * A single entry within a working directory tree.
	 *
	 * @since 5.0
	 */
	public abstract class Entry {
		internal byte[] encodedName;

		internal int encodedNameLen;

		internal virtual void EncodeName(CharsetEncoder enc) {
			ByteBuffer b;
			try {
				b = enc.Encode(CharBuffer.Wrap(Strings.Chars(GetName())));
			}
			catch (CharacterCodingException e) {
				// This should so never happen.
				throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().unencodeableFile, GetName()), e);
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
			return GetMode().ToString() + " " + GetName();
			//$NON-NLS-1$
		}

		/*
		 * Get the type of this entry.
		 * <p>
		 * <b>Note: Efficient implementation required.</b>
		 * <p>
		 * The implementation of this method must be efficient. If a subclass
		 * needs to compute the value they should cache the reference within an
		 * instance member instead.
		 *
		 * @return a file mode constant from {@link FileMode}.
		 */
		public abstract FileMode GetMode();

		/*
		 * Get the byte length of this entry.
		 * <p>
		 * <b>Note: Efficient implementation required.</b>
		 * <p>
		 * The implementation of this method must be efficient. If a subclass
		 * needs to compute the value they should cache the reference within an
		 * instance member instead.
		 *
		 * @return size of this file, in bytes.
		 */
		public abstract long GetLength();

		/*
		 * Get the last modified time of this entry.
		 * <p>
		 * <b>Note: Efficient implementation required.</b>
		 * <p>
		 * The implementation of this method must be efficient. If a subclass
		 * needs to compute the value they should cache the reference within an
		 * instance member instead.
		 *
		 * @return time of the last change.
		 * @since 5.1.9
		 */
		public abstract Instant GetLastModifiedInstant();

		/*
		 * Get the name of this entry within its directory.
		 * <p>
		 * Efficient implementations are not required. The caller will obtain
		 * the name only once and cache it once obtained.
		 *
		 * @return name of the entry.
		 */
		public abstract string GetName();

		/*
		 * Obtain an input stream to read the file content.
		 * <p>
		 * Efficient implementations are not required. The caller will usually
		 * obtain the stream only once per entry, if at all.
		 * <p>
		 * The input stream should not use buffering if the implementation can
		 * avoid it. The caller will buffer as necessary to perform efficient
		 * block IO operations.
		 * <p>
		 * The caller will close the stream once complete.
		 *
		 * @return a stream to read from the file.
		 * @throws IOException
		 *             the file could not be opened for reading.
		 */
		public abstract InputStream OpenInputStream();
	}

	/* Magic type indicating we know rules exist, but they aren't loaded. */
	internal class PerDirectoryIgnoreNode : IgnoreNode {
		protected internal readonly WorkingTreeIterator.Entry entry;

		internal readonly string name;

		internal PerDirectoryIgnoreNode(string name, WorkingTreeIterator.Entry entry) : base(Collections.EmptyList<FastIgnoreRule>()) {
			this.name = name;
			this.entry = entry;
		}

		internal virtual IgnoreNode Load() {
			return Load(null);
		}

		internal virtual IgnoreNode Load(IgnoreNode parent) {
			WorkingTreeIterator.IgnoreNodeWithParent r = new WorkingTreeIterator.IgnoreNodeWithParent(parent);
			using (InputStream @in = entry.OpenInputStream())
			{
				r.Parse(name, @in);
			}
			return r.GetRules().IsEmpty() && parent == null ? null : r;
		}
	}

	/* Magic type indicating there may be rules for the top level. */
	internal class RootIgnoreNode : WorkingTreeIterator.PerDirectoryIgnoreNode {
		internal readonly Repository repository;

		internal RootIgnoreNode(WorkingTreeIterator.Entry entry, Repository repository) : base(entry != null ? entry.GetName() : null, entry) {
			this.repository = repository;
		}

		internal override IgnoreNode Load(IgnoreNode parent) {
			IgnoreNode coreExclude = new WorkingTreeIterator.IgnoreNodeWithParent(parent);
			FS fs = repository.GetFS();
			Path path = repository.GetConfig().GetPath(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_EXCLUDESFILE, fs, repository.GetWorkTree(), null);
			if (path != null) {
				if (Files.Exists(path)) {
					LoadRulesFromFile(coreExclude, path.ToFile());
				}
			}
			else {
				LoadRulesFromDefaultFile(coreExclude, fs);
			}
			if (coreExclude.GetRules().IsEmpty()) {
				coreExclude = parent;
			}
			IgnoreNode infoExclude = new WorkingTreeIterator.IgnoreNodeWithParent(coreExclude);
			File exclude = fs.Resolve(repository.GetCommonDirectory(), Constants.INFO_EXCLUDE);
			if (fs.Exists(exclude)) {
				LoadRulesFromFile(infoExclude, exclude);
			}
			if (infoExclude.GetRules().IsEmpty()) {
				infoExclude = null;
			}
			IgnoreNode parentNode = infoExclude != null ? infoExclude : coreExclude;
			IgnoreNode r;
			if (entry != null) {
				r = base.Load(parentNode);
				if (r == null) {
					return null;
				}
			}
			else {
				return parentNode;
			}
			return r.GetRules().IsEmpty() ? parentNode : r;
		}

		internal static void LoadRulesFromFile(IgnoreNode r, File exclude) {
			using (FileInputStream @in = new FileInputStream(exclude))
			{
				r.Parse(exclude.GetAbsolutePath(), @in);
			}
		}

		internal static void LoadRulesFromDefaultFile(IgnoreNode r, FS fileSystem) {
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

	internal class IgnoreNodeWithParent : IgnoreNode {
		internal readonly IgnoreNode parent;

		internal IgnoreNodeWithParent(IgnoreNode parent) {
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

	/* Magic type indicating we know rules exist, but they aren't loaded. */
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
			return r.GetRules().IsEmpty() ? null : r;
		}
	}

	internal sealed class IteratorState {
		/* Options used to process the working tree. */
		internal readonly WorkingTreeOptions options;

		/* File name character encoder. */
		internal readonly CharsetEncoder nameEncoder;

		/* Buffer used to perform {@link #contentId} computations. */
		internal byte[] contentReadBuffer;

		/* TreeWalk with a (supposedly) matching DirCacheIterator. */
		internal TreeWalk walk;

		/* Position of the matching {@link DirCacheIterator}. */
		internal int dirCacheTree = -1;

		/* Whether the iterator shall walk ignored directories. */
		internal bool walkIgnored = false;

		internal readonly Map<string, bool?> directoryToIgnored = new HashMap<string, bool?>();

		internal IteratorState(WorkingTreeOptions options) {
			this.options = options;
			this.nameEncoder = StandardCharsets.UTF_8.NewEncoder();
		}

		internal void InitializeReadBuffer() {
			if (contentReadBuffer == null) {
				contentReadBuffer = new byte[BUFFER_SIZE];
			}
		}
	}

	/*
	 * Get the clean filter command for the current entry.
	 *
	 * @return the clean filter command for the current entry or
	 *         <code>null</code> if no such command is defined
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.2
	 */
	public virtual string GetCleanFilterCommand() {
		if (cleanFilterCommandHolder == null) {
			string cmd = null;
			if (state.walk != null) {
				cmd = state.walk.GetFilterCommand(Constants.ATTR_FILTER_TYPE_CLEAN);
			}
			cleanFilterCommandHolder = new global::NGit.Util.Holder<string>(cmd);
		}
		return cleanFilterCommandHolder.Get();
	}

	/*
	 * Get the eol stream type for the current entry.
	 *
	 * @return the eol stream type for the current entry or <code>null</code> if
	 *         it cannot be determined. When state or state.walk is null or the
	 *         {@link org.eclipse.jgit.treewalk.TreeWalk} is not based on a
	 *         {@link org.eclipse.jgit.lib.Repository} then null is returned.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.3
	 */
	public virtual CoreConfig.EolStreamType GetEolStreamType() {
		return GetEolStreamType(null);
	}

	/*
	 * @param opType
	 *            The operationtype (checkin/checkout) which should be used
	 * @return the eol stream type for the current entry or <code>null</code> if
	 *         it cannot be determined. When state or state.walk is null or the
	 *         {@link TreeWalk} is not based on a {@link Repository} then null
	 *         is returned.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private CoreConfig.EolStreamType GetEolStreamType(TreeWalk.OperationType opType) {
		if (eolStreamTypeHolder == null) {
			CoreConfig.EolStreamType type = null;
			if (state.walk != null) {
				type = state.walk.GetEolStreamType(opType);
				TreeWalk.OperationType operationType = opType != null ? opType : state.walk.GetOperationType();
				if (TreeWalk.OperationType.CHECKIN_OP.Equals(operationType) && CoreConfig.EolStreamType.AUTO_LF.Equals(type) && HasCrLfInIndex(GetDirCacheIterator())) {
					// If text=auto (or core.autocrlf=true) and the file has
					// already been committed with CR/LF, then don't convert.
					type = CoreConfig.EolStreamType.DIRECT;
				}
			}
			else {
				switch (GetOptions().GetAutoCRLF().Ordinal()) {
				case 0 /* FALSE */:
					type = CoreConfig.EolStreamType.DIRECT;
					break;
				case 1 /* TRUE */:
				case 2 /* INPUT */:
					type = CoreConfig.EolStreamType.AUTO_LF;
					break;
				}
			}
			eolStreamTypeHolder = new global::NGit.Util.Holder<CoreConfig.EolStreamType>(type);
		}
		return eolStreamTypeHolder.Get();
	}

	/*
	 * Determines whether the file was committed un-normalized. If the iterator
	 * points to a conflict entry, checks the "ours" version.
	 *
	 * @param dirCache
	 *            iterator pointing to the current entry for the file in the
	 *            index
	 * @return {@code true} if the file in the index is not binary and has CR/LF
	 *         line endings, {@code false} otherwise
	 */
	private bool HasCrLfInIndex(DirCacheIterator dirCache) {
		if (dirCache == null) {
			return false;
		}
		// Read blob from index and check for CR/LF-delimited text.
		DirCacheEntry entry = dirCache.GetDirCacheEntry();
		if ((entry.GetRawMode() & FileMode.TYPE_MASK) == FileMode.TYPE_FILE) {
			ObjectId blobId = entry.GetObjectId();
			if (entry.GetStage() > 0 && entry.GetStage() != DirCacheEntry.STAGE_2) {
				blobId = null;
				// Merge conflict: check ours (stage 2)
				byte[] name = entry.GetRawPath();
				int i = 0;
				while (!dirCache.Eof()) {
					dirCache.Next(1);
					i++;
					entry = dirCache.GetDirCacheEntry();
					if (entry == null || !Arrays.Equals(name, entry.GetRawPath())) {
						break;
					}
					if (entry.GetStage() == DirCacheEntry.STAGE_2) {
						if ((entry.GetRawMode() & FileMode.TYPE_MASK) == FileMode.TYPE_FILE) {
							blobId = entry.GetObjectId();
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
						ObjectLoader loader = reader.Open(blobId, Constants.OBJ_BLOB);
						try {
							byte[] raw = loader.GetCachedBytes();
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
		IgnoreNode node = GetIgnoreNode();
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
