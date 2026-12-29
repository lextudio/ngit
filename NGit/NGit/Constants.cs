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

/*
 * Misc. constants and helpers used throughout JGit.
 */
public sealed class Constants {
	/* Hash function used natively by Git for all objects. */
	private const string HASH_FUNCTION = "SHA-1";

	/*
	 * A Git object hash is 160 bits, i.e. 20 bytes.
	 * <p>
	 * Changing this assumption is not going to be as easy as changing this
	 * declaration.
	 */
	public const int OBJECT_ID_LENGTH = 20;

	/*
	 * A Git object can be expressed as a 40 character string of hexadecimal
	 * digits.
	 *
	 * @see #OBJECT_ID_LENGTH
	 */
	public const int OBJECT_ID_STRING_LENGTH = OBJECT_ID_LENGTH * 2;

	/*
	 * The historic length of an abbreviated Git object hash string. Git 2.11
	 * changed this static number to a dynamically calculated one that scales
	 * as the repository grows.
	 *
	 * @since 6.1
	 */
	public const int OBJECT_ID_ABBREV_STRING_LENGTH = 7;

	/* Special name for the "HEAD" symbolic-ref. */
	public const string HEAD = "HEAD";

	/* Special name for the "FETCH_HEAD" symbolic-ref. */
	public const string FETCH_HEAD = "FETCH_HEAD";

	/*
	 * Text string that identifies an object as a commit.
	 * <p>
	 * Commits connect trees into a string of project histories, where each
	 * commit is an assertion that the best way to continue is to use this other
	 * tree (set of files).
	 */
	public const string TYPE_COMMIT = "commit";

	/*
	 * Text string that identifies an object as a blob.
	 * <p>
	 * Blobs store whole file revisions. They are used for any user file, as
	 * well as for symlinks. Blobs form the bulk of any project's storage space.
	 */
	public const string TYPE_BLOB = "blob";

	/*
	 * Text string that identifies an object as a tree.
	 * <p>
	 * Trees attach object ids (hashes) to names and file modes. The normal use
	 * for a tree is to store a version of a directory and its contents.
	 */
	public const string TYPE_TREE = "tree";

	/*
	 * Text string that identifies an object as an annotated tag.
	 * <p>
	 * Annotated tags store a pointer to any other object, and an additional
	 * message. It is most commonly used to record a stable release of the
	 * project.
	 */
	public const string TYPE_TAG = "tag";

	private static readonly byte[] ENCODED_TYPE_COMMIT;

	private static readonly byte[] ENCODED_TYPE_BLOB;

	private static readonly byte[] ENCODED_TYPE_TREE;

	private static readonly byte[] ENCODED_TYPE_TAG;

	/* An unknown or invalid object type code. */
	public const int OBJ_BAD = -1;

	/*
	 * In-pack object type: extended types.
	 * <p>
	 * This header code is reserved for future expansion. It is currently
	 * undefined/unsupported.
	 */
	public const int OBJ_EXT = 0;

	/*
	 * In-pack object type: commit.
	 * <p>
	 * Indicates the associated object is a commit.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 *
	 * @see #TYPE_COMMIT
	 */
	public const int OBJ_COMMIT = 1;

	/*
	 * In-pack object type: tree.
	 * <p>
	 * Indicates the associated object is a tree.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 *
	 * @see #TYPE_BLOB
	 */
	public const int OBJ_TREE = 2;

	/*
	 * In-pack object type: blob.
	 * <p>
	 * Indicates the associated object is a blob.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 *
	 * @see #TYPE_BLOB
	 */
	public const int OBJ_BLOB = 3;

	/*
	 * In-pack object type: annotated tag.
	 * <p>
	 * Indicates the associated object is an annotated tag.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 *
	 * @see #TYPE_TAG
	 */
	public const int OBJ_TAG = 4;

	/* In-pack object type: reserved for future use. */
	public const int OBJ_TYPE_5 = 5;

	/*
	 * In-pack object type: offset delta
	 * <p>
	 * Objects stored with this type actually have a different type which must
	 * be obtained from their delta base object. Delta objects store only the
	 * changes needed to apply to the base object in order to recover the
	 * original object.
	 * <p>
	 * An offset delta uses a negative offset from the start of this object to
	 * refer to its delta base. The base object must exist in this packfile
	 * (even in the case of a thin pack).
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 */
	public const int OBJ_OFS_DELTA = 6;

