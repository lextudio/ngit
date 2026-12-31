/*
 * Copyright (C) 2008, Google Inc.
 * Copyright (C) 2008, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006, 2022, Shawn O. Pearce <spearce@spearce.org> and others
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
using RevObject = NGit.Revwalk.RevObject;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Misc. constants and helpers used throughout JGit.</summary>
public sealed class Constants {
	/// <summary>Hash function used natively by Git for all objects.</summary>
	[Sharpen.JavaName("HASH_FUNCTION")] private const string HashFunction = "SHA-1";

	/// <summary>A Git object hash is 160 bits, i.e. 20 bytes.</summary>
	/// <remarks>
	/// Changing this assumption is not going to be as easy as changing this
	/// declaration.
	/// </remarks>
	[Sharpen.JavaName("OBJECT_ID_LENGTH")] public const int ObjectIdLength = 20;

	/// <summary>
	/// A Git object can be expressed as a 40 character string of hexadecimal
	/// digits.
	/// </summary>
	/// <seealso cref="Constants.ObjectIdLength"/>
	[Sharpen.JavaName("OBJECT_ID_STRING_LENGTH")] public const int ObjectIdStringLength = ObjectIdLength * 2;

	/// <summary>
	/// The historic length of an abbreviated Git object hash string. Git 2.11
	/// changed this static number to a dynamically calculated one that scales
	/// as the repository grows.
	/// </summary>
	[Sharpen.JavaName("OBJECT_ID_ABBREV_STRING_LENGTH")] public const int ObjectIdAbbrevStringLength = 7;

	/// <summary>Special name for the "HEAD" symbolic-ref.</summary>
	[Sharpen.JavaName("HEAD")] public const string Head = "HEAD";

	/// <summary>Special name for the "FETCH_HEAD" symbolic-ref.</summary>
	[Sharpen.JavaName("FETCH_HEAD")] public const string FetchHead = "FETCH_HEAD";

	/// <summary>Text string that identifies an object as a commit.</summary>
	/// <remarks>
	/// Commits connect trees into a string of project histories, where each
	/// commit is an assertion that the best way to continue is to use this other
	/// tree (set of files).
	/// </remarks>
	[Sharpen.JavaName("TYPE_COMMIT")] public const string TypeCommit = "commit";

	/// <summary>Text string that identifies an object as a blob.</summary>
	/// <remarks>
	/// Blobs store whole file revisions. They are used for any user file, as
	/// well as for symlinks. Blobs form the bulk of any project's storage space.
	/// </remarks>
	[Sharpen.JavaName("TYPE_BLOB")] public const string TypeBlob = "blob";

	/// <summary>Text string that identifies an object as a tree.</summary>
	/// <remarks>
	/// Trees attach object ids (hashes) to names and file modes. The normal use
	/// for a tree is to store a version of a directory and its contents.
	/// </remarks>
	[Sharpen.JavaName("TYPE_TREE")] public const string TypeTree = "tree";

	/// <summary>Text string that identifies an object as an annotated tag.</summary>
	/// <remarks>
	/// Annotated tags store a pointer to any other object, and an additional
	/// message. It is most commonly used to record a stable release of the
	/// project.
	/// </remarks>
	[Sharpen.JavaName("TYPE_TAG")] public const string TypeTag = "tag";

	[Sharpen.JavaName("ENCODED_TYPE_COMMIT")] private static readonly byte[] EncodedTypeCommit;

	[Sharpen.JavaName("ENCODED_TYPE_BLOB")] private static readonly byte[] EncodedTypeBlob;

	[Sharpen.JavaName("ENCODED_TYPE_TREE")] private static readonly byte[] EncodedTypeTree;

	[Sharpen.JavaName("ENCODED_TYPE_TAG")] private static readonly byte[] EncodedTypeTag;

	/// <summary>An unknown or invalid object type code.</summary>
	[Sharpen.JavaName("OBJ_BAD")] public const int ObjBad = -1;

	/// <summary>In-pack object type: extended types.</summary>
	/// <remarks>
	/// This header code is reserved for future expansion. It is currently
	/// undefined/unsupported.
	/// </remarks>
	[Sharpen.JavaName("OBJ_EXT")] public const int ObjExt = 0;

	/// <summary>In-pack object type: commit.</summary>
	/// <seealso cref="Constants.TypeCommit"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a commit.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_COMMIT")] public const int ObjCommit = 1;

	/// <summary>In-pack object type: tree.</summary>
	/// <seealso cref="Constants.TypeBlob"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a tree.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_TREE")] public const int ObjTree = 2;

	/// <summary>In-pack object type: blob.</summary>
	/// <seealso cref="Constants.TypeBlob"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a blob.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_BLOB")] public const int ObjBlob = 3;

	/// <summary>In-pack object type: annotated tag.</summary>
	/// <seealso cref="Constants.TypeTag"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is an annotated tag.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_TAG")] public const int ObjTag = 4;

	/// <summary>In-pack object type: reserved for future use.</summary>
	[Sharpen.JavaName("OBJ_TYPE_5")] public const int ObjType5 = 5;

	/// <summary>In-pack object type: offset delta</summary>
	/// <remarks>
	/// <para>
	/// Objects stored with this type actually have a different type which must
	/// be obtained from their delta base object. Delta objects store only the
	/// changes needed to apply to the base object in order to recover the
	/// original object.
	/// </para><para>
	/// An offset delta uses a negative offset from the start of this object to
	/// refer to its delta base. The base object must exist in this packfile
	/// (even in the case of a thin pack).
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_OFS_DELTA")] public const int ObjOfsDelta = 6;

	/// <summary>In-pack object type: reference delta</summary>
	/// <remarks>
	/// <para>
	/// Objects stored with this type actually have a different type which must
	/// be obtained from their delta base object. Delta objects store only the
	/// changes needed to apply to the base object in order to recover the
	/// original object.
	/// </para><para>
	/// A reference delta uses a full object id (hash) to reference the delta
	/// base. The base object is allowed to be omitted from the packfile, but
	/// only in the case of a thin pack being transferred over the network.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	[Sharpen.JavaName("OBJ_REF_DELTA")] public const int ObjRefDelta = 7;

	/// <summary>
	/// Pack file signature that occurs at file header - identifies file as Git
	/// packfile formatted.
	/// </summary>
	/// <remarks>This constant is fixed and is defined by the Git packfile format.</remarks>
	[Sharpen.JavaName("PACK_SIGNATURE")] public static readonly byte[] PackSignature;

	/// <summary>Default main branch name</summary>
	[Sharpen.JavaName("MASTER")] public const string Master = "master";

	/// <summary>Default stash branch name</summary>
	[Sharpen.JavaName("STASH")] public const string Stash = "stash";

	/// <summary>Prefix for branch refs</summary>
	[Sharpen.JavaName("R_HEADS")] public const string RHeads = "refs/heads/";

	/// <summary>Prefix for remotes refs</summary>
	[Sharpen.JavaName("R_REMOTES")] public const string RRemotes = "refs/remotes/";

	/// <summary>Prefix for tag refs</summary>
	[Sharpen.JavaName("R_TAGS")] public const string RTags = "refs/tags/";

	/// <summary>Prefix for notes refs</summary>
	[Sharpen.JavaName("R_NOTES")] public const string RNotes = "refs/notes/";

	/// <summary>Standard notes ref</summary>
	[Sharpen.JavaName("R_NOTES_COMMITS")] public const string RNotesCommits = "refs/notes/commits";

	/// <summary>Prefix for any ref</summary>
	[Sharpen.JavaName("R_REFS")] public const string RRefs = "refs/";

	/// <summary>Standard stash ref</summary>
	[Sharpen.JavaName("R_STASH")] public const string RStash = "refs/stash";

	/// <summary>Logs folder name</summary>
	[Sharpen.JavaName("LOGS")] public const string Logs = "logs";

	/// <summary>Objects folder name</summary>
	[Sharpen.JavaName("OBJECTS")] public const string Objects = "objects";

	/// <summary>Reftable folder name</summary>
	[Sharpen.JavaName("REFTABLE")] public const string Reftable = "reftable";

	/// <summary>Reftable table list name.</summary>
	[Sharpen.JavaName("TABLES_LIST")] public const string TablesList = "tables.list";

	/// <summary>Info refs folder</summary>
	[Sharpen.JavaName("INFO_REFS")] public const string InfoRefs = "info/refs";

	/// <summary>Name of heads folder or file in refs.</summary>
	[Sharpen.JavaName("HEADS")] public const string Heads = "heads";

	/// <summary>Prefix for any log.</summary>
	[Sharpen.JavaName("L_LOGS")] public const string LLogs = "logs/";

	/// <summary>Info alternates file (goes under OBJECTS)</summary>
	[Sharpen.JavaName("INFO_ALTERNATES")] public const string InfoAlternates = "info/alternates";

	/// <summary>HTTP alternates file (goes under OBJECTS)</summary>
	[Sharpen.JavaName("INFO_HTTP_ALTERNATES")] public const string InfoHttpAlternates = "info/http-alternates";

	/// <summary>info commit-graph file (goes under OBJECTS)</summary>
	[Sharpen.JavaName("INFO_COMMIT_GRAPH")] public const string InfoCommitGraph = "info/commit-graph";

	/// <summary>Packed refs file</summary>
	[Sharpen.JavaName("PACKED_REFS")] public const string PackedRefs = "packed-refs";

	/// <summary>Excludes-file</summary>
	[Sharpen.JavaName("INFO_EXCLUDE")] public const string InfoExclude = "info/exclude";

	/// <summary>Attributes-override-file</summary>
	[Sharpen.JavaName("INFO_ATTRIBUTES")] public const string InfoAttributes = "info/attributes";

	/// <summary>The system property that contains the system user name</summary>
	[Sharpen.JavaName("OS_USER_DIR")] public const string OsUserDir = "user.dir";

	/// <summary>The system property that contains the system user name</summary>
	[Sharpen.JavaName("OS_USER_NAME_KEY")] public const string OsUserNameKey = "user.name";

	/// <summary>The environment variable that contains the author's name</summary>
	[Sharpen.JavaName("GIT_AUTHOR_NAME_KEY")] public const string GitAuthorNameKey = "GIT_AUTHOR_NAME";

	/// <summary>The environment variable that contains the author's email</summary>
	[Sharpen.JavaName("GIT_AUTHOR_EMAIL_KEY")] public const string GitAuthorEmailKey = "GIT_AUTHOR_EMAIL";

	/// <summary>The environment variable that contains the commiter's name</summary>
	[Sharpen.JavaName("GIT_COMMITTER_NAME_KEY")] public const string GitCommitterNameKey = "GIT_COMMITTER_NAME";

	/// <summary>The environment variable that contains the commiter's email</summary>
	[Sharpen.JavaName("GIT_COMMITTER_EMAIL_KEY")] public const string GitCommitterEmailKey = "GIT_COMMITTER_EMAIL";

	/// <summary>The environment variable that blocks use of the system config file</summary>
	[Sharpen.JavaName("GIT_CONFIG_NOSYSTEM_KEY")] public const string GitConfigNosystemKey = "GIT_CONFIG_NOSYSTEM";

	/// <summary>
	/// Environment variable selecting the default ref storage format for new
	/// repositories: <c>files</c> or <c>reftable</c>.
	/// </summary>
	[Sharpen.JavaName("GIT_DEFAULT_REF_FORMAT_KEY")] public const string GitDefaultRefFormatKey = "GIT_DEFAULT_REF_FORMAT";

	/// <summary>
	/// The key of the XDG_CONFIG_HOME directory defined in the
	/// <see href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	/// XDG Base Directory specification</see>.
	/// </summary>
	[Sharpen.JavaName("XDG_CONFIG_HOME")] public const string XdgConfigHome = "XDG_CONFIG_HOME";

	/// <summary>
	/// The key of the XDG_CACHE_HOME directory defined in the
	/// <see href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	/// XDG Base Directory specification</see>.
	/// </summary>
	[Sharpen.JavaName("XDG_CACHE_HOME")] public const string XdgCacheHome = "XDG_CACHE_HOME";

	/// <summary>
	/// The environment variable that limits how close to the root of the file
	/// systems JGit will traverse when looking for a repository root.
	/// </summary>
	[Sharpen.JavaName("GIT_CEILING_DIRECTORIES_KEY")] public const string GitCeilingDirectoriesKey = "GIT_CEILING_DIRECTORIES";

	/// <summary>
	/// The environment variable that tells us which directory is the ".git"
	/// directory
	/// </summary>
	[Sharpen.JavaName("GIT_DIR_KEY")] public const string GitDirKey = "GIT_DIR";

	/// <summary>
	/// The environment variable that tells us which directory is the common
	/// ".git" directory.
	/// </summary>
	[Sharpen.JavaName("GIT_COMMON_DIR_KEY")] public const string GitCommonDirKey = "GIT_COMMON_DIR";

	/// <summary>
	/// The environment variable that tells us which directory is the working
	/// directory.
	/// </summary>
	[Sharpen.JavaName("GIT_WORK_TREE_KEY")] public const string GitWorkTreeKey = "GIT_WORK_TREE";

	/// <summary>The environment variable that tells us which file holds the Git index.</summary>
	[Sharpen.JavaName("GIT_INDEX_FILE_KEY")] public const string GitIndexFileKey = "GIT_INDEX_FILE";

	/// <summary>The environment variable that tells us where objects are stored</summary>
	[Sharpen.JavaName("GIT_OBJECT_DIRECTORY_KEY")] public const string GitObjectDirectoryKey = "GIT_OBJECT_DIRECTORY";

	/// <summary>
	/// The environment variable that tells us where to look for objects, besides
	/// the default objects directory.
	/// </summary>
	[Sharpen.JavaName("GIT_ALTERNATE_OBJECT_DIRECTORIES_KEY")] public const string GitAlternateObjectDirectoriesKey = "GIT_ALTERNATE_OBJECT_DIRECTORIES";

	/// <summary>Default value for the user name if no other information is available</summary>
	[Sharpen.JavaName("UNKNOWN_USER_DEFAULT")] public const string UnknownUserDefault = "unknown-user";

	/// <summary>Beginning of the common "Signed-off-by: " commit message line</summary>
	[Sharpen.JavaName("SIGNED_OFF_BY_TAG")] public const string SignedOffByTag = "Signed-off-by: ";

	/// <summary>A gitignore file name</summary>
	[Sharpen.JavaName("GITIGNORE_FILENAME")] public const string GitignoreFilename = ".gitignore";

	/// <summary>Default remote name used by clone, push and fetch operations</summary>
	[Sharpen.JavaName("DEFAULT_REMOTE_NAME")] public const string DefaultRemoteName = "origin";

	/// <summary>Default name for the Git repository directory</summary>
	[Sharpen.JavaName("DOT_GIT")] public const string DotGit = ".git";

	/// <summary>Default name for the Git repository configuration</summary>
	[Sharpen.JavaName("CONFIG")] public const string Config = "config";

	/// <summary>A bare repository typically ends with this string</summary>
	[Sharpen.JavaName("DOT_GIT_EXT")] public const string DotGitExt = ".git";

	/// <summary>The default extension for local bundle files</summary>
	[Sharpen.JavaName("DOT_BUNDLE_EXT")] public const string DotBundleExt = ".bundle";

	/// <summary>Name of the attributes file</summary>
	[Sharpen.JavaName("DOT_GIT_ATTRIBUTES")] public const string DotGitAttributes = ".gitattributes";

	/// <summary>Key for filters in .gitattributes</summary>
	[Sharpen.JavaName("ATTR_FILTER")] public const string AttrFilter = "filter";

	/// <summary>clean command name, used to call filter driver</summary>
	[Sharpen.JavaName("ATTR_FILTER_TYPE_CLEAN")] public const string AttrFilterTypeClean = "clean";

	/// <summary>smudge command name, used to call filter driver</summary>
	[Sharpen.JavaName("ATTR_FILTER_TYPE_SMUDGE")] public const string AttrFilterTypeSmudge = "smudge";

	/// <summary>Builtin filter commands start with this prefix</summary>
	[Sharpen.JavaName("BUILTIN_FILTER_PREFIX")] public const string BuiltinFilterPrefix = "jgit://builtin/";

	/// <summary>Name of the ignore file</summary>
	[Sharpen.JavaName("DOT_GIT_IGNORE")] public const string DotGitIgnore = ".gitignore";

	/// <summary>Name of the submodules file</summary>
	[Sharpen.JavaName("DOT_GIT_MODULES")] public const string DotGitModules = ".gitmodules";

	/// <summary>Name of the .git/shallow file</summary>
	[Sharpen.JavaName("SHALLOW")] public const string Shallow = "shallow";

	/// <summary>Prefix of the first line in a ".git" file</summary>
	[Sharpen.JavaName("GITDIR")] public const string Gitdir = "gitdir: ";

	/// <summary>
	/// Name of the file (inside gitDir) that references the worktree's .git
	/// file (opposite link).
	///
	/// .git/worktrees/&lt;worktree-name&gt;/gitdir
	///
	/// A text file containing the absolute path back to the .git file that
	/// points here. This file is used to verify if the linked repository has been
	/// manually removed in which case this directory is no longer needed.
	/// The modification time (mtime) of this file should be updated each time
	/// the linked repository is accessed.
	/// </summary>
	[Sharpen.JavaName("GITDIR_FILE")] public const string GitdirFile = "gitdir";

	/// <summary>
	/// Name of the file (inside gitDir) that has reference to $GIT_COMMON_DIR.
	///
	/// .git/worktrees/&lt;worktree-name&gt;/commondir
	///
	/// If this file exists, $GIT_COMMON_DIR will be set to the path specified in
	/// this file unless it is explicitly set. If the specified path is relative,
	/// it is relative to $GIT_DIR. The repository with commondir is incomplete
	/// without the repository pointed by "commondir".
	/// </summary>
	[Sharpen.JavaName("COMMONDIR_FILE")] public const string CommondirFile = "commondir";

	/// <summary>Name of the folder (inside gitDir) where submodules are stored</summary>
	[Sharpen.JavaName("MODULES")] public const string Modules = "modules";

	/// <summary>Name of the folder (inside gitDir) where the hooks are stored.</summary>
	[Sharpen.JavaName("HOOKS")] public const string Hooks = "hooks";

	/// <summary>Merge attribute.</summary>
	[Sharpen.JavaName("ATTR_MERGE")] public const string AttrMerge = "merge";

	//$NON-NLS-1$
	/// <summary>Diff attribute.</summary>
	[Sharpen.JavaName("ATTR_DIFF")] public const string AttrDiff = "diff";

	//$NON-NLS-1$
	/// <summary>Binary value for custom merger.</summary>
	[Sharpen.JavaName("ATTR_BUILTIN_BINARY_MERGER")] public const string AttrBuiltinBinaryMerger = "binary";

	//$NON-NLS-1$
	/// <summary>Prefix of a GPG signature.</summary>
	[Sharpen.JavaName("GPG_SIGNATURE_PREFIX")] public const string GpgSignaturePrefix = "-----BEGIN PGP SIGNATURE-----";

	//$NON-NLS-1$
	/// <summary>Prefix of a CMS signature (X.509, S/MIME).</summary>
	[Sharpen.JavaName("CMS_SIGNATURE_PREFIX")] public const string CmsSignaturePrefix = "-----BEGIN SIGNED MESSAGE-----";

	//$NON-NLS-1$
	/// <summary>Prefix of an SSH signature.</summary>
	[Sharpen.JavaName("SSH_SIGNATURE_PREFIX")] public const string SshSignaturePrefix = "-----BEGIN SSH SIGNATURE-----";

	//$NON-NLS-1$
	/// <summary>Union built-in merge driver</summary>
	[Sharpen.JavaName("ATTR_BUILTIN_UNION_MERGE_DRIVER")] public const string AttrBuiltinUnionMergeDriver = "union";

	//$NON-NLS-1$
	/// <summary>Create a new digest function for objects.</summary>
	/// <returns>a new digest object.</returns>
	/// <exception cref="System.Exception">
	/// this Java virtual machine does not support the required hash
	///             function. Very unlikely given that JGit uses a hash function
	///             that is in the Java reference specification.
	/// </exception>
	public static MessageDigest NewMessageDigest() {
		try {
			return MessageDigest.GetInstance(HashFunction);
		}
		catch (NoSuchAlgorithmException nsae) {
			throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().requiredHashFunctionNotAvailable, HashFunction), nsae);
		}
	}

	/// <summary>Convert an OBJ_* type constant to a TYPE_* type constant.</summary>
	/// <param name="typeCode">the type code, from a pack representation.</param>
	/// <returns>the canonical string name of this type.</returns>
	public static string TypeString(int typeCode) {
		switch (typeCode) {
		case ObjCommit:
			return TypeCommit;
		case ObjTree:
			return TypeTree;
		case ObjBlob:
			return TypeBlob;
		case ObjTag:
			return TypeTag;
		default:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().badObjectType, Integer.ValueOf(typeCode)));
		}
	}

	/// <summary>Convert an OBJ_* type constant to an ASCII encoded string constant.</summary>
	/// <param name="typeCode">the type code, from a pack representation.</param>
	/// <returns>the canonical ASCII encoded name of this type.</returns>
	/// <remarks>
	/// The ASCII encoded string is often the canonical representation of
	/// the type within a loose object header, or within a tag header.
	/// </remarks>
	public static byte[] EncodedTypeString(int typeCode) {
		switch (typeCode) {
		case ObjCommit:
			return EncodedTypeCommit;
		case ObjTree:
			return EncodedTypeTree;
		case ObjBlob:
			return EncodedTypeBlob;
		case ObjTag:
			return EncodedTypeTag;
		default:
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().badObjectType, Integer.ValueOf(typeCode)));
		}
	}

	/// <summary>Parse an encoded type string into a type constant.</summary>
	/// <param name="id">
	/// object id this type string came from; may be null if that is
	///            not known at the time the parse is occurring.
	/// </param>
	/// <param name="typeString">string version of the type code.</param>
	/// <param name="endMark">
	/// character immediately following the type string. Usually ' '
	///            (space) or '\n' (line feed).
	/// </param>
	/// <param name="offset">
	/// position within <c>typeString</c> where the parse
	///            should start. Updated with the new position (just past
	///            <c>endMark</c> when the parse is successful.
	/// </param>
	/// <returns>
	/// a type code constant (one of <see cref="Constants.ObjBlob"/>,
	///         <see cref="Constants.ObjCommit"/>, <see cref="Constants.ObjTag"/>, <see cref="Constants.ObjTree"/>.
	/// </returns>
	/// <exception cref="CorruptObjectException">there is no valid type identified by <c>typeString</c>.</exception>
	public static int DecodeTypeString(AnyObjectId id, byte[] typeString, byte endMark, MutableInteger offset) {
		try {
			int position = offset.value;
			switch (typeString[position]) {
			case unchecked((byte)('b')):
				if (typeString[position + 1] != 'l' || typeString[position + 2] != 'o' || typeString[position + 3] != 'b' || typeString[position + 4] != endMark) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
				}
				offset.value = position + 5;
				return ObjBlob;
			case unchecked((byte)('c')):
				if (typeString[position + 1] != 'o' || typeString[position + 2] != 'm' || typeString[position + 3] != 'm' || typeString[position + 4] != 'i' || typeString[position + 5] != 't' || typeString[position + 6] != endMark) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
				}
				offset.value = position + 7;
				return ObjCommit;
			case unchecked((byte)('t')):
				switch (typeString[position + 1]) {
				case unchecked((byte)('a')):
					if (typeString[position + 2] != 'g' || typeString[position + 3] != endMark) {
						throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
					}
					offset.value = position + 4;
					return ObjTag;
				case unchecked((byte)('r')):
					if (typeString[position + 2] != 'e' || typeString[position + 3] != 'e' || typeString[position + 4] != endMark) {
						throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
					}
					offset.value = position + 5;
					return ObjTree;
				default:
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
				}
				goto default;
			default:
				throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
			}
		}
		catch (System.IndexOutOfRangeException bad) {
			CorruptObjectException coe = new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
			coe.InitCause(bad);
			throw coe;
		}
	}

	/// <summary>Convert an integer into its decimal representation.</summary>
	/// <param name="s">the integer to convert.</param>
	/// <returns>
	/// a decimal representation of the input integer. The returned array
	///         is the smallest array that will hold the value.
	/// </returns>
	public static byte[] EncodeASCII(long s) {
		return EncodeASCII(Long.ToString(s));
	}

	/// <summary>Convert a string to US-ASCII encoding.</summary>
	/// <param name="s">
	/// the string to convert. Must not contain any characters over
	///            127 (outside of 7-bit ASCII).
	/// </param>
	/// <returns>
	/// a byte array of the same length as the input string, holding the
	///         same characters, in the same order.
	/// </returns>
	/// <exception cref="System.ArgumentException">
	/// the input string contains one or more characters outside of
	///             the 7-bit ASCII character space.
	/// </exception>
	public static byte[] EncodeASCII(string s) {
		try {
			CharsetEncoder encoder = StandardCharsets.US_ASCII.NewEncoder().OnUnmappableCharacter(CodingErrorAction.REPORT).OnMalformedInput(CodingErrorAction.REPORT);
			return encoder.Encode(CharBuffer.Wrap(Strings.Chars(s))).Array();
		}
		catch (CharacterCodingException e) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().notASCIIString, s), e);
		}
	}

	/// <summary>Convert a string to a byte array in the standard character encoding UTF8.</summary>
	/// <param name="str">the string to convert. May contain any Unicode characters.</param>
	/// <returns>
	/// a byte array representing the requested string, encoded using the
	///         default character encoding (UTF-8).
	/// </returns>
	public static byte[] Encode(string str) {
		return str.GetBytes(StandardCharsets.UTF_8);
	}

	/// <summary>name of the file containing the commit msg for a merge commit</summary>
	[Sharpen.JavaName("MERGE_MSG")] public const string MergeMsg = "MERGE_MSG";

	/// <summary>name of the file containing the IDs of the parents of a merge commit</summary>
	[Sharpen.JavaName("MERGE_HEAD")] public const string MergeHead = "MERGE_HEAD";

	/// <summary>name of the file containing the ID of a cherry pick commit in case of conflicts</summary>
	[Sharpen.JavaName("CHERRY_PICK_HEAD")] public const string CherryPickHead = "CHERRY_PICK_HEAD";

	/// <summary>name of the file containing the commit msg for a squash commit</summary>
	[Sharpen.JavaName("SQUASH_MSG")] public const string SquashMsg = "SQUASH_MSG";

	/// <summary>name of the file containing the ID of a revert commit in case of conflicts</summary>
	[Sharpen.JavaName("REVERT_HEAD")] public const string RevertHead = "REVERT_HEAD";

	/// <summary>
	/// name of the ref ORIG_HEAD used by certain commands to store the original
	/// value of HEAD
	/// </summary>
	[Sharpen.JavaName("ORIG_HEAD")] public const string OrigHead = "ORIG_HEAD";

	/// <summary>
	/// Name of the file in which git commands and hooks store and read the
	/// message prepared for the upcoming commit.
	/// </summary>
	[Sharpen.JavaName("COMMIT_EDITMSG")] public const string CommitEditmsg = "COMMIT_EDITMSG";

	/// <summary>Well-known object ID for the empty blob.</summary>
	[Sharpen.JavaName("EMPTY_BLOB_ID")] public static readonly ObjectId EmptyBlobId;

	/// <summary>Well-known object ID for the empty tree.</summary>
	[Sharpen.JavaName("EMPTY_TREE_ID")] public static readonly ObjectId EmptyTreeId;

	/// <summary>Suffix of lock file name</summary>
	[Sharpen.JavaName("LOCK_SUFFIX")] public const string LockSuffix = ".lock";

	//$NON-NLS-1$
	/// <summary>Depth used to unshallow a repository</summary>
	[Sharpen.JavaName("INFINITE_DEPTH")] public const int InfiniteDepth = 0x7fffffff;

	/// <summary>
	/// We use () as generation number for commits not in the
	/// commit-graph file.
	/// </summary>
	[Sharpen.JavaName("COMMIT_GENERATION_UNKNOWN")] public const int CommitGenerationUnknown = Integer.MAX_VALUE;

	/// <summary>
	/// If a commit-graph file was written by a version of Git that did not
	/// compute generation numbers, then those commits will have generation
	/// number represented by ().
	/// </summary>
	[Sharpen.JavaName("COMMIT_GENERATION_NOT_COMPUTED")] public const int CommitGenerationNotComputed = 0;

	/// <summary>Name of the .git/objects/packs/multi-pack-index file.</summary>
	[Sharpen.JavaName("MIDX_FILE")] public const string MidxFile = "multi-pack-index";

	private Constants() {
		// Hide the default constructor
	}

	static Constants() {
		EncodedTypeCommit = EncodeASCII(TypeCommit);
		EncodedTypeBlob = EncodeASCII(TypeBlob);
		EncodedTypeTree = EncodeASCII(TypeTree);
		EncodedTypeTag = EncodeASCII(TypeTag);
		PackSignature = new byte[] { unchecked((byte)('P')), unchecked((byte)('A')), unchecked((byte)('C')), unchecked((byte)('K')) };
		{
			if (ObjectIdLength != NewMessageDigest().GetDigestLength()) {
				throw new LinkageError(JGitText.Get().incorrectOBJECT_ID_LENGTH);
			}
		}
		EmptyBlobId = ObjectId.FromString("e69de29bb2d1d6434b8b29ae775ad8c2e48c5391");
		EmptyTreeId = ObjectId.FromString("4b825dc642cb6eb9a060e54bf8d69288fbee4904");
	}
}

/// <summary>The constants OBJ_* of Java.</summary>
public enum GitObjectType {
	/// <summary>OBJ_BAD</summary>
	Bad = -1,
	/// <summary>OBJ_EXT</summary>
	Ext = 0,
	/// <summary>OBJ_COMMIT</summary>
	Commit = 1,
	/// <summary>OBJ_TREE</summary>
	Tree = 2,
	/// <summary>OBJ_BLOB</summary>
	Blob = 3,
	/// <summary>OBJ_TAG</summary>
	Tag = 4,
	/// <summary>OBJ_TYPE_5</summary>
	Type5 = 5,
	/// <summary>OBJ_OFS_DELTA</summary>
	OfsDelta = 6,
	/// <summary>OBJ_REF_DELTA</summary>
	RefDelta = 7,
}

public static class GitObjectTypeExtensions {
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId Insert(this ObjectInserter self, GitObjectType type, byte[] data) => self.Insert((int)type, data);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId Insert(this ObjectInserter self, GitObjectType type, byte[] data, int off, int len) => self.Insert((int)type, data, off, len);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId Insert(this ObjectInserter self, GitObjectType objectType, long length, InputStream @in) => self.Insert((int)objectType, length, @in);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId IdFor(this ObjectInserter self, GitObjectType type, byte[] data) => self.IdFor((int)type, data);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId IdFor(this ObjectInserter self, GitObjectType type, byte[] data, int off, int len) => self.IdFor((int)type, data, off, len);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectId IdFor(this ObjectInserter self, GitObjectType objectType, long length, InputStream @in) => self.IdFor((int)objectType, length, @in);
	/// <summary>As the method that takes the number.</summary>
	public static ObjectLoader Open(this ObjectReader self, AnyObjectId objectId, GitObjectType typeHint) => self.Open(objectId, (int)typeHint);
	/// <summary>As the method that takes the number.</summary>
	public static RevObject LookupAny(this RevWalk self, AnyObjectId id, GitObjectType type) => self.LookupAny(id, (int)type);
}
