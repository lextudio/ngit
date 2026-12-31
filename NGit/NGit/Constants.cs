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

/// <summary>Misc. constants and helpers used throughout JGit.</summary>
public sealed class Constants {
	/// <summary>Hash function used natively by Git for all objects.</summary>
	private const string HASH_FUNCTION = "SHA-1";

	/// <summary>A Git object hash is 160 bits, i.e. 20 bytes.</summary>
	/// <remarks>
	/// Changing this assumption is not going to be as easy as changing this
	/// declaration.
	/// </remarks>
	public const int OBJECT_ID_LENGTH = 20;

	/// <summary>
	/// A Git object can be expressed as a 40 character string of hexadecimal
	/// digits.
	/// </summary>
	/// <seealso cref="Constants.OBJECT_ID_LENGTH"/>
	public const int OBJECT_ID_STRING_LENGTH = OBJECT_ID_LENGTH * 2;

	/// <summary>
	/// The historic length of an abbreviated Git object hash string. Git 2.11
	/// changed this static number to a dynamically calculated one that scales
	/// as the repository grows.
	/// </summary>
	public const int OBJECT_ID_ABBREV_STRING_LENGTH = 7;

	/// <summary>Special name for the "HEAD" symbolic-ref.</summary>
	public const string HEAD = "HEAD";

	/// <summary>Special name for the "FETCH_HEAD" symbolic-ref.</summary>
	public const string FETCH_HEAD = "FETCH_HEAD";

	/// <summary>Text string that identifies an object as a commit.</summary>
	/// <remarks>
	/// Commits connect trees into a string of project histories, where each
	/// commit is an assertion that the best way to continue is to use this other
	/// tree (set of files).
	/// </remarks>
	public const string TYPE_COMMIT = "commit";

	/// <summary>Text string that identifies an object as a blob.</summary>
	/// <remarks>
	/// Blobs store whole file revisions. They are used for any user file, as
	/// well as for symlinks. Blobs form the bulk of any project's storage space.
	/// </remarks>
	public const string TYPE_BLOB = "blob";

	/// <summary>Text string that identifies an object as a tree.</summary>
	/// <remarks>
	/// Trees attach object ids (hashes) to names and file modes. The normal use
	/// for a tree is to store a version of a directory and its contents.
	/// </remarks>
	public const string TYPE_TREE = "tree";

	/// <summary>Text string that identifies an object as an annotated tag.</summary>
	/// <remarks>
	/// Annotated tags store a pointer to any other object, and an additional
	/// message. It is most commonly used to record a stable release of the
	/// project.
	/// </remarks>
	public const string TYPE_TAG = "tag";

	private static readonly byte[] ENCODED_TYPE_COMMIT;

	private static readonly byte[] ENCODED_TYPE_BLOB;

	private static readonly byte[] ENCODED_TYPE_TREE;

	private static readonly byte[] ENCODED_TYPE_TAG;

	/// <summary>An unknown or invalid object type code.</summary>
	public const int OBJ_BAD = -1;

	/// <summary>In-pack object type: extended types.</summary>
	/// <remarks>
	/// This header code is reserved for future expansion. It is currently
	/// undefined/unsupported.
	/// </remarks>
	public const int OBJ_EXT = 0;

	/// <summary>In-pack object type: commit.</summary>
	/// <seealso cref="Constants.TYPE_COMMIT"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a commit.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	public const int OBJ_COMMIT = 1;

	/// <summary>In-pack object type: tree.</summary>
	/// <seealso cref="Constants.TYPE_BLOB"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a tree.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	public const int OBJ_TREE = 2;

	/// <summary>In-pack object type: blob.</summary>
	/// <seealso cref="Constants.TYPE_BLOB"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is a blob.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	public const int OBJ_BLOB = 3;