	/*
	 * In-pack object type: reference delta
	 * <p>
	 * Objects stored with this type actually have a different type which must
	 * be obtained from their delta base object. Delta objects store only the
	 * changes needed to apply to the base object in order to recover the
	 * original object.
	 * <p>
	 * A reference delta uses a full object id (hash) to reference the delta
	 * base. The base object is allowed to be omitted from the packfile, but
	 * only in the case of a thin pack being transferred over the network.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 */
	public const int OBJ_REF_DELTA = 7;

	/*
	 * Pack file signature that occurs at file header - identifies file as Git
	 * packfile formatted.
	 * <p>
	 * <b>This constant is fixed and is defined by the Git packfile format.</b>
	 */
	public static readonly byte[] PACK_SIGNATURE;

	/* Default main branch name */
	public const string MASTER = "master";

	/* Default stash branch name */
	public const string STASH = "stash";

	/* Prefix for branch refs */
	public const string R_HEADS = "refs/heads/";

	/* Prefix for remotes refs */
	public const string R_REMOTES = "refs/remotes/";

	/* Prefix for tag refs */
	public const string R_TAGS = "refs/tags/";

	/* Prefix for notes refs */
	public const string R_NOTES = "refs/notes/";

	/* Standard notes ref */
	public const string R_NOTES_COMMITS = "refs/notes/commits";

	/* Prefix for any ref */
	public const string R_REFS = "refs/";

	/* Standard stash ref */
	public const string R_STASH = "refs/stash";

	/* Logs folder name */
	public const string LOGS = "logs";

	/*
	 * Objects folder name
	 * @since 5.5
	 */
	public const string OBJECTS = "objects";

	/*
	 * Reftable folder name
	 * @since 5.6
	 */
	public const string REFTABLE = "reftable";

	/*
	 * Reftable table list name.
	 * @since 5.6.2
	 */
	public const string TABLES_LIST = "tables.list";

	/* Info refs folder */
	public const string INFO_REFS = "info/refs";

	/*
	 * Name of heads folder or file in refs.
	 *
	 * @since 7.0
	 */
	public const string HEADS = "heads";

	/*
	 * Prefix for any log.
	 *
	 * @since 7.0
	 */
	public const string L_LOGS = "logs/";

	/*
	 * Info alternates file (goes under OBJECTS)
	 * @since 5.5
	 */
	public const string INFO_ALTERNATES = "info/alternates";

	/*
	 * HTTP alternates file (goes under OBJECTS)
	 * @since 5.5
	 */
	public const string INFO_HTTP_ALTERNATES = "info/http-alternates";

	/*
	 * info commit-graph file (goes under OBJECTS)
	 * @since 6.5
	 */
	public const string INFO_COMMIT_GRAPH = "info/commit-graph";

	/* Packed refs file */
	public const string PACKED_REFS = "packed-refs";

	/*
	 * Excludes-file
	 *
	 * @since 3.0
	 */
	public const string INFO_EXCLUDE = "info/exclude";

	/*
	 * Attributes-override-file
	 *
	 * @since 4.2
	 */
	public const string INFO_ATTRIBUTES = "info/attributes";

	/*
	 * The system property that contains the system user name
	 *
	 * @since 3.6
	 */
	public const string OS_USER_DIR = "user.dir";

	/* The system property that contains the system user name */
	public const string OS_USER_NAME_KEY = "user.name";

	/* The environment variable that contains the author's name */
	public const string GIT_AUTHOR_NAME_KEY = "GIT_AUTHOR_NAME";

	/* The environment variable that contains the author's email */
	public const string GIT_AUTHOR_EMAIL_KEY = "GIT_AUTHOR_EMAIL";

	/* The environment variable that contains the commiter's name */
	public const string GIT_COMMITTER_NAME_KEY = "GIT_COMMITTER_NAME";

	/* The environment variable that contains the commiter's email */
	public const string GIT_COMMITTER_EMAIL_KEY = "GIT_COMMITTER_EMAIL";

	/*
	 * The environment variable that blocks use of the system config file
	 *
	 * @since 3.3
	 */
	public const string GIT_CONFIG_NOSYSTEM_KEY = "GIT_CONFIG_NOSYSTEM";

	/*
	 * Environment variable selecting the default ref storage format for new
	 * repositories: {@code files} or {@code reftable}.
	 *
	 * @since 8.0
	 */
	public const string GIT_DEFAULT_REF_FORMAT_KEY = "GIT_DEFAULT_REF_FORMAT";

