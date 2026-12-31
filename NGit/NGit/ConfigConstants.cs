/*
 * Copyright (C) 2010, Mathias Kinzler <mathias.kinzler@sap.com>
 * Copyright (C) 2010, Chris Aniszczyk <caniszczyk@gmail.com>
 * Copyright (C) 2012-2013, Robin Rosenberg
 * Copyright (C) 2018-2022, Andre Bossert <andre.bossert@siemens.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;

/// <summary>
/// Constants for use with the Configuration classes: section names,
/// configuration keys
/// </summary>
public sealed class ConfigConstants {
	/// <summary>The "core" section</summary>
	public const string CONFIG_CORE_SECTION = "core";

	/// <summary>The "branch" section</summary>
	public const string CONFIG_BRANCH_SECTION = "branch";

	/// <summary>The "remote" section</summary>
	public const string CONFIG_REMOTE_SECTION = "remote";

	/// <summary>The "diff" section</summary>
	public const string CONFIG_DIFF_SECTION = "diff";

	/// <summary>The "tool" key within "diff" or "merge" section</summary>
	public const string CONFIG_KEY_TOOL = "tool";

	/// <summary>The "guitool" key within "diff" or "merge" section</summary>
	public const string CONFIG_KEY_GUITOOL = "guitool";

	/// <summary>The "difftool" section</summary>
	public const string CONFIG_DIFFTOOL_SECTION = "difftool";

	/// <summary>The "prompt" key within "difftool" or "mergetool" section</summary>
	public const string CONFIG_KEY_PROMPT = "prompt";

	/// <summary>
	/// The "trustExitCode" key within "difftool" or "mergetool.&lt;name&gt;."
	/// section
	/// </summary>
	public const string CONFIG_KEY_TRUST_EXIT_CODE = "trustExitCode";

	/// <summary>The "cmd" key within "difftool.*." or "mergetool.*." section</summary>
	public const string CONFIG_KEY_CMD = "cmd";

	/// <summary>The "dfs" section</summary>
	public const string CONFIG_DFS_SECTION = "dfs";

	/// <summary>The dfs cache subsection prefix.</summary>
	public const string CONFIG_DFS_CACHE_PREFIX = "dfs.";

	/// <summary>The "receive" section</summary>
	public const string CONFIG_RECEIVE_SECTION = "receive";

	/// <summary>The "user" section</summary>
	public const string CONFIG_USER_SECTION = "user";

	/// <summary>The "gerrit" section</summary>
	public const string CONFIG_GERRIT_SECTION = "gerrit";

	/// <summary>The "workflow" section</summary>
	public const string CONFIG_WORKFLOW_SECTION = "workflow";

	/// <summary>The "submodule" section</summary>
	public const string CONFIG_SUBMODULE_SECTION = "submodule";

	/// <summary>The "rebase" section</summary>
	public const string CONFIG_REBASE_SECTION = "rebase";

	/// <summary>The "gc" section</summary>
	public const string CONFIG_GC_SECTION = "gc";

	/// <summary>The "repack" section</summary>
	public const string CONFIG_REPACK_SECTION = "repack";

	/// <summary>The "pack" section</summary>
	public const string CONFIG_PACK_SECTION = "pack";

	/// <summary>The "fetch" section</summary>
	public const string CONFIG_FETCH_SECTION = "fetch";

	/// <summary>The "pull" section</summary>
	public const string CONFIG_PULL_SECTION = "pull";

	/// <summary>The "merge" section</summary>
	public const string CONFIG_MERGE_SECTION = "merge";

	/// <summary>The "mergetool" section</summary>
	public const string CONFIG_MERGETOOL_SECTION = "mergetool";

	/// <summary>The "keepBackup" key within "mergetool" section</summary>
	public const string CONFIG_KEY_KEEP_BACKUP = "keepBackup";

	/// <summary>The "keepTemporaries" key within "mergetool" section</summary>
	public const string CONFIG_KEY_KEEP_TEMPORARIES = "keepTemporaries";

	/// <summary>The "writeToTemp" key within "mergetool" section</summary>
	public const string CONFIG_KEY_WRITE_TO_TEMP = "writeToTemp";

	/// <summary>The "filter" section</summary>
	public const string CONFIG_FILTER_SECTION = "filter";

	/// <summary>The "gpg" section</summary>
	public const string CONFIG_GPG_SECTION = "gpg";

	/// <summary>The "protocol" section</summary>
	public const string CONFIG_PROTOCOL_SECTION = "protocol";

	/// <summary>The "format" key</summary>
	public const string CONFIG_KEY_FORMAT = "format";

	/// <summary>The "program" key</summary>
	public const string CONFIG_KEY_PROGRAM = "program";

	/// <summary>The "signingKey" key</summary>
	public const string CONFIG_KEY_SIGNINGKEY = "signingKey";

	/// <summary>The "ssh" subsection key.</summary>
	public const string CONFIG_SSH_SUBSECTION = "ssh";

	/// <summary>The "defaultKeyCommand" key.</summary>
	public const string CONFIG_KEY_SSH_DEFAULT_KEY_COMMAND = "defaultKeyCommand";

	/// <summary>The "allowedSignersFile" key.</summary>
	public const string CONFIG_KEY_SSH_ALLOWED_SIGNERS_FILE = "allowedSignersFile";

	/// <summary>The "revocationFile" key,</summary>
	public const string CONFIG_KEY_SSH_REVOCATION_FILE = "revocationFile";

	/// <summary>The "commit" section</summary>
	public const string CONFIG_COMMIT_SECTION = "commit";

	/// <summary>The "template" key</summary>
	public const string CONFIG_KEY_COMMIT_TEMPLATE = "template";

	/// <summary>The "tag" section</summary>
	public const string CONFIG_TAG_SECTION = "tag";

	/// <summary>The "cleanup" key</summary>
	public const string CONFIG_KEY_CLEANUP = "cleanup";

	/// <summary>The "gpgSign" key</summary>
	public const string CONFIG_KEY_GPGSIGN = "gpgSign";

	/// <summary>The "forceSignAnnotated" key</summary>
	public const string CONFIG_KEY_FORCE_SIGN_ANNOTATED = "forceSignAnnotated";

	/// <summary>The "commentChar" key.</summary>
	public const string CONFIG_KEY_COMMENT_CHAR = "commentChar";

	/// <summary>The "hooksPath" key.</summary>
	public const string CONFIG_KEY_HOOKS_PATH = "hooksPath";

	/// <summary>The "quotePath" key.</summary>
	public const string CONFIG_KEY_QUOTE_PATH = "quotePath";

	/// <summary>The "algorithm" key</summary>
	public const string CONFIG_KEY_ALGORITHM = "algorithm";

	/// <summary>The "autocrlf" key</summary>
	public const string CONFIG_KEY_AUTOCRLF = "autocrlf";

	/// <summary>The "auto" key</summary>
	public const string CONFIG_KEY_AUTO = "auto";

	/// <summary>The "autogc" key</summary>
	public const string CONFIG_KEY_AUTOGC = "autogc";

	/// <summary>The "autopacklimit" key</summary>
	public const string CONFIG_KEY_AUTOPACKLIMIT = "autopacklimit";

	/// <summary>The "eol" key</summary>
	public const string CONFIG_KEY_EOL = "eol";

	/// <summary>The "bare" key</summary>
	public const string CONFIG_KEY_BARE = "bare";

	/// <summary>The "excludesfile" key</summary>
	public const string CONFIG_KEY_EXCLUDESFILE = "excludesfile";

	/// <summary>The "attributesfile" key</summary>
	public const string CONFIG_KEY_ATTRIBUTESFILE = "attributesfile";

	/// <summary>The "filemode" key</summary>
	public const string CONFIG_KEY_FILEMODE = "filemode";

	/// <summary>The "logallrefupdates" key</summary>
	public const string CONFIG_KEY_LOGALLREFUPDATES = "logallrefupdates";

	/// <summary>The "repositoryformatversion" key</summary>
	public const string CONFIG_KEY_REPO_FORMAT_VERSION = "repositoryformatversion";

	/// <summary>The "worktree" key</summary>
	public const string CONFIG_KEY_WORKTREE = "worktree";

	/// <summary>The "blockLimit" key</summary>
	public const string CONFIG_KEY_BLOCK_LIMIT = "blockLimit";

	/// <summary>The "blockSize" key</summary>
	public const string CONFIG_KEY_BLOCK_SIZE = "blockSize";

	/// <summary>The "concurrencyLevel" key</summary>
	public const string CONFIG_KEY_CONCURRENCY_LEVEL = "concurrencyLevel";

	/// <summary>The "deltaBaseCacheLimit" key</summary>
	public const string CONFIG_KEY_DELTA_BASE_CACHE_LIMIT = "deltaBaseCacheLimit";

	/// <summary>The "packExtensions" key</summary>
	public const string CONFIG_KEY_PACK_EXTENSIONS = "packExtensions";

	/// <summary>The "symlinks" key</summary>
	public const string CONFIG_KEY_SYMLINKS = "symlinks";

	/// <summary>The "streamFileThreshold" key</summary>
	public const string CONFIG_KEY_STREAM_FILE_THRESHOLD = "streamFileThreshold";

	/// <summary>The "packedGitMmap" key</summary>
	public const string CONFIG_KEY_PACKED_GIT_MMAP = "packedgitmmap";

	/// <summary>The "packedGitWindowSize" key</summary>
	public const string CONFIG_KEY_PACKED_GIT_WINDOWSIZE = "packedgitwindowsize";

	/// <summary>The "packedGitLimit" key</summary>
	public const string CONFIG_KEY_PACKED_GIT_LIMIT = "packedgitlimit";

	/// <summary>The "packedGitOpenFiles" key</summary>
	public const string CONFIG_KEY_PACKED_GIT_OPENFILES = "packedgitopenfiles";

	/// <summary>The "packedGitUseStrongRefs" key</summary>
	public const string CONFIG_KEY_PACKED_GIT_USE_STRONGREFS = "packedgitusestrongrefs";

	/// <summary>The "packedIndexGitUseStrongRefs" key</summary>
	public const string CONFIG_KEY_PACKED_INDEX_GIT_USE_STRONGREFS = "packedindexgitusestrongrefs";

	/// <summary>The "remote" key</summary>
	public const string CONFIG_KEY_REMOTE = "remote";

	/// <summary>The "pushRemote" key.</summary>
	public const string CONFIG_KEY_PUSH_REMOTE = "pushRemote";

	/// <summary>The "pushDefault" key.</summary>
	public const string CONFIG_KEY_PUSH_DEFAULT = "pushDefault";

	/// <summary>The "merge" key</summary>
	public const string CONFIG_KEY_MERGE = "merge";

	/// <summary>The "rebase" key</summary>
	public const string CONFIG_KEY_REBASE = "rebase";

	/// <summary>The "checkout" key</summary>
	public const string CONFIG_KEY_CHECKOUT = "checkout";

	/// <summary>The "url" key</summary>
	public const string CONFIG_KEY_URL = "url";

	/// <summary>The "autosetupmerge" key</summary>
	public const string CONFIG_KEY_AUTOSETUPMERGE = "autosetupmerge";

	/// <summary>The "autosetuprebase" key</summary>
	public const string CONFIG_KEY_AUTOSETUPREBASE = "autosetuprebase";

	/// <summary>The "autostash" key</summary>
	public const string CONFIG_KEY_AUTOSTASH = "autostash";

	/// <summary>The "name" key</summary>
	public const string CONFIG_KEY_NAME = "name";

	/// <summary>The "email" key</summary>
	public const string CONFIG_KEY_EMAIL = "email";

	/// <summary>The "false" key (used to configure <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPMERGE"/></summary>
	public const string CONFIG_KEY_FALSE = "false";

	/// <summary>The "true" key (used to configure <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPMERGE"/></summary>
	public const string CONFIG_KEY_TRUE = "true";

	/// <summary>
	/// The "always" key (used to configure <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPREBASE"/>
	/// and <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPMERGE"/>
	/// </summary>
	public const string CONFIG_KEY_ALWAYS = "always";

	/// <summary>The "never" key (used to configure <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPREBASE"/></summary>
	public const string CONFIG_KEY_NEVER = "never";

	/// <summary>The "local" key (used to configure <see cref="ConfigConstants.CONFIG_KEY_AUTOSETUPREBASE"/></summary>
	public const string CONFIG_KEY_LOCAL = "local";

	/// <summary>The "createchangeid" key</summary>
	public const string CONFIG_KEY_CREATECHANGEID = "createchangeid";

	/// <summary>The "defaultsourceref" key</summary>
	public const string CONFIG_KEY_DEFBRANCHSTARTPOINT = "defbranchstartpoint";

	/// <summary>The "path" key</summary>
	public const string CONFIG_KEY_PATH = "path";

	/// <summary>The "update" key</summary>
	public const string CONFIG_KEY_UPDATE = "update";

	/// <summary>The "ignore" key</summary>
	public const string CONFIG_KEY_IGNORE = "ignore";

	/// <summary>The "compression" key</summary>
	public const string CONFIG_KEY_COMPRESSION = "compression";

	/// <summary>The "indexversion" key</summary>
	public const string CONFIG_KEY_INDEXVERSION = "indexversion";

	/// <summary>The "skiphash" key</summary>
	public const string CONFIG_KEY_SKIPHASH = "skiphash";

	/// <summary>The "hidedotfiles" key</summary>
	public const string CONFIG_KEY_HIDEDOTFILES = "hidedotfiles";

	/// <summary>The "dirnogitlinks" key</summary>
	public const string CONFIG_KEY_DIRNOGITLINKS = "dirNoGitLinks";

	/// <summary>The "ignorecase" key</summary>
	public const string CONFIG_KEY_IGNORECASE = "ignorecase";

	/// <summary>The "precomposeunicode" key</summary>
	public const string CONFIG_KEY_PRECOMPOSEUNICODE = "precomposeunicode";

	/// <summary>The "pruneexpire" key</summary>
	public const string CONFIG_KEY_PRUNEEXPIRE = "pruneexpire";

	/// <summary>The "prunepackexpire" key</summary>
	public const string CONFIG_KEY_PRUNEPACKEXPIRE = "prunepackexpire";

	/// <summary>The "logexpiry" key</summary>
	public const string CONFIG_KEY_LOGEXPIRY = "logExpiry";

	/// <summary>The "autodetach" key</summary>
	public const string CONFIG_KEY_AUTODETACH = "autoDetach";

	/// <summary>The "aggressiveDepth" key</summary>
	public const string CONFIG_KEY_AGGRESSIVE_DEPTH = "aggressiveDepth";

	/// <summary>The "aggressiveWindow" key</summary>
	public const string CONFIG_KEY_AGGRESSIVE_WINDOW = "aggressiveWindow";

	/// <summary>The "mergeoptions" key</summary>
	public const string CONFIG_KEY_MERGEOPTIONS = "mergeoptions";

	/// <summary>The "ff" key</summary>
	public const string CONFIG_KEY_FF = "ff";

	/// <summary>The "conflictStyle" key.</summary>
	public const string CONFIG_KEY_CONFLICTSTYLE = "conflictStyle";

	/// <summary>The "checkstat" key</summary>
	public const string CONFIG_KEY_CHECKSTAT = "checkstat";

	/// <summary>The "renamelimit" key in the "diff" section</summary>
	public const string CONFIG_KEY_RENAMELIMIT = "renamelimit";

	/// <summary>The "trustfolderstat" key in the "core" section</summary>
	/// <remarks>Deprecated. use {CONFIG_KEY_TRUST_STAT} instead</remarks>
	public const string CONFIG_KEY_TRUSTFOLDERSTAT = "trustfolderstat";

	/// <summary>The "trustfilestat" key in the "core"section</summary>
	public const string CONFIG_KEY_TRUST_STAT = "truststat";

	/// <summary>The "supportsAtomicFileCreation" key in the "core" section</summary>
	public const string CONFIG_KEY_SUPPORTSATOMICFILECREATION = "supportsatomicfilecreation";

	/// <summary>The "sha1Implementation" key in the "core" section</summary>
	public const string SHA1_IMPLEMENTATION = "sha1implementation";

	/// <summary>The "noprefix" key in the "diff" section</summary>
	public const string CONFIG_KEY_NOPREFIX = "noprefix";

	/// <summary>A "renamelimit" value in the "diff" section</summary>
	public const string CONFIG_RENAMELIMIT_COPY = "copy";

	/// <summary>A "renamelimit" value in the "diff" section</summary>
	public const string CONFIG_RENAMELIMIT_COPIES = "copies";

	/// <summary>The "renames" key in the "diff" section</summary>
	public const string CONFIG_KEY_RENAMES = "renames";

	/// <summary>
	/// The "inCoreLimit" key in the "merge" section. It's a size limit (bytes) used to
	/// control a file to be stored in <c>Heap</c> or <c>LocalFile</c> during the merge.
	/// </summary>
	public const string CONFIG_KEY_IN_CORE_LIMIT = "inCoreLimit";

	/// <summary>The "prune" key</summary>
	public const string CONFIG_KEY_PRUNE = "prune";

	/// <summary>The "streamBuffer" key</summary>
	public const string CONFIG_KEY_STREAM_BUFFER = "streamBuffer";

	/// <summary>The "streamRatio" key</summary>
	public const string CONFIG_KEY_STREAM_RATIO = "streamRatio";

	/// <summary>
	/// Flag in the filter section whether to use JGit's implementations of
	/// filters and hooks
	/// </summary>
	public const string CONFIG_KEY_USEJGITBUILTIN = "useJGitBuiltin";

	/// <summary>The "fetchRecurseSubmodules" key</summary>
	public const string CONFIG_KEY_FETCH_RECURSE_SUBMODULES = "fetchRecurseSubmodules";

	/// <summary>The "recurseSubmodules" key</summary>
	public const string CONFIG_KEY_RECURSE_SUBMODULES = "recurseSubmodules";

	/// <summary>The "required" key</summary>
	public const string CONFIG_KEY_REQUIRED = "required";

	/// <summary>The "lfs" section</summary>
	public const string CONFIG_SECTION_LFS = "lfs";

	/// <summary>The "i18n" section</summary>
	public const string CONFIG_SECTION_I18N = "i18n";

	/// <summary>The "commitEncoding" key</summary>
	public const string CONFIG_KEY_COMMIT_ENCODING = "commitEncoding";

	/// <summary>The "logOutputEncoding" key</summary>
	public const string CONFIG_KEY_LOG_OUTPUT_ENCODING = "logOutputEncoding";

	/// <summary>The "filesystem" section</summary>
	public const string CONFIG_FILESYSTEM_SECTION = "filesystem";

	/// <summary>The "timestampResolution" key</summary>
	public const string CONFIG_KEY_TIMESTAMP_RESOLUTION = "timestampResolution";

	/// <summary>The "minRacyThreshold" key</summary>
	public const string CONFIG_KEY_MIN_RACY_THRESHOLD = "minRacyThreshold";

	/// <summary>The "refStorage" key</summary>
	public const string CONFIG_KEY_REF_STORAGE = "refStorage";

	/// <summary>The "extensions" section</summary>
	public const string CONFIG_EXTENSIONS_SECTION = "extensions";

	/// <summary>The extensions.refStorage key</summary>
	public const string CONFIG_KEY_REFSTORAGE = "refStorage";

	/// <summary>The "reftable" refStorage format</summary>
	public const string CONFIG_REF_STORAGE_REFTABLE = "reftable";

	/// <summary>The "files" refStorage format</summary>
	public const string CONFIG_REF_STORAGE_FILES = "files";

	/// <summary>The "jmx" section</summary>
	public const string CONFIG_JMX_SECTION = "jmx";

	/// <summary>The "pack.bigfilethreshold" key</summary>
	public const string CONFIG_KEY_BIGFILE_THRESHOLD = "bigfilethreshold";

	/// <summary>The "pack.bitmapContiguousCommitCount" key</summary>
	public const string CONFIG_KEY_BITMAP_CONTIGUOUS_COMMIT_COUNT = "bitmapcontiguouscommitcount";

	/// <summary>The "pack.bitmapDistantCommitSpan" key</summary>
	public const string CONFIG_KEY_BITMAP_DISTANT_COMMIT_SPAN = "bitmapdistantcommitspan";

	/// <summary>The "pack.bitmapExcessiveBranchCount" key</summary>
	public const string CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_COUNT = "bitmapexcessivebranchcount";

	/// <summary>The "pack.bitmapExcessiveBranchTipCount" key</summary>
	public const string CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT = "bitmapexcessivebranchtipcount";

	/// <summary>The "pack.bitmapExcludedRefsPrefixes" key</summary>
	public const string CONFIG_KEY_BITMAP_EXCLUDED_REFS_PREFIXES = "bitmapexcludedrefsprefixes";

	/// <summary>The "pack.bitmapInactiveBranchAgeInDays" key</summary>
	public const string CONFIG_KEY_BITMAP_INACTIVE_BRANCH_AGE_INDAYS = "bitmapinactivebranchageindays";

	/// <summary>The "pack.bitmapRecentCommitCount" key</summary>
	public const string CONFIG_KEY_BITMAP_RECENT_COMMIT_COUNT = "bitmaprecentcommitcount";

	/// <summary>The "pack.bitmapRecentCommitSpan" key</summary>
	public const string CONFIG_KEY_BITMAP_RECENT_COMMIT_SPAN = "bitmaprecentcommitspan";

	/// <summary>The "pack.writeReverseIndex" key</summary>
	public const string CONFIG_KEY_WRITE_REVERSE_INDEX = "writeReverseIndex";

	/// <summary>The "pack.buildBitmaps" key</summary>
	public const string CONFIG_KEY_BUILD_BITMAPS = "buildbitmaps";

	/// <summary>The "pack.cutDeltaChains" key</summary>
	public const string CONFIG_KEY_CUT_DELTACHAINS = "cutdeltachains";

	/// <summary>The "pack.deltaCacheLimit" key</summary>
	public const string CONFIG_KEY_DELTA_CACHE_LIMIT = "deltacachelimit";

	/// <summary>The "pack.deltaCacheSize" key</summary>
	public const string CONFIG_KEY_DELTA_CACHE_SIZE = "deltacachesize";

	/// <summary>The "pack.deltaCompression" key</summary>
	public const string CONFIG_KEY_DELTA_COMPRESSION = "deltacompression";

	/// <summary>The "pack.depth" key</summary>
	public const string CONFIG_KEY_DEPTH = "depth";

	/// <summary>The "pack.minSizePreventRacyPack" key</summary>
	public const string CONFIG_KEY_MIN_SIZE_PREVENT_RACYPACK = "minsizepreventracypack";

	/// <summary>The "pack.reuseDeltas" key</summary>
	public const string CONFIG_KEY_REUSE_DELTAS = "reusedeltas";

	/// <summary>The "pack.reuseObjects" key</summary>
	public const string CONFIG_KEY_REUSE_OBJECTS = "reuseobjects";

	/// <summary>The "pack.singlePack" key</summary>
	public const string CONFIG_KEY_SINGLE_PACK = "singlepack";

	/// <summary>The "pack.threads" key</summary>
	public const string CONFIG_KEY_THREADS = "threads";

	/// <summary>The "pack.waitPreventRacyPack" key</summary>
	public const string CONFIG_KEY_WAIT_PREVENT_RACYPACK = "waitpreventracypack";

	/// <summary>The "pack.window" key</summary>
	public const string CONFIG_KEY_WINDOW = "window";

	/// <summary>The "pack.windowMemory" key</summary>
	public const string CONFIG_KEY_WINDOW_MEMORY = "windowmemory";

	/// <summary>the "pack.minBytesForObjSizeIndex" key</summary>
	public const string CONFIG_KEY_MIN_BYTES_OBJ_SIZE_INDEX = "minBytesForObjSizeIndex";

	/// <summary>The "repack.packKeptObjects" key</summary>
	public const string CONFIG_KEY_PACK_KEPT_OBJECTS = "packkeptobjects";

	/// <summary>The "feature" section</summary>
	public const string CONFIG_FEATURE_SECTION = "feature";

	/// <summary>The "feature.manyFiles" key</summary>
	public const string CONFIG_KEY_MANYFILES = "manyFiles";

	/// <summary>The "index" section</summary>
	public const string CONFIG_INDEX_SECTION = "index";

	/// <summary>The "version" key</summary>
	public const string CONFIG_KEY_VERSION = "version";

	/// <summary>The "init" section</summary>
	public const string CONFIG_INIT_SECTION = "init";

	/// <summary>The "defaultBranch" key</summary>
	public const string CONFIG_KEY_DEFAULT_BRANCH = "defaultbranch";

	/// <summary>The "init.defaultRefFormat" key.</summary>
	public const string CONFIG_KEY_DEFAULT_REF_FORMAT = "defaultRefFormat";

	/// <summary>The "pack.searchForReuseTimeout" key</summary>
	public const string CONFIG_KEY_SEARCH_FOR_REUSE_TIMEOUT = "searchforreusetimeout";

	/// <summary>The "push" section.</summary>
	public const string CONFIG_PUSH_SECTION = "push";

	/// <summary>The "default" key.</summary>
	public const string CONFIG_KEY_DEFAULT = "default";

	/// <summary>The "abbrev" key</summary>
	public const string CONFIG_KEY_ABBREV = "abbrev";

	/// <summary>The "writeCommitGraph" key</summary>
	public const string CONFIG_KEY_WRITE_COMMIT_GRAPH = "writeCommitGraph";

	/// <summary>The "commitGraph" used by commit-graph feature</summary>
	public const string CONFIG_COMMIT_GRAPH = "commitGraph";

	/// <summary>The "trustPackedRefsStat" key</summary>
	public const string CONFIG_KEY_TRUST_PACKED_REFS_STAT = "trustPackedRefsStat";

	/// <summary>The "trustLooseRefStat" key</summary>
	public const string CONFIG_KEY_TRUST_LOOSE_REF_STAT = "trustLooseRefStat";

	/// <summary>The "trustLooseRefStat" key</summary>
	public const string CONFIG_KEY_TRUST_PACK_STAT = "trustPackStat";

	/// <summary>The "trustLooseObjectFileStat" key</summary>
	public const string CONFIG_KEY_TRUST_LOOSE_OBJECT_STAT = "trustLooseObjectStat";

	/// <summary>The "trustTablesListStat" key</summary>
	public const string CONFIG_KEY_TRUST_TABLESLIST_STAT = "trustTablesListStat";

	/// <summary>The "pack.preserveOldPacks" key</summary>
	public const string CONFIG_KEY_PRESERVE_OLD_PACKS = "preserveoldpacks";

	/// <summary>The "pack.prunePreserved" key</summary>
	public const string CONFIG_KEY_PRUNE_PRESERVED = "prunepreserved";

	/// <summary>The "commitGraph" section</summary>
	public const string CONFIG_COMMIT_GRAPH_SECTION = "commitGraph";

	/// <summary>The "writeChangedPaths" key</summary>
	public const string CONFIG_KEY_WRITE_CHANGED_PATHS = "writeChangedPaths";

	/// <summary>The "changedPathsVersion" key</summary>
	public const string CONFIG_KEY_CHANGED_PATHS_VERSION = "changedPathsVersion";

	/// <summary>The "readChangedPaths" key</summary>
	public const string CONFIG_KEY_READ_CHANGED_PATHS = "readChangedPaths";

	/// <summary>The "useObjectSizeIndex" key</summary>
	public const string CONFIG_KEY_USE_OBJECT_SIZE_INDEX = "useObjectSizeIndex";

	/// <summary>The "loadRevIndexInParallel" key</summary>
	public const string CONFIG_KEY_LOAD_REV_INDEX_IN_PARALLEL = "loadRevIndexInParallel";

	/// <summary>The "reftable" section</summary>
	public const string CONFIG_REFTABLE_SECTION = "reftable";

	/// <summary>The "autorefresh" key</summary>
	public const string CONFIG_KEY_AUTOREFRESH = "autorefresh";

	/// <summary>The "multiPackIndex" key</summary>
	public const string CONFIG_KEY_MULTIPACKINDEX = "multiPackIndex";

	/// <summary>The "packRefs" key</summary>
	public const string CONFIG_KEY_PACK_REFS = "packRefs";
}