	/// <summary>In-pack object type: annotated tag.</summary>
	/// <seealso cref="Constants.TYPE_TAG"/>
	/// <remarks>
	/// <para>
	/// Indicates the associated object is an annotated tag.
	/// </para><para>
	/// This constant is fixed and is defined by the Git packfile format.</para>
	/// </remarks>
	public const int OBJ_TAG = 4;

	/// <summary>In-pack object type: reserved for future use.</summary>
	public const int OBJ_TYPE_5 = 5;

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
	public const int OBJ_OFS_DELTA = 6;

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
	public const int OBJ_REF_DELTA = 7;

	/// <summary>
	/// Pack file signature that occurs at file header - identifies file as Git
	/// packfile formatted.
	/// </summary>
	/// <remarks>This constant is fixed and is defined by the Git packfile format.</remarks>
	public static readonly byte[] PACK_SIGNATURE;

	/// <summary>Default main branch name</summary>
	public const string MASTER = "master";

	/// <summary>Default stash branch name</summary>
	public const string STASH = "stash";

	/// <summary>Prefix for branch refs</summary>
	public const string R_HEADS = "refs/heads/";

	/// <summary>Prefix for remotes refs</summary>
	public const string R_REMOTES = "refs/remotes/";

	/// <summary>Prefix for tag refs</summary>
	public const string R_TAGS = "refs/tags/";

	/// <summary>Prefix for notes refs</summary>
	public const string R_NOTES = "refs/notes/";

	/// <summary>Standard notes ref</summary>
	public const string R_NOTES_COMMITS = "refs/notes/commits";

	/// <summary>Prefix for any ref</summary>
	public const string R_REFS = "refs/";

	/// <summary>Standard stash ref</summary>
	public const string R_STASH = "refs/stash";

	/// <summary>Logs folder name</summary>
	public const string LOGS = "logs";

	/// <summary>Objects folder name</summary>
	public const string OBJECTS = "objects";

	/// <summary>Reftable folder name</summary>
	public const string REFTABLE = "reftable";

	/// <summary>Reftable table list name.</summary>
	public const string TABLES_LIST = "tables.list";

	/// <summary>Info refs folder</summary>
	public const string INFO_REFS = "info/refs";

	/// <summary>Name of heads folder or file in refs.</summary>
	public const string HEADS = "heads";

	/// <summary>Prefix for any log.</summary>
	public const string L_LOGS = "logs/";

	/// <summary>Info alternates file (goes under OBJECTS)</summary>
	public const string INFO_ALTERNATES = "info/alternates";

	/// <summary>HTTP alternates file (goes under OBJECTS)</summary>
	public const string INFO_HTTP_ALTERNATES = "info/http-alternates";

	/// <summary>info commit-graph file (goes under OBJECTS)</summary>
	public const string INFO_COMMIT_GRAPH = "info/commit-graph";

	/// <summary>Packed refs file</summary>
	public const string PACKED_REFS = "packed-refs";

	/// <summary>Excludes-file</summary>
	public const string INFO_EXCLUDE = "info/exclude";

	/// <summary>Attributes-override-file</summary>
	public const string INFO_ATTRIBUTES = "info/attributes";

	/// <summary>The system property that contains the system user name</summary>
	public const string OS_USER_DIR = "user.dir";

	/// <summary>The system property that contains the system user name</summary>
	public const string OS_USER_NAME_KEY = "user.name";

	/// <summary>The environment variable that contains the author's name</summary>
	public const string GIT_AUTHOR_NAME_KEY = "GIT_AUTHOR_NAME";

	/// <summary>The environment variable that contains the author's email</summary>
	public const string GIT_AUTHOR_EMAIL_KEY = "GIT_AUTHOR_EMAIL";

	/// <summary>The environment variable that contains the commiter's name</summary>
	public const string GIT_COMMITTER_NAME_KEY = "GIT_COMMITTER_NAME";

	/// <summary>The environment variable that contains the commiter's email</summary>
	public const string GIT_COMMITTER_EMAIL_KEY = "GIT_COMMITTER_EMAIL";