	/*
	 * The key of the XDG_CONFIG_HOME directory defined in the
	 * <a href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	 * XDG Base Directory specification</a>.
	 *
	 * @since 5.5.2
	 */
	public const string XDG_CONFIG_HOME = "XDG_CONFIG_HOME";

	/*
	 * The key of the XDG_CACHE_HOME directory defined in the
	 * <a href="https://wiki.archlinux.org/index.php/XDG_Base_Directory">
	 * XDG Base Directory specification</a>.
	 *
	 * @since 7.3
	 */
	public const string XDG_CACHE_HOME = "XDG_CACHE_HOME";

	/*
	 * The environment variable that limits how close to the root of the file
	 * systems JGit will traverse when looking for a repository root.
	 */
	public const string GIT_CEILING_DIRECTORIES_KEY = "GIT_CEILING_DIRECTORIES";

	/*
	 * The environment variable that tells us which directory is the ".git"
	 * directory
	 */
	public const string GIT_DIR_KEY = "GIT_DIR";

	/*
	 * The environment variable that tells us which directory is the common
	 * ".git" directory.
	 *
	 * @since 7.0
	 */
	public const string GIT_COMMON_DIR_KEY = "GIT_COMMON_DIR";

	/*
	 * The environment variable that tells us which directory is the working
	 * directory.
	 */
	public const string GIT_WORK_TREE_KEY = "GIT_WORK_TREE";

	/*
	 * The environment variable that tells us which file holds the Git index.
	 */
	public const string GIT_INDEX_FILE_KEY = "GIT_INDEX_FILE";

	/*
	 * The environment variable that tells us where objects are stored
	 */
	public const string GIT_OBJECT_DIRECTORY_KEY = "GIT_OBJECT_DIRECTORY";

	/*
	 * The environment variable that tells us where to look for objects, besides
	 * the default objects directory.
	 */
	public const string GIT_ALTERNATE_OBJECT_DIRECTORIES_KEY = "GIT_ALTERNATE_OBJECT_DIRECTORIES";

	/* Default value for the user name if no other information is available */
	public const string UNKNOWN_USER_DEFAULT = "unknown-user";

	/* Beginning of the common "Signed-off-by: " commit message line */
	public const string SIGNED_OFF_BY_TAG = "Signed-off-by: ";

	/* A gitignore file name */
	public const string GITIGNORE_FILENAME = ".gitignore";

	/* Default remote name used by clone, push and fetch operations */
	public const string DEFAULT_REMOTE_NAME = "origin";

	/* Default name for the Git repository directory */
	public const string DOT_GIT = ".git";

	/* Default name for the Git repository configuration */
	public const string CONFIG = "config";

	/* A bare repository typically ends with this string */
	public const string DOT_GIT_EXT = ".git";

	/*
	 * The default extension for local bundle files
	 *
	 * @since 5.8
	 */
	public const string DOT_BUNDLE_EXT = ".bundle";

	/*
	 * Name of the attributes file
	 *
	 * @since 3.7
	 */
	public const string DOT_GIT_ATTRIBUTES = ".gitattributes";

	/*
	 * Key for filters in .gitattributes
	 *
	 * @since 4.2
	 */
	public const string ATTR_FILTER = "filter";

	/*
	 * clean command name, used to call filter driver
	 *
	 * @since 4.2
	 */
	public const string ATTR_FILTER_TYPE_CLEAN = "clean";

	/*
	 * smudge command name, used to call filter driver
	 *
	 * @since 4.2
	 */
	public const string ATTR_FILTER_TYPE_SMUDGE = "smudge";

	/*
	 * Builtin filter commands start with this prefix
	 *
	 * @since 4.6
	 */
	public const string BUILTIN_FILTER_PREFIX = "jgit://builtin/";

	/* Name of the ignore file */
	public const string DOT_GIT_IGNORE = ".gitignore";

	/* Name of the submodules file */
	public const string DOT_GIT_MODULES = ".gitmodules";

	/* Name of the .git/shallow file */
	public const string SHALLOW = "shallow";

	/*
	 * Prefix of the first line in a ".git" file
	 *
	 * @since 3.6
	 */
	public const string GITDIR = "gitdir: ";

