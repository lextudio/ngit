/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using JGitText = NGit.Internal.JGitText;
using MutableInteger = NGit.Util.MutableInteger;
using Paths = NGit.Util.Paths;
using RawParseUtils = NGit.Util.RawParseUtils;
using StringUtils = NGit.Util.StringUtils;

/// <summary>Verifies that an object is formatted correctly.</summary>
/// <remarks>
/// <para>
/// Verifications made by this class only check that the fields of an object are
/// formatted correctly. The ObjectId checksum of the object is not verified, and
/// connectivity links between objects are also not verified. Its assumed that
/// the caller can provide both of these validations on its own.
/// </para><para>
/// Instances of this class are not thread safe, but they may be reused to
/// perform multiple object validations, calling <see cref="ObjectChecker.Reset"/> between them to
/// clear the internal state (e.g. <see cref="ObjectChecker.Gitsubmodules"/>)</para>
/// </remarks>
public class ObjectChecker {
	/// <summary>Header "tree "</summary>
	public static readonly byte[] tree = Constants.EncodeASCII("tree ");

	//$NON-NLS-1$
	/// <summary>Header "parent "</summary>
	public static readonly byte[] parent = Constants.EncodeASCII("parent ");

	//$NON-NLS-1$
	/// <summary>Header "author "</summary>
	public static readonly byte[] author = Constants.EncodeASCII("author ");

	//$NON-NLS-1$
	/// <summary>Header "committer "</summary>
	public static readonly byte[] committer = Constants.EncodeASCII("committer ");

	//$NON-NLS-1$
	/// <summary>Header "encoding "</summary>
	public static readonly byte[] encoding = Constants.EncodeASCII("encoding ");

	//$NON-NLS-1$
	/// <summary>Header "object "</summary>
	public static readonly byte[] @object = Constants.EncodeASCII("object ");

	//$NON-NLS-1$
	/// <summary>Header "type "</summary>
	public static readonly byte[] type = Constants.EncodeASCII("type ");

	//$NON-NLS-1$
	/// <summary>Header "tag "</summary>
	public static readonly byte[] tag = Constants.EncodeASCII("tag ");

	//$NON-NLS-1$
	/// <summary>Header "tagger "</summary>
	public static readonly byte[] tagger = Constants.EncodeASCII("tagger ");

	//$NON-NLS-1$
	/// <summary>Path ".git"</summary>
	private static readonly byte[] dotGit = Constants.EncodeASCII(Constants.DotGit);

	/// <summary>Path ".gitmodules"</summary>
	private static readonly byte[] dotGitmodules = Constants.EncodeASCII(Constants.DotGitModules);

	/// <summary>Potential issues identified by the checker.</summary>
	public class ErrorType : Sharpen.Enum {
		// These names match git-core so that fsck section keys also match.
		// See https://git-scm.com/docs/git-fsck#_fsck_messages
		/// <summary>(WARN) Tree contains entries pointing to a null sha1.</summary>
		[Sharpen.JavaName("NULL_SHA1")] public static readonly ErrorType NullSha1 = (ErrorType)new ErrorType().Init("NULL_SHA1", 0);

		/// <summary>(ERROR) A tree contains duplicate file entries.</summary>
		[Sharpen.JavaName("DUPLICATE_ENTRIES")] public static readonly ErrorType DuplicateEntries = (ErrorType)new ErrorType().Init("DUPLICATE_ENTRIES", 1);

		/// <summary>(ERROR) A tree is not properly sorted.</summary>
		[Sharpen.JavaName("TREE_NOT_SORTED")] public static readonly ErrorType TreeNotSorted = (ErrorType)new ErrorType().Init("TREE_NOT_SORTED", 2);

		/// <summary>(WARN) Found a zero padded filemode in a tree.</summary>
		[Sharpen.JavaName("ZERO_PADDED_FILEMODE")] public static readonly ErrorType ZeroPaddedFilemode = (ErrorType)new ErrorType().Init("ZERO_PADDED_FILEMODE", 3);

		/// <summary>(WARN) A path contains an empty name.</summary>
		[Sharpen.JavaName("EMPTY_NAME")] public static readonly ErrorType EmptyName = (ErrorType)new ErrorType().Init("EMPTY_NAME", 4);

		/// <summary>(WARN) A path contains the full path starting with "/".</summary>
		[Sharpen.JavaName("FULL_PATHNAME")] public static readonly ErrorType FullPathname = (ErrorType)new ErrorType().Init("FULL_PATHNAME", 5);

		/// <summary>(WARN) A tree contains an entry named .</summary>
		[Sharpen.JavaName("HAS_DOT")] public static readonly ErrorType HasDot = (ErrorType)new ErrorType().Init("HAS_DOT", 6);

		/// <summary>(WARN) A tree contains an entry named ..</summary>
		[Sharpen.JavaName("HAS_DOTDOT")] public static readonly ErrorType HasDotdot = (ErrorType)new ErrorType().Init("HAS_DOTDOT", 7);

		/// <summary>(WARN) A tree contains an entry named .git</summary>
		[Sharpen.JavaName("HAS_DOTGIT")] public static readonly ErrorType HasDotgit = (ErrorType)new ErrorType().Init("HAS_DOTGIT", 8);

		/// <summary>(ERROR) An object has a bad sha1.</summary>
		[Sharpen.JavaName("BAD_OBJECT_SHA1")] public static readonly ErrorType BadObjectSha1 = (ErrorType)new ErrorType().Init("BAD_OBJECT_SHA1", 9);

		/// <summary>(ERROR) A commit object has a bad parent sha1.</summary>
		[Sharpen.JavaName("BAD_PARENT_SHA1")] public static readonly ErrorType BadParentSha1 = (ErrorType)new ErrorType().Init("BAD_PARENT_SHA1", 10);

		/// <summary>(ERROR) A tree has an invalid format.</summary>
		[Sharpen.JavaName("BAD_TREE_SHA1")] public static readonly ErrorType BadTreeSha1 = (ErrorType)new ErrorType().Init("BAD_TREE_SHA1", 11);

		/// <summary>(ERROR) Author is missing.</summary>
		[Sharpen.JavaName("MISSING_AUTHOR")] public static readonly ErrorType MissingAuthor = (ErrorType)new ErrorType().Init("MISSING_AUTHOR", 12);