	/// <summary>The environment variable that blocks use of the system config file</summary>
	public const string GIT_CONFIG_NOSYSTEM_KEY = "GIT_CONFIG_NOSYSTEM";

	/// <summary>
	/// Environment variable selecting the default ref storage format for new
	/// repositories: <c>files</c> or <c>reftable</c>.
	/// </summary>
	public const string GIT_DEFAULT_REF_FORMAT_KEY = "GIT_DEFAULT_REF_FORMAT";

	/// <summary>
	/// The key of the XDG_CONFIG_HOME directory defined in the
	/// <see href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	/// XDG Base Directory specification</see>.
	/// </summary>
	public const string XDG_CONFIG_HOME = "XDG_CONFIG_HOME";

	/// <summary>
	/// The key of the XDG_CACHE_HOME directory defined in the
	/// <see href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	/// XDG Base Directory specification</see>.
	/// </summary>
	public const string XDG_CACHE_HOME = "XDG_CACHE_HOME";

	/// <summary>
	/// The environment variable that limits how close to the root of the file
	/// systems JGit will traverse when looking for a repository root.
	/// </summary>
	public const string GIT_CEILING_DIRECTORIES_KEY = "GIT_CEILING_DIRECTORIES";

	/// <summary>
	/// The environment variable that tells us which directory is the ".git"
	/// directory
	/// </summary>
	public const string GIT_DIR_KEY = "GIT_DIR";

	/// <summary>
	/// The environment variable that tells us which directory is the common
	/// ".git" directory.
	/// </summary>
	public const string GIT_COMMON_DIR_KEY = "GIT_COMMON_DIR";

	/// <summary>
	/// The environment variable that tells us which directory is the working
	/// directory.
	/// </summary>
	public const string GIT_WORK_TREE_KEY = "GIT_WORK_TREE";

	/// <summary>The environment variable that tells us which file holds the Git index.</summary>
	public const string GIT_INDEX_FILE_KEY = "GIT_INDEX_FILE";

	/// <summary>The environment variable that tells us where objects are stored</summary>
	public const string GIT_OBJECT_DIRECTORY_KEY = "GIT_OBJECT_DIRECTORY";

	/// <summary>
	/// The environment variable that tells us where to look for objects, besides
	/// the default objects directory.
	/// </summary>
	public const string GIT_ALTERNATE_OBJECT_DIRECTORIES_KEY = "GIT_ALTERNATE_OBJECT_DIRECTORIES";

	/// <summary>Default value for the user name if no other information is available</summary>
	public const string UNKNOWN_USER_DEFAULT = "unknown-user";

	/// <summary>Beginning of the common "Signed-off-by: " commit message line</summary>
	public const string SIGNED_OFF_BY_TAG = "Signed-off-by: ";

	/// <summary>A gitignore file name</summary>
	public const string GITIGNORE_FILENAME = ".gitignore";

	/// <summary>Default remote name used by clone, push and fetch operations</summary>
	public const string DEFAULT_REMOTE_NAME = "origin";

	/// <summary>Default name for the Git repository directory</summary>
	public const string DOT_GIT = ".git";

	/// <summary>Default name for the Git repository configuration</summary>
	public const string CONFIG = "config";

	/// <summary>A bare repository typically ends with this string</summary>
	public const string DOT_GIT_EXT = ".git";

	/// <summary>The default extension for local bundle files</summary>
	public const string DOT_BUNDLE_EXT = ".bundle";

	/// <summary>Name of the attributes file</summary>
	public const string DOT_GIT_ATTRIBUTES = ".gitattributes";

	/// <summary>Key for filters in .gitattributes</summary>
	public const string ATTR_FILTER = "filter";

	/// <summary>clean command name, used to call filter driver</summary>
	public const string ATTR_FILTER_TYPE_CLEAN = "clean";

	/// <summary>smudge command name, used to call filter driver</summary>
	public const string ATTR_FILTER_TYPE_SMUDGE = "smudge";