	/*
	 * Name of the file (inside gitDir) that references the worktree's .git
	 * file (opposite link).
	 *
	 * .git/worktrees/&lt;worktree-name&gt;/gitdir
	 *
	 * A text file containing the absolute path back to the .git file that
	 * points here. This file is used to verify if the linked repository has been
	 * manually removed in which case this directory is no longer needed.
	 * The modification time (mtime) of this file should be updated each time
	 * the linked repository is accessed.
	 *
	 * @since 7.0
	 */
	public const string GITDIR_FILE = "gitdir";

	/*
	 * Name of the file (inside gitDir) that has reference to $GIT_COMMON_DIR.
	 *
	 * .git/worktrees/&lt;worktree-name&gt;/commondir
	 *
	 * If this file exists, $GIT_COMMON_DIR will be set to the path specified in
	 * this file unless it is explicitly set. If the specified path is relative,
	 * it is relative to $GIT_DIR. The repository with commondir is incomplete
	 * without the repository pointed by "commondir".
	 *
	 * @since 7.0
	 */
	public const string COMMONDIR_FILE = "commondir";

	/*
	 * Name of the folder (inside gitDir) where submodules are stored
	 *
	 * @since 3.6
	 */
	public const string MODULES = "modules";

	/*
	 * Name of the folder (inside gitDir) where the hooks are stored.
	 *
	 * @since 3.7
	 */
	public const string HOOKS = "hooks";

	/*
	 * Merge attribute.
	 *
	 * @since 4.9
	 */
	public const string ATTR_MERGE = "merge";

	//$NON-NLS-1$
	/*
	 * Diff attribute.
	 *
	 * @since 4.11
	 */
	public const string ATTR_DIFF = "diff";

	//$NON-NLS-1$
	/*
	 * Binary value for custom merger.
	 *
	 * @since 4.9
	 */
	public const string ATTR_BUILTIN_BINARY_MERGER = "binary";

	//$NON-NLS-1$
	/*
	 * Prefix of a GPG signature.
	 *
	 * @since 7.0
	 */
	public const string GPG_SIGNATURE_PREFIX = "-----BEGIN PGP SIGNATURE-----";

	//$NON-NLS-1$
	/*
	 * Prefix of a CMS signature (X.509, S/MIME).
	 *
	 * @since 7.0
	 */
	public const string CMS_SIGNATURE_PREFIX = "-----BEGIN SIGNED MESSAGE-----";

	//$NON-NLS-1$
	/*
	 * Prefix of an SSH signature.
	 *
	 * @since 7.0
	 */
	public const string SSH_SIGNATURE_PREFIX = "-----BEGIN SSH SIGNATURE-----";

	//$NON-NLS-1$
	/*
	 * Union built-in merge driver
	 *
	 * @since 6.10.1
	 */
	public const string ATTR_BUILTIN_UNION_MERGE_DRIVER = "union";

	//$NON-NLS-1$
	/*
	 * Create a new digest function for objects.
	 *
	 * @return a new digest object.
	 * @throws java.lang.RuntimeException
	 *             this Java virtual machine does not support the required hash
	 *             function. Very unlikely given that JGit uses a hash function
	 *             that is in the Java reference specification.
	 */
	public static MessageDigest NewMessageDigest() {
		try {
			return MessageDigest.GetInstance(HASH_FUNCTION);
		}
		catch (NoSuchAlgorithmException nsae) {
			throw new Sharpen.RuntimeException(MessageFormat.Format(JGitText.Get().requiredHashFunctionNotAvailable, HASH_FUNCTION), nsae);
		}
	}

	/*
	 * Convert an OBJ_* type constant to a TYPE_* type constant.
	 *
	 * @param typeCode the type code, from a pack representation.
	 * @return the canonical string name of this type.
	 */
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

	/*
	 * Convert an OBJ_* type constant to an ASCII encoded string constant.
	 * <p>
	 * The ASCII encoded string is often the canonical representation of
	 * the type within a loose object header, or within a tag header.
	 *
	 * @param typeCode the type code, from a pack representation.
	 * @return the canonical ASCII encoded name of this type.
	 */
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

	/*
	 * Parse an encoded type string into a type constant.
	 *
	 * @param id
	 *            object id this type string came from; may be null if that is
	 *            not known at the time the parse is occurring.
	 * @param typeString
	 *            string version of the type code.
	 * @param endMark
	 *            character immediately following the type string. Usually ' '
	 *            (space) or '\n' (line feed).
	 * @param offset
	 *            position within <code>typeString</code> where the parse
	 *            should start. Updated with the new position (just past
	 *            <code>endMark</code> when the parse is successful.
	 * @return a type code constant (one of {@link #OBJ_BLOB},
	 *         {@link #OBJ_COMMIT}, {@link #OBJ_TAG}, {@link #OBJ_TREE}.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             there is no valid type identified by <code>typeString</code>.
	 */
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