		/// <summary>(ERROR) Committer is missing.</summary>
		[Sharpen.JavaName("MISSING_COMMITTER")] public static readonly ErrorType MissingCommitter = (ErrorType)new ErrorType().Init("MISSING_COMMITTER", 13);

		/// <summary>(ERROR) Missing object line in tag object.</summary>
		[Sharpen.JavaName("MISSING_OBJECT")] public static readonly ErrorType MissingObject = (ErrorType)new ErrorType().Init("MISSING_OBJECT", 14);

		/// <summary>(ERROR) Missing tree line in a commit object.</summary>
		[Sharpen.JavaName("MISSING_TREE")] public static readonly ErrorType MissingTree = (ErrorType)new ErrorType().Init("MISSING_TREE", 15);

		/// <summary>(ERROR) Missing type line in a tag object.</summary>
		[Sharpen.JavaName("MISSING_TYPE_ENTRY")] public static readonly ErrorType MissingTypeEntry = (ErrorType)new ErrorType().Init("MISSING_TYPE_ENTRY", 16);

		/// <summary>(ERROR) Missing tag line in a tag object.</summary>
		[Sharpen.JavaName("MISSING_TAG_ENTRY")] public static readonly ErrorType MissingTagEntry = (ErrorType)new ErrorType().Init("MISSING_TAG_ENTRY", 17);

		/// <summary>(ERROR) Invalid date format in an author/committer line.</summary>
		[Sharpen.JavaName("BAD_DATE")] public static readonly ErrorType BadDate = (ErrorType)new ErrorType().Init("BAD_DATE", 18);

		/// <summary>(ERROR) Invalid email format in an author/committer line.</summary>
		[Sharpen.JavaName("BAD_EMAIL")] public static readonly ErrorType BadEmail = (ErrorType)new ErrorType().Init("BAD_EMAIL", 19);

		/// <summary>(ERROR) Found an invalid time zone in an author/committer line.</summary>
		[Sharpen.JavaName("BAD_TIMEZONE")] public static readonly ErrorType BadTimezone = (ErrorType)new ErrorType().Init("BAD_TIMEZONE", 20);

		/// <summary>(ERROR) Email is missing in an author/committer line.</summary>
		[Sharpen.JavaName("MISSING_EMAIL")] public static readonly ErrorType MissingEmail = (ErrorType)new ErrorType().Init("MISSING_EMAIL", 21);

		/// <summary>(ERROR) Missing space before date in an author/committer line.</summary>
		[Sharpen.JavaName("MISSING_SPACE_BEFORE_DATE")] public static readonly ErrorType MissingSpaceBeforeDate = (ErrorType)new ErrorType().Init("MISSING_SPACE_BEFORE_DATE", 22);

		/// <summary>(ERROR) A non-blob found at .gitmodules.</summary>
		[Sharpen.JavaName("GITMODULES_BLOB")] public static readonly ErrorType GitmodulesBlob = (ErrorType)new ErrorType().Init("GITMODULES_BLOB", 23);

		/// <summary>(ERROR) The .gitmodules file is too large to parse.</summary>
		[Sharpen.JavaName("GITMODULES_LARGE")] public static readonly ErrorType GitmodulesLarge = (ErrorType)new ErrorType().Init("GITMODULES_LARGE", 24);

		/// <summary>(ERROR) A submodule name is invalid.</summary>
		[Sharpen.JavaName("GITMODULES_NAME")] public static readonly ErrorType GitmodulesName = (ErrorType)new ErrorType().Init("GITMODULES_NAME", 25);

		/// <summary>(INFO) Could not parse .gitmodules blob.</summary>
		[Sharpen.JavaName("GITMODULES_PARSE")] public static readonly ErrorType GitmodulesParse = (ErrorType)new ErrorType().Init("GITMODULES_PARSE", 26);

		/// <summary>(ERROR) .gitmodules path is invalid.</summary>
		[Sharpen.JavaName("GITMODULES_PATH")] public static readonly ErrorType GitmodulesPath = (ErrorType)new ErrorType().Init("GITMODULES_PATH", 27);

		/// <summary>(ERROR) .gitmodules is a symlink.</summary>
		[Sharpen.JavaName("GITMODULES_SYMLINK")] public static readonly ErrorType GitmodulesSymlink = (ErrorType)new ErrorType().Init("GITMODULES_SYMLINK", 28);

		/// <summary>(ERROR) Found an invalid submodule url.</summary>
		[Sharpen.JavaName("GITMODULES_URL")] public static readonly ErrorType GitmodulesUrl = (ErrorType)new ErrorType().Init("GITMODULES_URL", 29);

		/// <summary>(ERROR) Found an unknown object type.</summary>
		[Sharpen.JavaName("UNKNOWN_TYPE")] public static readonly ErrorType UnknownType = (ErrorType)new ErrorType().Init("UNKNOWN_TYPE", 30);

		// These are unique to JGit.
		/// <summary>(ERROR) Windows: Invalid name</summary>
		[Sharpen.JavaName("WIN32_BAD_NAME")] public static readonly ErrorType Win32BadName = (ErrorType)new ErrorType().Init("WIN32_BAD_NAME", 31);

		/// <summary>(ERROR) Byte sequence is not a valid UTF-8 character</summary>
		[Sharpen.JavaName("BAD_UTF8")] public static readonly ErrorType BadUtf8 = (ErrorType)new ErrorType().Init("BAD_UTF8", 32);

		private static readonly ErrorType[] values_ = { NullSha1, DuplicateEntries, TreeNotSorted, ZeroPaddedFilemode, EmptyName, FullPathname, HasDot, HasDotdot, HasDotgit, BadObjectSha1, BadParentSha1, BadTreeSha1, MissingAuthor, MissingCommitter, MissingObject, MissingTree, MissingTypeEntry, MissingTagEntry, BadDate, BadEmail, BadTimezone, MissingEmail, MissingSpaceBeforeDate, GitmodulesBlob, GitmodulesLarge, GitmodulesName, GitmodulesParse, GitmodulesPath, GitmodulesSymlink, GitmodulesUrl, UnknownType, Win32BadName, BadUtf8 };

		public static ErrorType[] Values() {
			return (ErrorType[])values_.Clone();
		}