	/// <summary>Builtin filter commands start with this prefix</summary>
	public const string BUILTIN_FILTER_PREFIX = "jgit://builtin/";

	/// <summary>Name of the ignore file</summary>
	public const string DOT_GIT_IGNORE = ".gitignore";

	/// <summary>Name of the submodules file</summary>
	public const string DOT_GIT_MODULES = ".gitmodules";

	/// <summary>Name of the .git/shallow file</summary>
	public const string SHALLOW = "shallow";

	/// <summary>Prefix of the first line in a ".git" file</summary>
	public const string GITDIR = "gitdir: ";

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
	public const string GITDIR_FILE = "gitdir";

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
	public const string COMMONDIR_FILE = "commondir";

	/// <summary>Name of the folder (inside gitDir) where submodules are stored</summary>
	public const string MODULES = "modules";

	/// <summary>Name of the folder (inside gitDir) where the hooks are stored.</summary>
	public const string HOOKS = "hooks";

	/// <summary>Merge attribute.</summary>
	public const string ATTR_MERGE = "merge";

	//$NON-NLS-1$
	/// <summary>Diff attribute.</summary>
	public const string ATTR_DIFF = "diff";

	//$NON-NLS-1$
	/// <summary>Binary value for custom merger.</summary>
	public const string ATTR_BUILTIN_BINARY_MERGER = "binary";

	//$NON-NLS-1$
	/// <summary>Prefix of a GPG signature.</summary>
	public const string GPG_SIGNATURE_PREFIX = "-----BEGIN PGP SIGNATURE-----";

	//$NON-NLS-1$
	/// <summary>Prefix of a CMS signature (X.509, S/MIME).</summary>
	public const string CMS_SIGNATURE_PREFIX = "-----BEGIN SIGNED MESSAGE-----";

	//$NON-NLS-1$
	/// <summary>Prefix of an SSH signature.</summary>
	public const string SSH_SIGNATURE_PREFIX = "-----BEGIN SSH SIGNATURE-----";