	/*
	 * Convert an integer into its decimal representation.
	 *
	 * @param s
	 *            the integer to convert.
	 * @return a decimal representation of the input integer. The returned array
	 *         is the smallest array that will hold the value.
	 */
	public static byte[] EncodeASCII(long s) {
		return EncodeASCII(Long.ToString(s));
	}

	/*
	 * Convert a string to US-ASCII encoding.
	 *
	 * @param s
	 *            the string to convert. Must not contain any characters over
	 *            127 (outside of 7-bit ASCII).
	 * @return a byte array of the same length as the input string, holding the
	 *         same characters, in the same order.
	 * @throws java.lang.IllegalArgumentException
	 *             the input string contains one or more characters outside of
	 *             the 7-bit ASCII character space.
	 */
	public static byte[] EncodeASCII(string s) {
		try {
			CharsetEncoder encoder = StandardCharsets.US_ASCII.NewEncoder().OnUnmappableCharacter(CodingErrorAction.REPORT).OnMalformedInput(CodingErrorAction.REPORT);
			return encoder.Encode(CharBuffer.Wrap(Strings.Chars(s))).Array();
		}
		catch (CharacterCodingException e) {
			throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().notASCIIString, s), e);
		}
	}

	/*
	 * Convert a string to a byte array in the standard character encoding UTF8.
	 *
	 * @param str
	 *            the string to convert. May contain any Unicode characters.
	 * @return a byte array representing the requested string, encoded using the
	 *         default character encoding (UTF-8).
	 */
	public static byte[] Encode(string str) {
		return str.GetBytes(StandardCharsets.UTF_8);
	}

	/* name of the file containing the commit msg for a merge commit */
	public const string MERGE_MSG = "MERGE_MSG";

	/* name of the file containing the IDs of the parents of a merge commit */
	public const string MERGE_HEAD = "MERGE_HEAD";

	/* name of the file containing the ID of a cherry pick commit in case of conflicts */
	public const string CHERRY_PICK_HEAD = "CHERRY_PICK_HEAD";

	/* name of the file containing the commit msg for a squash commit */
	public const string SQUASH_MSG = "SQUASH_MSG";

	/* name of the file containing the ID of a revert commit in case of conflicts */
	public const string REVERT_HEAD = "REVERT_HEAD";

	/*
	 * name of the ref ORIG_HEAD used by certain commands to store the original
	 * value of HEAD
	 */
	public const string ORIG_HEAD = "ORIG_HEAD";

	/*
	 * Name of the file in which git commands and hooks store and read the
	 * message prepared for the upcoming commit.
	 *
	 * @since 4.0
	 */
	public const string COMMIT_EDITMSG = "COMMIT_EDITMSG";

	/*
	 * Well-known object ID for the empty blob.
	 *
	 * @since 0.9.1
	 */
	public static readonly ObjectId EMPTY_BLOB_ID;

	/*
	 * Well-known object ID for the empty tree.
	 *
	 * @since 5.1
	 */
	public static readonly ObjectId EMPTY_TREE_ID;

	/*
	 * Suffix of lock file name
	 *
	 * @since 4.7
	 */
	public const string LOCK_SUFFIX = ".lock";

	//$NON-NLS-1$
	/*
	 * Depth used to unshallow a repository
	 *
	 * @since 6.3
	 */
	public const int INFINITE_DEPTH = 0x7fffffff;

	/*
	 * We use ({@value}) as generation number for commits not in the
	 * commit-graph file.
	 *
	 * @since 6.5
	 */
	public const int COMMIT_GENERATION_UNKNOWN = Integer.MAX_VALUE;

	/*
	 * If a commit-graph file was written by a version of Git that did not
	 * compute generation numbers, then those commits will have generation
	 * number represented by ({@value}).
	 *
	 * @since 6.5
	 */
	public const int COMMIT_GENERATION_NOT_COMPUTED = 0;

	/*
	 * Name of the .git/objects/packs/multi-pack-index file.
	 *
	 * @since 7.7
	 */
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