		public static ErrorType ValueOf(string name) {
			return (ErrorType)Sharpen.Enum.ValueOf(typeof(ErrorType), name);
		}

		/// <summary>Get camelCaseVersion of the name</summary>
		/// <value>camelCaseVersion of the name.</value>
		public virtual string MessageId {
			get {
				string n = Name();
				StringBuilder r = new StringBuilder(n.Length);
				for (int i = 0; i < n.Length; i++) {
					char c = n[i];
					if (c != '_') {
						r.Append(StringUtils.ToLowerCase(c));
					}
					else {
						r.Append(n[++i]);
					}
				}
				return r.ToString();
			}
		}
	}

	private readonly MutableObjectId tempId = new MutableObjectId();

	private readonly MutableInteger bufPtr = new MutableInteger();

	private EnumSet<ObjectChecker.ErrorType> errors = EnumSet.AllOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));

	private IObjectIdSet skipList;

	private bool allowInvalidPersonIdent;

	private bool windows;

	private bool macosx;

	private readonly List<GitmoduleEntry> gitsubmodules = new ArrayList<GitmoduleEntry>();

	/// <summary>Enable accepting specific malformed (but not horribly broken) objects.</summary>
	/// <param name="objects">
	/// collection of object names known to be broken in a non-fatal
	///            way that should be ignored by the checker.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ObjectChecker SetSkipList(IObjectIdSet objects) {
		skipList = objects;
		return this;
	}

	/// <summary>Configure error types to be ignored across all objects.</summary>
	/// <param name="ids">error types to ignore. The caller's set is copied.</param>
	/// <returns><c>this</c></returns>
	public virtual ObjectChecker SetIgnore(Set<ObjectChecker.ErrorType> ids) {
		errors = EnumSet.AllOf<ObjectChecker.ErrorType>(typeof(ObjectChecker.ErrorType));
		if (ids != null) {
			errors.RemoveAll(ids);
		}
		return this;
	}

	/// <summary>Add message type to be ignored across all objects.</summary>
	/// <param name="id">error type to ignore.</param>
	/// <param name="ignore">
	/// true to ignore this error; false to treat the error as an
	///            error and throw.
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual ObjectChecker SetIgnore(ObjectChecker.ErrorType id, bool ignore) {
		if (ignore) {
			errors.Remove(id);
		}
		else {
			errors.Add(id);
		}
		return this;
	}

	/// <summary>Enable accepting leading zero mode in tree entries.</summary>
	/// <param name="allow">allow leading zero mode.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// <para>
	/// Some broken Git libraries generated leading zeros in the mode part of
	/// tree entries. This is technically incorrect but gracefully allowed by
	/// git-core. JGit rejects such trees by default, but may need to accept
	/// them on broken histories.
	/// </para><para>
	/// Same as <c>setIgnore(ZERO_PADDED_FILEMODE, allow)</c>.</para>
	/// </remarks>
	public virtual ObjectChecker SetAllowLeadingZeroFileMode(bool allow) {
		return SetIgnore(ObjectChecker.ErrorType.ZeroPaddedFilemode, allow);
	}

	/// <summary>Enable accepting invalid author, committer and tagger identities.</summary>
	/// <param name="allow">if true accept invalid person identity strings.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// Some broken Git versions/libraries allowed users to create commits and
	/// tags with invalid formatting between the name, email and timestamp.
	/// </remarks>
	public virtual ObjectChecker SetAllowInvalidPersonIdent(bool allow) {
		allowInvalidPersonIdent = allow;
		return this;
	}

	/// <summary>Restrict trees to only names legal on Windows platforms.</summary>
	/// <param name="win">true if Windows name checking should be performed.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>Also rejects any mixed case forms of reserved names (<c>.git</c>).</remarks>
	public virtual ObjectChecker SetSafeForWindows(bool win) {
		windows = win;
		return this;
	}

	/// <summary>Restrict trees to only names legal on Mac OS X platforms.</summary>
	/// <param name="mac">true if Mac OS X name checking should be performed.</param>
	/// <returns><c>this</c>.</returns>
	/// <remarks>
	/// Rejects any mixed case forms of reserved names (<c>.git</c>)
	/// for users working on HFS+ in case-insensitive (default) mode.
	/// </remarks>
	public virtual ObjectChecker SetSafeForMacOS(bool mac) {
		macosx = mac;
		return this;
	}

	/// <summary>Check an object for parsing errors.</summary>
	/// <param name="objType">
	/// type of the object. Must be a valid object type code in
	///            <see cref="Constants"/>.
	/// </param>
	/// <param name="raw">
	/// the raw data which comprises the object. This should be in the
	///            canonical format (that is the format used to generate the
	///            ObjectId of the object). The array is never modified.
	/// </param>
	/// <exception cref="CorruptObjectException">if an error is identified.</exception>
	public virtual void Check(int objType, byte[] raw) {
		Check(IdFor(objType, raw), objType, raw);
	}

	/// <summary>Check an object for parsing errors.</summary>
	/// <param name="id">identify of the object being checked.</param>
	/// <param name="objType">
	/// type of the object. Must be a valid object type code in
	///            <see cref="Constants"/>.
	/// </param>
	/// <param name="raw">
	/// the raw data which comprises the object. This should be in the
	///            canonical format (that is the format used to generate the
	///            ObjectId of the object). The array is never modified.
	/// </param>
	/// <exception cref="CorruptObjectException">if an error is identified.</exception>
	public virtual void Check(AnyObjectId id, int objType, byte[] raw) {
		switch (objType) {
		case Constants.ObjCommit:
			CheckCommit(id, raw);
			break;
		case Constants.ObjTag:
			CheckTag(id, raw);
			break;
		case Constants.ObjTree:
			CheckTree(id, raw);
			break;
		case Constants.ObjBlob:
			IBlobObjectChecker checker = NewBlobObjectChecker(raw.Length);
			if (checker == null) {
				CheckBlob(raw);
			}
			else {
				checker.Update(raw, 0, raw.Length);
				checker.EndBlob(id);
			}
			break;
		default:
			Report(ObjectChecker.ErrorType.UnknownType, id, MessageFormat.Format(JGitText.Get().corruptObjectInvalidType2, Integer.ValueOf(objType)));
			break;
		}
	}

	private bool CheckId(byte[] raw) {
		int p = bufPtr.value;
		try {
			tempId.FromString(raw, p);
		}
		catch (System.ArgumentException e) {
			bufPtr.value = RawParseUtils.NextLF(raw, p);
			return false;
		}
		p += Constants.ObjectIdStringLength;
		if (raw[p] == '\n') {
			bufPtr.value = p + 1;
			return true;
		}
		bufPtr.value = RawParseUtils.NextLF(raw, p);
		return false;
	}

	private void CheckPersonIdent(byte[] raw, AnyObjectId id) {
		if (allowInvalidPersonIdent) {
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		int emailB = RawParseUtils.NextLF(raw, bufPtr.value, '<');
		if (emailB == bufPtr.value || raw[emailB - 1] != '<') {
			Report(ObjectChecker.ErrorType.MissingEmail, id, JGitText.Get().corruptObjectMissingEmail);
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		int emailE = RawParseUtils.NextLF(raw, emailB, '>');
		if (emailE == emailB || raw[emailE - 1] != '>') {
			Report(ObjectChecker.ErrorType.BadEmail, id, JGitText.Get().corruptObjectBadEmail);
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		if (emailE == raw.Length || raw[emailE] != ' ') {
			Report(ObjectChecker.ErrorType.MissingSpaceBeforeDate, id, JGitText.Get().corruptObjectBadDate);
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		RawParseUtils.ParseBase10(raw, emailE + 1, bufPtr);
		// when
		if (emailE + 1 == bufPtr.value || bufPtr.value == raw.Length || raw[bufPtr.value] != ' ') {
			Report(ObjectChecker.ErrorType.BadDate, id, JGitText.Get().corruptObjectBadDate);
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		int p = bufPtr.value + 1;
		RawParseUtils.ParseBase10(raw, p, bufPtr);
		// tz offset
		if (p == bufPtr.value) {
			Report(ObjectChecker.ErrorType.BadTimezone, id, JGitText.Get().corruptObjectBadTimezone);
			bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
			return;
		}
		p = bufPtr.value;
		if (raw[p] == '\n') {
			bufPtr.value = p + 1;
		}
		else {
			Report(ObjectChecker.ErrorType.BadTimezone, id, JGitText.Get().corruptObjectBadTimezone);
			bufPtr.value = RawParseUtils.NextLF(raw, p);
		}
	}

	/// <summary>Check a commit for errors.</summary>
	/// <param name="raw">the commit data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckCommit(byte[] raw) {
		CheckCommit(IdFor(Constants.ObjCommit, raw), raw);
	}

	/// <summary>Check a commit for errors.</summary>
	/// <param name="id">identity of the object being checked.</param>
	/// <param name="raw">the commit data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckCommit(AnyObjectId id, byte[] raw) {
		bufPtr.value = 0;
		if (!Match(raw, tree)) {
			Report(ObjectChecker.ErrorType.MissingTree, id, JGitText.Get().corruptObjectNotreeHeader);
		}
		else if (!CheckId(raw)) {
			Report(ObjectChecker.ErrorType.BadTreeSha1, id, JGitText.Get().corruptObjectInvalidTree);
		}
		while (Match(raw, parent)) {
			if (!CheckId(raw)) {
				Report(ObjectChecker.ErrorType.BadParentSha1, id, JGitText.Get().corruptObjectInvalidParent);
			}
		}
		if (Match(raw, author)) {
			CheckPersonIdent(raw, id);
		}
		else {
			Report(ObjectChecker.ErrorType.MissingAuthor, id, JGitText.Get().corruptObjectNoAuthor);
		}
		if (Match(raw, committer)) {
			CheckPersonIdent(raw, id);
		}
		else {
			Report(ObjectChecker.ErrorType.MissingCommitter, id, JGitText.Get().corruptObjectNoCommitter);
		}
	}

	/// <summary>Check an annotated tag for errors.</summary>
	/// <param name="raw">the tag data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckTag(byte[] raw) {
		CheckTag(IdFor(Constants.ObjTag, raw), raw);
	}

	/// <summary>Check an annotated tag for errors.</summary>
	/// <param name="id">identity of the object being checked.</param>
	/// <param name="raw">the tag data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckTag(AnyObjectId id, byte[] raw) {
		bufPtr.value = 0;
		if (!Match(raw, @object)) {
			Report(ObjectChecker.ErrorType.MissingObject, id, JGitText.Get().corruptObjectNoObjectHeader);
		}
		else if (!CheckId(raw)) {
			Report(ObjectChecker.ErrorType.BadObjectSha1, id, JGitText.Get().corruptObjectInvalidObject);
		}
		if (!Match(raw, type)) {
			Report(ObjectChecker.ErrorType.MissingTypeEntry, id, JGitText.Get().corruptObjectNoTypeHeader);
		}
		bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
		if (!Match(raw, tag)) {
			Report(ObjectChecker.ErrorType.MissingTagEntry, id, JGitText.Get().corruptObjectNoTagHeader);
		}
		bufPtr.value = RawParseUtils.NextLF(raw, bufPtr.value);
		if (Match(raw, tagger)) {
			CheckPersonIdent(raw, id);
		}
	}

	private static bool DuplicateName(byte[] raw, int thisNamePos, int thisNameEnd) {
		int sz = raw.Length;
		int nextPtr = thisNameEnd + 1 + Constants.ObjectIdLength;
		for (; ; ) {
			int nextMode = 0;
			for (; ; ) {
				if (nextPtr >= sz) {
					return false;
				}
				byte c = raw[nextPtr++];
				if (' ' == c) {
					break;
				}
				nextMode <<= 3;
				nextMode += (sbyte)c - '0';
			}
			int nextNamePos = nextPtr;
			for (; ; ) {
				if (nextPtr == sz) {
					return false;
				}
				byte c = raw[nextPtr++];
				if (c == 0) {
					break;
				}
			}
			if (nextNamePos + 1 == nextPtr) {
				return false;
			}
			int cmp = Paths.CompareSameName(raw, thisNamePos, thisNameEnd, raw, nextNamePos, nextPtr - 1, nextMode);
			if (cmp < 0) {
				return false;
			}
			else if (cmp == 0) {
				return true;
			}
			nextPtr += Constants.ObjectIdLength;
		}
	}

	/// <summary>Check a canonical formatted tree for errors.</summary>
	/// <param name="raw">the raw tree data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckTree(byte[] raw) {
		CheckTree(IdFor(Constants.ObjTree, raw), raw);
	}

	/// <summary>Check a canonical formatted tree for errors.</summary>
	/// <param name="id">identity of the object being checked.</param>
	/// <param name="raw">the raw tree data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	public virtual void CheckTree(AnyObjectId id, byte[] raw) {
		int sz = raw.Length;
		int ptr = 0;
		int lastNameB = 0;
		int lastNameE = 0;
		int lastMode = 0;
		Set<string> normalized = windows || macosx ? new HashSet<string>() : null;
		while (ptr < sz) {
			int thisMode = 0;
			for (; ; ) {
				if (ptr == sz) {
					throw new CorruptObjectException(JGitText.Get().corruptObjectTruncatedInMode);
				}
				byte c = raw[ptr++];
				if (' ' == c) {
					break;
				}
				if ((sbyte)c < '0' || (sbyte)c > '7') {
					throw new CorruptObjectException(JGitText.Get().corruptObjectInvalidModeChar);
				}
				if (thisMode == 0 && c == '0') {
					Report(ObjectChecker.ErrorType.ZeroPaddedFilemode, id, JGitText.Get().corruptObjectInvalidModeStartsZero);
				}
				thisMode <<= 3;
				thisMode += (sbyte)c - '0';
			}
			if (FileMode.FromBits(thisMode).ObjectType == Constants.ObjBad) {
				throw new CorruptObjectException(MessageFormat.Format(JGitText.Get().corruptObjectInvalidMode2, Integer.ValueOf(thisMode)));
			}
			int thisNameB = ptr;
			ptr = ScanPathSegment(raw, ptr, sz, id);
			if (ptr == sz || raw[ptr] != 0) {
				throw new CorruptObjectException(JGitText.Get().corruptObjectTruncatedInName);
			}
			CheckPathSegment2(raw, thisNameB, ptr, id);
			if (normalized != null) {
				if (!normalized.Add(Normalize(raw, thisNameB, ptr))) {
					Report(ObjectChecker.ErrorType.DuplicateEntries, id, JGitText.Get().corruptObjectDuplicateEntryNames);
				}
			}
			else if (DuplicateName(raw, thisNameB, ptr)) {
				Report(ObjectChecker.ErrorType.DuplicateEntries, id, JGitText.Get().corruptObjectDuplicateEntryNames);
			}
			if (lastNameB != 0) {
				int cmp = Paths.Compare(raw, lastNameB, lastNameE, lastMode, raw, thisNameB, ptr, thisMode);
				if (cmp > 0) {
					Report(ObjectChecker.ErrorType.TreeNotSorted, id, JGitText.Get().corruptObjectIncorrectSorting);
				}
			}
			lastNameB = thisNameB;
			lastNameE = ptr;
			lastMode = thisMode;
			ptr += 1 + Constants.ObjectIdLength;
			if (ptr > sz) {
				throw new CorruptObjectException(JGitText.Get().corruptObjectTruncatedInObjectId);
			}
			if (ObjectId.ZeroId().CompareTo(raw, ptr - Constants.ObjectIdLength) == 0) {
				Report(ObjectChecker.ErrorType.NullSha1, id, JGitText.Get().corruptObjectZeroId);
			}
			if (id != null && IsGitmodules(raw, lastNameB, lastNameE, id)) {
				ObjectId blob = ObjectId.FromRaw(raw, ptr - Constants.ObjectIdLength);
				gitsubmodules.Add(new GitmoduleEntry(id, blob));
			}
		}
	}

	private int ScanPathSegment(byte[] raw, int ptr, int end, AnyObjectId id) {
		for (; ptr < end; ptr++) {
			byte c = raw[ptr];
			if (c == 0) {
				return ptr;
			}
			if (c == '/') {
				Report(ObjectChecker.ErrorType.FullPathname, id, JGitText.Get().corruptObjectNameContainsSlash);
			}
			if (windows && IsInvalidOnWindows(c)) {
				if ((sbyte)c > 31) {
					throw new CorruptObjectException(Strings.Format(JGitText.Get().corruptObjectNameContainsChar, Byte.ValueOf(c)));
				}
				throw new CorruptObjectException(Strings.Format(JGitText.Get().corruptObjectNameContainsByte, Integer.ValueOf(c & 0xff)));
			}
		}
		return ptr;
	}

	private ObjectId IdFor(int objType, byte[] raw) {
		if (skipList != null) {
			using (ObjectInserter.Formatter fmt = new ObjectInserter.Formatter())
			{
				return fmt.IdFor(objType, raw);
			}
		}
		return null;
	}

	private void Report(ObjectChecker.ErrorType err, AnyObjectId id, string why) {
		if (errors.Contains(err) && (id == null || skipList == null || !skipList.Contains(id))) {
			if (id != null) {
				throw new CorruptObjectException(err, id, why);
			}
			throw new CorruptObjectException(why);
		}
	}

	/// <summary>Check tree path entry for validity.</summary>
	/// <param name="path">path string to scan.</param>
	/// <exception cref="CorruptObjectException">path is invalid.</exception>
	/// <remarks>
	/// Unlike <see cref="ObjectChecker.CheckPathSegment"/>, this version scans a
	/// multi-directory path string such as <c>"src/main.c"</c>.
	/// </remarks>
	public virtual void CheckPath(string path) {
		byte[] buf = Constants.Encode(path);
		CheckPath(buf, 0, buf.Length);
	}

	/// <summary>Check tree path entry for validity.</summary>
	/// <param name="raw">buffer to scan.</param>
	/// <param name="ptr">offset to first byte of the name.</param>
	/// <param name="end">offset to one past last byte of name.</param>
	/// <exception cref="CorruptObjectException">path is invalid.</exception>
	/// <remarks>
	/// Unlike <see cref="ObjectChecker.CheckPathSegment"/>, this version scans a
	/// multi-directory path string such as <c>"src/main.c"</c>.
	/// </remarks>
	public virtual void CheckPath(byte[] raw, int ptr, int end) {
		int start = ptr;
		for (; ptr < end; ptr++) {
			if (raw[ptr] == '/') {
				CheckPathSegment(raw, start, ptr);
				start = ptr + 1;
			}
		}
		CheckPathSegment(raw, start, end);
	}

	/// <summary>Check tree path entry for validity.</summary>
	/// <param name="raw">buffer to scan.</param>
	/// <param name="ptr">offset to first byte of the name.</param>
	/// <param name="end">offset to one past last byte of name.</param>
	/// <exception cref="CorruptObjectException">name is invalid.</exception>
	public virtual void CheckPathSegment(byte[] raw, int ptr, int end) {
		int e = ScanPathSegment(raw, ptr, end, null);
		if (e < end && raw[e] == 0) {
			throw new CorruptObjectException(JGitText.Get().corruptObjectNameContainsNullByte);
		}
		CheckPathSegment2(raw, ptr, end, null);
	}

	private void CheckPathSegment2(byte[] raw, int ptr, int end, AnyObjectId id) {
		if (ptr == end) {
			Report(ObjectChecker.ErrorType.EmptyName, id, JGitText.Get().corruptObjectNameZeroLength);
			return;
		}
		if (raw[ptr] == '.') {
			switch (end - ptr) {
			case 1:
				Report(ObjectChecker.ErrorType.HasDot, id, JGitText.Get().corruptObjectNameDot);
				break;
			case 2:
				if (raw[ptr + 1] == '.') {
					Report(ObjectChecker.ErrorType.HasDotdot, id, JGitText.Get().corruptObjectNameDotDot);
				}
				break;
			case 4:
				if (IsGit(raw, ptr + 1)) {
					Report(ObjectChecker.ErrorType.HasDotgit, id, Strings.Format(JGitText.Get().corruptObjectInvalidName, RawParseUtils.Decode(raw, ptr, end)));
				}
				break;
			default:
				if (end - ptr > 4 && IsNormalizedGit(raw, ptr + 1, end)) {
					Report(ObjectChecker.ErrorType.HasDotgit, id, Strings.Format(JGitText.Get().corruptObjectInvalidName, RawParseUtils.Decode(raw, ptr, end)));
				}
				break;
			}
		}
		else if (IsGitTilde1(raw, ptr, end)) {
			Report(ObjectChecker.ErrorType.HasDotgit, id, Strings.Format(JGitText.Get().corruptObjectInvalidName, RawParseUtils.Decode(raw, ptr, end)));
		}
		if (macosx && IsMacHFSGit(raw, ptr, end, id)) {
			Report(ObjectChecker.ErrorType.HasDotgit, id, Strings.Format(JGitText.Get().corruptObjectInvalidNameIgnorableUnicode, RawParseUtils.Decode(raw, ptr, end)));
		}
		if (windows) {
			// Windows ignores space and dot at end of file name.
			if (raw[end - 1] == ' ' || raw[end - 1] == '.') {
				Report(ObjectChecker.ErrorType.Win32BadName, id, Strings.Format(JGitText.Get().corruptObjectInvalidNameEnd, Character.ValueOf((unchecked((char)(sbyte)raw[end - 1])))));
			}
			if (end - ptr >= 3) {
				CheckNotWindowsDevice(raw, ptr, end, id);
			}
		}
	}

	// Mac's HFS+ folds permutations of ".git" and Unicode ignorable characters
	// to ".git" therefore we should prevent such names
	private bool IsMacHFSPath(byte[] raw, int ptr, int end, byte[] path, AnyObjectId id) {
		bool ignorable = false;
		int g = 0;
		while (ptr < end) {
			switch (raw[ptr]) {
			case unchecked((byte)(0xe2)):
				// http://www.utf8-chartable.de/unicode-utf8-table.pl?start=8192
				if (!CheckTruncatedIgnorableUTF8(raw, ptr, end, id)) {
					return false;
				}
				switch (raw[ptr + 1]) {
				case unchecked((byte)(0x80)):
					switch (raw[ptr + 2]) {
					case unchecked((byte)(0x8c)):
					// U+200C 0xe2808c ZERO WIDTH NON-JOINER
					case unchecked((byte)(0x8d)):
					// U+200D 0xe2808d ZERO WIDTH JOINER
					case unchecked((byte)(0x8e)):
					// U+200E 0xe2808e LEFT-TO-RIGHT MARK
					case unchecked((byte)(0x8f)):
					// U+200F 0xe2808f RIGHT-TO-LEFT MARK
					case unchecked((byte)(0xaa)):
					// U+202A 0xe280aa LEFT-TO-RIGHT EMBEDDING
					case unchecked((byte)(0xab)):
					// U+202B 0xe280ab RIGHT-TO-LEFT EMBEDDING
					case unchecked((byte)(0xac)):
					// U+202C 0xe280ac POP DIRECTIONAL FORMATTING
					case unchecked((byte)(0xad)):
					// U+202D 0xe280ad LEFT-TO-RIGHT OVERRIDE
					case unchecked((byte)(0xae)):
						// U+202E 0xe280ae RIGHT-TO-LEFT OVERRIDE
						ignorable = true;
						ptr += 3;
						continue;
					default:
						return false;
					}
					goto case unchecked((byte)(0x81));
				case unchecked((byte)(0x81)):
					switch (raw[ptr + 2]) {
					case unchecked((byte)(0xaa)):
					// U+206A 0xe281aa INHIBIT SYMMETRIC SWAPPING
					case unchecked((byte)(0xab)):
					// U+206B 0xe281ab ACTIVATE SYMMETRIC SWAPPING
					case unchecked((byte)(0xac)):
					// U+206C 0xe281ac INHIBIT ARABIC FORM SHAPING
					case unchecked((byte)(0xad)):
					// U+206D 0xe281ad ACTIVATE ARABIC FORM SHAPING
					case unchecked((byte)(0xae)):
					// U+206E 0xe281ae NATIONAL DIGIT SHAPES
					case unchecked((byte)(0xaf)):
						// U+206F 0xe281af NOMINAL DIGIT SHAPES
						ignorable = true;
						ptr += 3;
						continue;
					default:
						return false;
					}
					goto default;
				default:
					return false;
				}
				goto case unchecked((byte)(0xef));
			case unchecked((byte)(0xef)):
				// http://www.utf8-chartable.de/unicode-utf8-table.pl?start=65024
				if (!CheckTruncatedIgnorableUTF8(raw, ptr, end, id)) {
					return false;
				}
				// U+FEFF 0xefbbbf ZERO WIDTH NO-BREAK SPACE
				if ((raw[ptr + 1] == unchecked((byte)(0xbb))) && (raw[ptr + 2] == unchecked((byte)(0xbf)))) {
					ignorable = true;
					ptr += 3;
					continue;
				}
				return false;
			default:
				if (g == path.Length) {
					return false;
				}
				if (ToLower(raw[ptr++]) != (sbyte)path[g++]) {
					return false;
				}
				break;
			}
		}
		if (g == path.Length && ignorable) {
			return true;
		}
		return false;
	}

	private bool IsMacHFSGit(byte[] raw, int ptr, int end, AnyObjectId id) {
		return IsMacHFSPath(raw, ptr, end, dotGit, id);
	}

	private bool IsMacHFSGitmodules(byte[] raw, int ptr, int end, AnyObjectId id) {
		return IsMacHFSPath(raw, ptr, end, dotGitmodules, id);
	}

	private bool CheckTruncatedIgnorableUTF8(byte[] raw, int ptr, int end, AnyObjectId id) {
		if ((ptr + 2) >= end) {
			Report(ObjectChecker.ErrorType.BadUtf8, id, MessageFormat.Format(JGitText.Get().corruptObjectInvalidNameInvalidUtf8, ToHexString(raw, ptr, end)));
			return false;
		}
		return true;
	}

	private static string ToHexString(byte[] raw, int ptr, int end) {
		StringBuilder b = new StringBuilder("0x");
		//$NON-NLS-1$
		for (int i = ptr; i < end; i++) {
			b.Append(Strings.Format("%02x", Byte.ValueOf(raw[i])));
		}
		//$NON-NLS-1$
		return b.ToString();
	}

	private void CheckNotWindowsDevice(byte[] raw, int ptr, int end, AnyObjectId id) {
		switch (ToLower(raw[ptr])) {
		case 'a':
			// AUX
			if (end - ptr >= 3 && ToLower(raw[ptr + 1]) == 'u' && ToLower(raw[ptr + 2]) == 'x' && (end - ptr == 3 || raw[ptr + 3] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, JGitText.Get().corruptObjectInvalidNameAux);
			}
			break;
		case 'c':
			// CON, COM[1-9]
			if (end - ptr >= 3 && ToLower(raw[ptr + 2]) == 'n' && ToLower(raw[ptr + 1]) == 'o' && (end - ptr == 3 || raw[ptr + 3] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, JGitText.Get().corruptObjectInvalidNameCon);
			}
			if (end - ptr >= 4 && ToLower(raw[ptr + 2]) == 'm' && ToLower(raw[ptr + 1]) == 'o' && IsPositiveDigit(raw[ptr + 3]) && (end - ptr == 4 || raw[ptr + 4] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, Strings.Format(JGitText.Get().corruptObjectInvalidNameCom, Character.ValueOf((unchecked((char)(sbyte)raw[ptr + 3])))));
			}
			break;
		case 'l':
			// LPT[1-9]
			if (end - ptr >= 4 && ToLower(raw[ptr + 1]) == 'p' && ToLower(raw[ptr + 2]) == 't' && IsPositiveDigit(raw[ptr + 3]) && (end - ptr == 4 || raw[ptr + 4] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, Strings.Format(JGitText.Get().corruptObjectInvalidNameLpt, Character.ValueOf((unchecked((char)(sbyte)raw[ptr + 3])))));
			}
			break;
		case 'n':
			// NUL
			if (end - ptr >= 3 && ToLower(raw[ptr + 1]) == 'u' && ToLower(raw[ptr + 2]) == 'l' && (end - ptr == 3 || raw[ptr + 3] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, JGitText.Get().corruptObjectInvalidNameNul);
			}
			break;
		case 'p':
			// PRN
			if (end - ptr >= 3 && ToLower(raw[ptr + 1]) == 'r' && ToLower(raw[ptr + 2]) == 'n' && (end - ptr == 3 || raw[ptr + 3] == '.')) {
				Report(ObjectChecker.ErrorType.Win32BadName, id, JGitText.Get().corruptObjectInvalidNamePrn);
			}
			break;
		}
	}

	private static bool IsInvalidOnWindows(byte c) {
		// Windows disallows "special" characters in a path component.
		switch (c) {
		case unchecked((byte)('"')):
		case unchecked((byte)('*')):
		case unchecked((byte)(':')):
		case unchecked((byte)('<')):
		case unchecked((byte)('>')):
		case unchecked((byte)('?')):
		case unchecked((byte)('\\')):
		case unchecked((byte)('|')):
			return true;
		}
		return 1 <= (sbyte)c && (sbyte)c <= 31;
	}

	private static bool IsGit(byte[] buf, int p) {
		return ToLower(buf[p]) == 'g' && ToLower(buf[p + 1]) == 'i' && ToLower(buf[p + 2]) == 't';
	}

	/// <summary>
	/// Check if the filename contained in buf[start:end] could be read as a
	/// .gitmodules file when checked out to the working directory.
	///
	/// This ought to be a simple comparison, but some filesystems have peculiar
	/// rules for normalizing filenames:
	///
	/// NTFS has backward-compatibility support for 8.3 synonyms of long file
	/// names (see
	/// https://web.archive.org/web/20160318181041/https://usn.pw/blog/gen/2015/06/09/filenames/
	/// for details). NTFS is also case-insensitive.
	///
	/// MacOS's HFS+ folds away ignorable Unicode characters in addition to case
	/// folding.
	/// </summary>
	/// <param name="buf">byte array to decode</param>
	/// <param name="start">position where a supposed filename is starting</param>
	/// <param name="end">position where a supposed filename is ending</param>
	/// <param name="id">object id for error reporting</param>
	/// <returns>true if the filename in buf could be a ".gitmodules" file</returns>
	/// <exception cref="CorruptObjectException">if an object is corrupt</exception>
	private bool IsGitmodules(byte[] buf, int start, int end, AnyObjectId id) {
		// Simple cases first.
		if (end - start < 8) {
			return false;
		}
		return (end - start == dotGitmodules.Length && RawParseUtils.Match(buf, start, dotGitmodules) != -1) || (macosx && IsMacHFSGitmodules(buf, start, end, id)) || (windows && IsNTFSGitmodules(buf, start, end));
	}

	private bool MatchLowerCase(byte[] b, int ptr, byte[] src) {
		if (ptr + src.Length > b.Length) {
			return false;
		}
		for (int i = 0; i < src.Length; i++, ptr++) {
			if (ToLower(b[ptr]) != (sbyte)src[i]) {
				return false;
			}
		}
		return true;
	}

	// .gitmodules, case-insensitive, or an 8.3 abbreviation of the same.
	private bool IsNTFSGitmodules(byte[] buf, int start, int end) {
		if (end - start == 11) {
			return MatchLowerCase(buf, start, dotGitmodules);
		}
		if (end - start != 8) {
			return false;
		}
		// "gitmod" or a prefix of "gi7eba", followed by...
		byte[] gitmod = new byte[] { unchecked((byte)('g')), unchecked((byte)('i')), unchecked((byte)('t')), unchecked((byte)('m')), unchecked((byte)('o')), unchecked((byte)('d')), unchecked((byte)('~')) };
		if (MatchLowerCase(buf, start, gitmod)) {
			start += 6;
		}
		else {
			byte[] gi7eba = new byte[] { unchecked((byte)('g')), unchecked((byte)('i')), unchecked((byte)('7')), unchecked((byte)('e')), unchecked((byte)('b')), unchecked((byte)('a')) };
			for (int i = 0; i < gi7eba.Length; i++, start++) {
				byte c = (byte)ToLower(buf[start]);
				if (c == '~') {
					break;
				}
				if (c != gi7eba[i]) {
					return false;
				}
			}
		}
		// ... ~ and a number
		if (end - start < 2) {
			return false;
		}
		if (buf[start] != '~') {
			return false;
		}
		start++;
		if ((sbyte)buf[start] < '1' || (sbyte)buf[start] > '9') {
			return false;
		}
		start++;
		for (; start != end; start++) {
			if ((sbyte)buf[start] < '0' || (sbyte)buf[start] > '9') {
				return false;
			}
		}
		return true;
	}

	private static bool IsGitTilde1(byte[] buf, int p, int end) {
		if (end - p != 5) {
			return false;
		}
		return ToLower(buf[p]) == 'g' && ToLower(buf[p + 1]) == 'i' && ToLower(buf[p + 2]) == 't' && buf[p + 3] == '~' && buf[p + 4] == '1';
	}

	private static bool IsNormalizedGit(byte[] raw, int ptr, int end) {
		if (IsGit(raw, ptr)) {
			int dots = 0;
			bool space = false;
			int p = end - 1;
			for (; (ptr + 2) < p; p--) {
				if (raw[p] == '.') {
					dots++;
				}
				else if (raw[p] == ' ') {
					space = true;
				}
				else {
					break;
				}
			}
			return p == ptr + 2 && (dots == 1 || space);
		}
		return false;
	}

	private bool Match(byte[] b, byte[] src) {
		int r = RawParseUtils.Match(b, bufPtr.value, src);
		if (r < 0) {
			return false;
		}
		bufPtr.value = r;
		return true;
	}

	private static char ToLower(byte b) {
		if ('A' <= (sbyte)b && (sbyte)b <= 'Z') {
			return (char)((sbyte)b + ('a' - 'A'));
		}
		return unchecked((char)(sbyte)b);
	}

	private static bool IsPositiveDigit(byte b) {
		return '1' <= (sbyte)b && (sbyte)b <= '9';
	}

	/// <summary>Create a new <see cref="IBlobObjectChecker"/>.</summary>
	/// <returns>new BlobObjectChecker or null if it's not provided.</returns>
	/// <remarks>Deprecated. use <see cref="ObjectChecker.NewBlobObjectChecker"/> instead</remarks>
	public virtual IBlobObjectChecker NewBlobObjectChecker() {
		return null;
	}

	/// <summary>
	/// Create a new <see cref="IBlobObjectChecker"/> for a blob of
	/// the given uncompressed size.
	/// </summary>
	/// <param name="size">
	/// uncompressed size of the blob in bytes, or <c>-1</c> if the
	///            size is not known in advance.
	/// </param>
	/// <returns>
	/// new BlobObjectChecker, or <c>null</c> if blob checking is not
	///         provided or should be skipped for this blob.
	/// </returns>
	/// <remarks>
	/// By default this delegates to <see cref="ObjectChecker.NewBlobObjectChecker"/> for
	/// backwards compatibility with subclasses that only override the no-arg
	/// method. Subclasses overriding this method should handle <c>-1</c> when
	/// the caller does not know the size in advance.
	/// </remarks>
	public virtual IBlobObjectChecker NewBlobObjectChecker(long size) {
		return NewBlobObjectChecker();
	}

	/// <summary>Check a blob for errors.</summary>
	/// <param name="raw">the blob data. The array is never modified.</param>
	/// <exception cref="CorruptObjectException">if any error was detected.</exception>
	/// <remarks>
	/// This may not be called from PackParser in some cases. Use
	/// <see cref="ObjectChecker.NewBlobObjectChecker"/> instead.
	/// </remarks>
	public virtual void CheckBlob(byte[] raw) {
		// We can always assume the blob is valid.
	}

	private string Normalize(byte[] raw, int ptr, int end) {
		string n = RawParseUtils.Decode(raw, ptr, end).ToLowerCase(Locale.US);
		return macosx ? Normalizer.Normalize(Strings.Chars(n), Normalizer.Form.NFC) : n;
	}

	/// <summary>
	/// Get the list of ".gitmodules" files found in the pack. For each, report
	/// its blob id (e.g. to validate its contents) and the tree where it was
	/// found (e.g. to check if it is in the root)
	/// </summary>
	/// <value>List of pairs of ids &lt;tree, blob&gt;.</value>
	public virtual List<GitmoduleEntry> Gitsubmodules => gitsubmodules;

	/// <summary>
	/// Reset the invocation-specific state from this instance. Specifically this
	/// clears the list of .gitmodules files encountered (see
	/// <see cref="ObjectChecker.Gitsubmodules"/>)
	///
	/// Configurations like errors to filter, skip lists or the specified O.S.
	/// (set via <see cref="ObjectChecker.SetSafeForMacOS"/> or
	/// <see cref="ObjectChecker.SetSafeForWindows"/>) are NOT cleared.
	/// </summary>
	public virtual void Reset() {
		gitsubmodules.Clear();
	}
}