	//$NON-NLS-1$
	/// <summary>Union built-in merge driver</summary>
	public const string ATTR_BUILTIN_UNION_MERGE_DRIVER = "union";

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
			return MessageDigest.GetInstance(HASH_FUNCTION);
		}
		catch (NoSuchAlgorithmException nsae) {
			throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().requiredHashFunctionNotAvailable, HASH_FUNCTION), nsae);
		}
	}

	/// <summary>Convert an OBJ_* type constant to a TYPE_* type constant.</summary>
	/// <param name="typeCode">the type code, from a pack representation.</param>
	/// <returns>the canonical string name of this type.</returns>
	public static string TypeString(int typeCode) {
		switch (typeCode) {
		case OBJ_COMMIT:
			return TYPE_COMMIT;
		case OBJ_TREE:
			return TYPE_TREE;
		case OBJ_BLOB:
			return TYPE_BLOB;
		case OBJ_TAG:
			return TYPE_TAG;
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
		case OBJ_COMMIT:
			return ENCODED_TYPE_COMMIT;
		case OBJ_TREE:
			return ENCODED_TYPE_TREE;
		case OBJ_BLOB:
			return ENCODED_TYPE_BLOB;
		case OBJ_TAG:
			return ENCODED_TYPE_TAG;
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
	/// a type code constant (one of <see cref="Constants.OBJ_BLOB"/>,
	///         <see cref="Constants.OBJ_COMMIT"/>, <see cref="Constants.OBJ_TAG"/>, <see cref="Constants.OBJ_TREE"/>.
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
				return OBJ_BLOB;
			case unchecked((byte)('c')):
				if (typeString[position + 1] != 'o' || typeString[position + 2] != 'm' || typeString[position + 3] != 'm' || typeString[position + 4] != 'i' || typeString[position + 5] != 't' || typeString[position + 6] != endMark) {
					throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
				}
				offset.value = position + 7;
				return OBJ_COMMIT;
			case unchecked((byte)('t')):
				switch (typeString[position + 1]) {
				case unchecked((byte)('a')):
					if (typeString[position + 2] != 'g' || typeString[position + 3] != endMark) {
						throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
					}
					offset.value = position + 4;
					return OBJ_TAG;
				case unchecked((byte)('r')):
					if (typeString[position + 2] != 'e' || typeString[position + 3] != 'e' || typeString[position + 4] != endMark) {
						throw new CorruptObjectException(id, JGitText.Get().corruptObjectInvalidType);
					}
					offset.value = position + 5;
					return OBJ_TREE;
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
	public const string MERGE_MSG = "MERGE_MSG";

	/// <summary>name of the file containing the IDs of the parents of a merge commit</summary>
	public const string MERGE_HEAD = "MERGE_HEAD";

	/// <summary>name of the file containing the ID of a cherry pick commit in case of conflicts</summary>
	public const string CHERRY_PICK_HEAD = "CHERRY_PICK_HEAD";

	/// <summary>name of the file containing the commit msg for a squash commit</summary>
	public const string SQUASH_MSG = "SQUASH_MSG";

	/// <summary>name of the file containing the ID of a revert commit in case of conflicts</summary>
	public const string REVERT_HEAD = "REVERT_HEAD";

	/// <summary>
	/// name of the ref ORIG_HEAD used by certain commands to store the original
	/// value of HEAD
	/// </summary>
	public const string ORIG_HEAD = "ORIG_HEAD";

	/// <summary>
	/// Name of the file in which git commands and hooks store and read the
	/// message prepared for the upcoming commit.
	/// </summary>
	public const string COMMIT_EDITMSG = "COMMIT_EDITMSG";

	/// <summary>Well-known object ID for the empty blob.</summary>
	public static readonly ObjectId EMPTY_BLOB_ID;

	/// <summary>Well-known object ID for the empty tree.</summary>
	public static readonly ObjectId EMPTY_TREE_ID;

	/// <summary>Suffix of lock file name</summary>
	public const string LOCK_SUFFIX = ".lock";

	//$NON-NLS-1$
	/// <summary>Depth used to unshallow a repository</summary>
	public const int INFINITE_DEPTH = 0x7fffffff;

	/// <summary>
	/// We use () as generation number for commits not in the
	/// commit-graph file.
	/// </summary>
	public const int COMMIT_GENERATION_UNKNOWN = Integer.MAX_VALUE;

	/// <summary>
	/// If a commit-graph file was written by a version of Git that did not
	/// compute generation numbers, then those commits will have generation
	/// number represented by ().
	/// </summary>
	public const int COMMIT_GENERATION_NOT_COMPUTED = 0;

	/// <summary>Name of the .git/objects/packs/multi-pack-index file.</summary>
	public const string MIDX_FILE = "multi-pack-index";

	private Constants() {
		// Hide the default constructor
	}

	static Constants() {
		ENCODED_TYPE_COMMIT = EncodeASCII(TYPE_COMMIT);
		ENCODED_TYPE_BLOB = EncodeASCII(TYPE_BLOB);
		ENCODED_TYPE_TREE = EncodeASCII(TYPE_TREE);
		ENCODED_TYPE_TAG = EncodeASCII(TYPE_TAG);
		PACK_SIGNATURE = new byte[] { unchecked((byte)('P')), unchecked((byte)('A')), unchecked((byte)('C')), unchecked((byte)('K')) };
		{
			if (OBJECT_ID_LENGTH != NewMessageDigest().GetDigestLength()) {
				throw new LinkageError(JGitText.Get().incorrectOBJECT_ID_LENGTH);
			}
		}
		EMPTY_BLOB_ID = ObjectId.FromString("e69de29bb2d1d6434b8b29ae775ad8c2e48c5391");
		EMPTY_TREE_ID = ObjectId.FromString("4b825dc642cb6eb9a060e54bf8d69288fbee4904");
	}
}
