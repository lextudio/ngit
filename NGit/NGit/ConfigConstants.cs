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
	[Sharpen.JavaName("CONFIG_CORE_SECTION")] public const string ConfigCoreSection = "core";

	/// <summary>The "branch" section</summary>
	[Sharpen.JavaName("CONFIG_BRANCH_SECTION")] public const string ConfigBranchSection = "branch";

	/// <summary>The "remote" section</summary>
	[Sharpen.JavaName("CONFIG_REMOTE_SECTION")] public const string ConfigRemoteSection = "remote";

	/// <summary>The "diff" section</summary>
	[Sharpen.JavaName("CONFIG_DIFF_SECTION")] public const string ConfigDiffSection = "diff";

	/// <summary>The "tool" key within "diff" or "merge" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_TOOL")] public const string ConfigKeyTool = "tool";

	/// <summary>The "guitool" key within "diff" or "merge" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_GUITOOL")] public const string ConfigKeyGuitool = "guitool";

	/// <summary>The "difftool" section</summary>
	[Sharpen.JavaName("CONFIG_DIFFTOOL_SECTION")] public const string ConfigDifftoolSection = "difftool";

	/// <summary>The "prompt" key within "difftool" or "mergetool" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_PROMPT")] public const string ConfigKeyPrompt = "prompt";

	/// <summary>
	/// The "trustExitCode" key within "difftool" or "mergetool.&lt;name&gt;."
	/// section
	/// </summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_EXIT_CODE")] public const string ConfigKeyTrustExitCode = "trustExitCode";

	/// <summary>The "cmd" key within "difftool.*." or "mergetool.*." section</summary>
	[Sharpen.JavaName("CONFIG_KEY_CMD")] public const string ConfigKeyCmd = "cmd";

	/// <summary>The "dfs" section</summary>
	[Sharpen.JavaName("CONFIG_DFS_SECTION")] public const string ConfigDfsSection = "dfs";

	/// <summary>The dfs cache subsection prefix.</summary>
	[Sharpen.JavaName("CONFIG_DFS_CACHE_PREFIX")] public const string ConfigDfsCachePrefix = "dfs.";

	/// <summary>The "receive" section</summary>
	[Sharpen.JavaName("CONFIG_RECEIVE_SECTION")] public const string ConfigReceiveSection = "receive";

	/// <summary>The "user" section</summary>
	[Sharpen.JavaName("CONFIG_USER_SECTION")] public const string ConfigUserSection = "user";

	/// <summary>The "gerrit" section</summary>
	[Sharpen.JavaName("CONFIG_GERRIT_SECTION")] public const string ConfigGerritSection = "gerrit";

	/// <summary>The "workflow" section</summary>
	[Sharpen.JavaName("CONFIG_WORKFLOW_SECTION")] public const string ConfigWorkflowSection = "workflow";

	/// <summary>The "submodule" section</summary>
	[Sharpen.JavaName("CONFIG_SUBMODULE_SECTION")] public const string ConfigSubmoduleSection = "submodule";

	/// <summary>The "rebase" section</summary>
	[Sharpen.JavaName("CONFIG_REBASE_SECTION")] public const string ConfigRebaseSection = "rebase";

	/// <summary>The "gc" section</summary>
	[Sharpen.JavaName("CONFIG_GC_SECTION")] public const string ConfigGcSection = "gc";

	/// <summary>The "repack" section</summary>
	[Sharpen.JavaName("CONFIG_REPACK_SECTION")] public const string ConfigRepackSection = "repack";

	/// <summary>The "pack" section</summary>
	[Sharpen.JavaName("CONFIG_PACK_SECTION")] public const string ConfigPackSection = "pack";

	/// <summary>The "fetch" section</summary>
	[Sharpen.JavaName("CONFIG_FETCH_SECTION")] public const string ConfigFetchSection = "fetch";

	/// <summary>The "pull" section</summary>
	[Sharpen.JavaName("CONFIG_PULL_SECTION")] public const string ConfigPullSection = "pull";

	/// <summary>The "merge" section</summary>
	[Sharpen.JavaName("CONFIG_MERGE_SECTION")] public const string ConfigMergeSection = "merge";

	/// <summary>The "mergetool" section</summary>
	[Sharpen.JavaName("CONFIG_MERGETOOL_SECTION")] public const string ConfigMergetoolSection = "mergetool";

	/// <summary>The "keepBackup" key within "mergetool" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_KEEP_BACKUP")] public const string ConfigKeyKeepBackup = "keepBackup";

	/// <summary>The "keepTemporaries" key within "mergetool" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_KEEP_TEMPORARIES")] public const string ConfigKeyKeepTemporaries = "keepTemporaries";

	/// <summary>The "writeToTemp" key within "mergetool" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_WRITE_TO_TEMP")] public const string ConfigKeyWriteToTemp = "writeToTemp";

	/// <summary>The "filter" section</summary>
	[Sharpen.JavaName("CONFIG_FILTER_SECTION")] public const string ConfigFilterSection = "filter";

	/// <summary>The "gpg" section</summary>
	[Sharpen.JavaName("CONFIG_GPG_SECTION")] public const string ConfigGpgSection = "gpg";

	/// <summary>The "protocol" section</summary>
	[Sharpen.JavaName("CONFIG_PROTOCOL_SECTION")] public const string ConfigProtocolSection = "protocol";

	/// <summary>The "format" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_FORMAT")] public const string ConfigKeyFormat = "format";

	/// <summary>The "program" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PROGRAM")] public const string ConfigKeyProgram = "program";

	/// <summary>The "signingKey" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_SIGNINGKEY")] public const string ConfigKeySigningkey = "signingKey";

	/// <summary>The "ssh" subsection key.</summary>
	[Sharpen.JavaName("CONFIG_SSH_SUBSECTION")] public const string ConfigSshSubsection = "ssh";

	/// <summary>The "defaultKeyCommand" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_SSH_DEFAULT_KEY_COMMAND")] public const string ConfigKeySshDefaultKeyCommand = "defaultKeyCommand";

	/// <summary>The "allowedSignersFile" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_SSH_ALLOWED_SIGNERS_FILE")] public const string ConfigKeySshAllowedSignersFile = "allowedSignersFile";

	/// <summary>The "revocationFile" key,</summary>
	[Sharpen.JavaName("CONFIG_KEY_SSH_REVOCATION_FILE")] public const string ConfigKeySshRevocationFile = "revocationFile";

	/// <summary>The "commit" section</summary>
	[Sharpen.JavaName("CONFIG_COMMIT_SECTION")] public const string ConfigCommitSection = "commit";

	/// <summary>The "template" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_COMMIT_TEMPLATE")] public const string ConfigKeyCommitTemplate = "template";

	/// <summary>The "tag" section</summary>
	[Sharpen.JavaName("CONFIG_TAG_SECTION")] public const string ConfigTagSection = "tag";

	/// <summary>The "cleanup" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CLEANUP")] public const string ConfigKeyCleanup = "cleanup";

	/// <summary>The "gpgSign" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_GPGSIGN")] public const string ConfigKeyGpgsign = "gpgSign";

	/// <summary>The "forceSignAnnotated" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_FORCE_SIGN_ANNOTATED")] public const string ConfigKeyForceSignAnnotated = "forceSignAnnotated";

	/// <summary>The "commentChar" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_COMMENT_CHAR")] public const string ConfigKeyCommentChar = "commentChar";

	/// <summary>The "hooksPath" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_HOOKS_PATH")] public const string ConfigKeyHooksPath = "hooksPath";

	/// <summary>The "quotePath" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_QUOTE_PATH")] public const string ConfigKeyQuotePath = "quotePath";

	/// <summary>The "algorithm" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_ALGORITHM")] public const string ConfigKeyAlgorithm = "algorithm";

	/// <summary>The "autocrlf" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOCRLF")] public const string ConfigKeyAutocrlf = "autocrlf";

	/// <summary>The "auto" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTO")] public const string ConfigKeyAuto = "auto";

	/// <summary>The "autogc" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOGC")] public const string ConfigKeyAutogc = "autogc";

	/// <summary>The "autopacklimit" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOPACKLIMIT")] public const string ConfigKeyAutopacklimit = "autopacklimit";

	/// <summary>The "eol" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_EOL")] public const string ConfigKeyEol = "eol";

	/// <summary>The "bare" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BARE")] public const string ConfigKeyBare = "bare";

	/// <summary>The "excludesfile" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_EXCLUDESFILE")] public const string ConfigKeyExcludesfile = "excludesfile";

	/// <summary>The "attributesfile" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_ATTRIBUTESFILE")] public const string ConfigKeyAttributesfile = "attributesfile";

	/// <summary>The "filemode" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_FILEMODE")] public const string ConfigKeyFilemode = "filemode";

	/// <summary>The "logallrefupdates" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_LOGALLREFUPDATES")] public const string ConfigKeyLogallrefupdates = "logallrefupdates";

	/// <summary>The "repositoryformatversion" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REPO_FORMAT_VERSION")] public const string ConfigKeyRepoFormatVersion = "repositoryformatversion";

	/// <summary>The "worktree" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WORKTREE")] public const string ConfigKeyWorktree = "worktree";

	/// <summary>The "blockLimit" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BLOCK_LIMIT")] public const string ConfigKeyBlockLimit = "blockLimit";

	/// <summary>The "blockSize" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BLOCK_SIZE")] public const string ConfigKeyBlockSize = "blockSize";

	/// <summary>The "concurrencyLevel" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CONCURRENCY_LEVEL")] public const string ConfigKeyConcurrencyLevel = "concurrencyLevel";

	/// <summary>The "deltaBaseCacheLimit" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DELTA_BASE_CACHE_LIMIT")] public const string ConfigKeyDeltaBaseCacheLimit = "deltaBaseCacheLimit";

	/// <summary>The "packExtensions" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACK_EXTENSIONS")] public const string ConfigKeyPackExtensions = "packExtensions";

	/// <summary>The "symlinks" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_SYMLINKS")] public const string ConfigKeySymlinks = "symlinks";

	/// <summary>The "streamFileThreshold" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_STREAM_FILE_THRESHOLD")] public const string ConfigKeyStreamFileThreshold = "streamFileThreshold";

	/// <summary>The "packedGitMmap" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_GIT_MMAP")] public const string ConfigKeyPackedGitMmap = "packedgitmmap";

	/// <summary>The "packedGitWindowSize" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_GIT_WINDOWSIZE")] public const string ConfigKeyPackedGitWindowsize = "packedgitwindowsize";

	/// <summary>The "packedGitLimit" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_GIT_LIMIT")] public const string ConfigKeyPackedGitLimit = "packedgitlimit";

	/// <summary>The "packedGitOpenFiles" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_GIT_OPENFILES")] public const string ConfigKeyPackedGitOpenfiles = "packedgitopenfiles";

	/// <summary>The "packedGitUseStrongRefs" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_GIT_USE_STRONGREFS")] public const string ConfigKeyPackedGitUseStrongrefs = "packedgitusestrongrefs";

	/// <summary>The "packedIndexGitUseStrongRefs" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACKED_INDEX_GIT_USE_STRONGREFS")] public const string ConfigKeyPackedIndexGitUseStrongrefs = "packedindexgitusestrongrefs";

	/// <summary>The "remote" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REMOTE")] public const string ConfigKeyRemote = "remote";

	/// <summary>The "pushRemote" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_PUSH_REMOTE")] public const string ConfigKeyPushRemote = "pushRemote";

	/// <summary>The "pushDefault" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_PUSH_DEFAULT")] public const string ConfigKeyPushDefault = "pushDefault";

	/// <summary>The "merge" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MERGE")] public const string ConfigKeyMerge = "merge";

	/// <summary>The "rebase" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REBASE")] public const string ConfigKeyRebase = "rebase";

	/// <summary>The "checkout" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CHECKOUT")] public const string ConfigKeyCheckout = "checkout";

	/// <summary>The "url" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_URL")] public const string ConfigKeyUrl = "url";

	/// <summary>The "autosetupmerge" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOSETUPMERGE")] public const string ConfigKeyAutosetupmerge = "autosetupmerge";

	/// <summary>The "autosetuprebase" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOSETUPREBASE")] public const string ConfigKeyAutosetuprebase = "autosetuprebase";

	/// <summary>The "autostash" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOSTASH")] public const string ConfigKeyAutostash = "autostash";

	/// <summary>The "name" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_NAME")] public const string ConfigKeyName = "name";

	/// <summary>The "email" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_EMAIL")] public const string ConfigKeyEmail = "email";

	/// <summary>The "false" key (used to configure <see cref="ConfigConstants.ConfigKeyAutosetupmerge"/></summary>
	[Sharpen.JavaName("CONFIG_KEY_FALSE")] public const string ConfigKeyFalse = "false";

	/// <summary>The "true" key (used to configure <see cref="ConfigConstants.ConfigKeyAutosetupmerge"/></summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUE")] public const string ConfigKeyTrue = "true";

	/// <summary>
	/// The "always" key (used to configure <see cref="ConfigConstants.ConfigKeyAutosetuprebase"/>
	/// and <see cref="ConfigConstants.ConfigKeyAutosetupmerge"/>
	/// </summary>
	[Sharpen.JavaName("CONFIG_KEY_ALWAYS")] public const string ConfigKeyAlways = "always";

	/// <summary>The "never" key (used to configure <see cref="ConfigConstants.ConfigKeyAutosetuprebase"/></summary>
	[Sharpen.JavaName("CONFIG_KEY_NEVER")] public const string ConfigKeyNever = "never";

	/// <summary>The "local" key (used to configure <see cref="ConfigConstants.ConfigKeyAutosetuprebase"/></summary>
	[Sharpen.JavaName("CONFIG_KEY_LOCAL")] public const string ConfigKeyLocal = "local";

	/// <summary>The "createchangeid" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CREATECHANGEID")] public const string ConfigKeyCreatechangeid = "createchangeid";

	/// <summary>The "defaultsourceref" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DEFBRANCHSTARTPOINT")] public const string ConfigKeyDefbranchstartpoint = "defbranchstartpoint";

	/// <summary>The "path" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PATH")] public const string ConfigKeyPath = "path";

	/// <summary>The "update" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_UPDATE")] public const string ConfigKeyUpdate = "update";

	/// <summary>The "ignore" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_IGNORE")] public const string ConfigKeyIgnore = "ignore";

	/// <summary>The "compression" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_COMPRESSION")] public const string ConfigKeyCompression = "compression";

	/// <summary>The "indexversion" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_INDEXVERSION")] public const string ConfigKeyIndexversion = "indexversion";

	/// <summary>The "skiphash" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_SKIPHASH")] public const string ConfigKeySkiphash = "skiphash";

	/// <summary>The "hidedotfiles" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_HIDEDOTFILES")] public const string ConfigKeyHidedotfiles = "hidedotfiles";

	/// <summary>The "dirnogitlinks" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DIRNOGITLINKS")] public const string ConfigKeyDirnogitlinks = "dirNoGitLinks";

	/// <summary>The "ignorecase" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_IGNORECASE")] public const string ConfigKeyIgnorecase = "ignorecase";

	/// <summary>The "precomposeunicode" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRECOMPOSEUNICODE")] public const string ConfigKeyPrecomposeunicode = "precomposeunicode";

	/// <summary>The "pruneexpire" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRUNEEXPIRE")] public const string ConfigKeyPruneexpire = "pruneexpire";

	/// <summary>The "prunepackexpire" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRUNEPACKEXPIRE")] public const string ConfigKeyPrunepackexpire = "prunepackexpire";

	/// <summary>The "logexpiry" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_LOGEXPIRY")] public const string ConfigKeyLogexpiry = "logExpiry";

	/// <summary>The "autodetach" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTODETACH")] public const string ConfigKeyAutodetach = "autoDetach";

	/// <summary>The "aggressiveDepth" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AGGRESSIVE_DEPTH")] public const string ConfigKeyAggressiveDepth = "aggressiveDepth";

	/// <summary>The "aggressiveWindow" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AGGRESSIVE_WINDOW")] public const string ConfigKeyAggressiveWindow = "aggressiveWindow";

	/// <summary>The "mergeoptions" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MERGEOPTIONS")] public const string ConfigKeyMergeoptions = "mergeoptions";

	/// <summary>The "ff" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_FF")] public const string ConfigKeyFf = "ff";

	/// <summary>The "conflictStyle" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_CONFLICTSTYLE")] public const string ConfigKeyConflictstyle = "conflictStyle";

	/// <summary>The "checkstat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CHECKSTAT")] public const string ConfigKeyCheckstat = "checkstat";

	/// <summary>The "renamelimit" key in the "diff" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_RENAMELIMIT")] public const string ConfigKeyRenamelimit = "renamelimit";

	/// <summary>The "trustfolderstat" key in the "core" section</summary>
	/// <remarks>Deprecated. use {CONFIG_KEY_TRUST_STAT} instead</remarks>
	[Sharpen.JavaName("CONFIG_KEY_TRUSTFOLDERSTAT")] public const string ConfigKeyTrustfolderstat = "trustfolderstat";

	/// <summary>The "trustfilestat" key in the "core"section</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_STAT")] public const string ConfigKeyTrustStat = "truststat";

	/// <summary>The "supportsAtomicFileCreation" key in the "core" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_SUPPORTSATOMICFILECREATION")] public const string ConfigKeySupportsatomicfilecreation = "supportsatomicfilecreation";

	/// <summary>The "sha1Implementation" key in the "core" section</summary>
	[Sharpen.JavaName("SHA1_IMPLEMENTATION")] public const string Sha1Implementation = "sha1implementation";

	/// <summary>The "noprefix" key in the "diff" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_NOPREFIX")] public const string ConfigKeyNoprefix = "noprefix";

	/// <summary>A "renamelimit" value in the "diff" section</summary>
	[Sharpen.JavaName("CONFIG_RENAMELIMIT_COPY")] public const string ConfigRenamelimitCopy = "copy";

	/// <summary>A "renamelimit" value in the "diff" section</summary>
	[Sharpen.JavaName("CONFIG_RENAMELIMIT_COPIES")] public const string ConfigRenamelimitCopies = "copies";

	/// <summary>The "renames" key in the "diff" section</summary>
	[Sharpen.JavaName("CONFIG_KEY_RENAMES")] public const string ConfigKeyRenames = "renames";

	/// <summary>
	/// The "inCoreLimit" key in the "merge" section. It's a size limit (bytes) used to
	/// control a file to be stored in <c>Heap</c> or <c>LocalFile</c> during the merge.
	/// </summary>
	[Sharpen.JavaName("CONFIG_KEY_IN_CORE_LIMIT")] public const string ConfigKeyInCoreLimit = "inCoreLimit";

	/// <summary>The "prune" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRUNE")] public const string ConfigKeyPrune = "prune";

	/// <summary>The "streamBuffer" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_STREAM_BUFFER")] public const string ConfigKeyStreamBuffer = "streamBuffer";

	/// <summary>The "streamRatio" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_STREAM_RATIO")] public const string ConfigKeyStreamRatio = "streamRatio";

	/// <summary>
	/// Flag in the filter section whether to use JGit's implementations of
	/// filters and hooks
	/// </summary>
	[Sharpen.JavaName("CONFIG_KEY_USEJGITBUILTIN")] public const string ConfigKeyUsejgitbuiltin = "useJGitBuiltin";

	/// <summary>The "fetchRecurseSubmodules" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_FETCH_RECURSE_SUBMODULES")] public const string ConfigKeyFetchRecurseSubmodules = "fetchRecurseSubmodules";

	/// <summary>The "recurseSubmodules" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_RECURSE_SUBMODULES")] public const string ConfigKeyRecurseSubmodules = "recurseSubmodules";

	/// <summary>The "required" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REQUIRED")] public const string ConfigKeyRequired = "required";

	/// <summary>The "lfs" section</summary>
	[Sharpen.JavaName("CONFIG_SECTION_LFS")] public const string ConfigSectionLfs = "lfs";

	/// <summary>The "i18n" section</summary>
	[Sharpen.JavaName("CONFIG_SECTION_I18N")] public const string ConfigSectionI18n = "i18n";

	/// <summary>The "commitEncoding" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_COMMIT_ENCODING")] public const string ConfigKeyCommitEncoding = "commitEncoding";

	/// <summary>The "logOutputEncoding" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_LOG_OUTPUT_ENCODING")] public const string ConfigKeyLogOutputEncoding = "logOutputEncoding";

	/// <summary>The "filesystem" section</summary>
	[Sharpen.JavaName("CONFIG_FILESYSTEM_SECTION")] public const string ConfigFilesystemSection = "filesystem";

	/// <summary>The "timestampResolution" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TIMESTAMP_RESOLUTION")] public const string ConfigKeyTimestampResolution = "timestampResolution";

	/// <summary>The "minRacyThreshold" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MIN_RACY_THRESHOLD")] public const string ConfigKeyMinRacyThreshold = "minRacyThreshold";

	/// <summary>The "refStorage" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REF_STORAGE")] public const string ConfigKeyRefStorage = "refStorage";

	/// <summary>The "extensions" section</summary>
	[Sharpen.JavaName("CONFIG_EXTENSIONS_SECTION")] public const string ConfigExtensionsSection = "extensions";

	/// <summary>The extensions.refStorage key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REFSTORAGE")] public const string ConfigKeyRefstorage = "refStorage";

	/// <summary>The "reftable" refStorage format</summary>
	[Sharpen.JavaName("CONFIG_REF_STORAGE_REFTABLE")] public const string ConfigRefStorageReftable = "reftable";

	/// <summary>The "files" refStorage format</summary>
	[Sharpen.JavaName("CONFIG_REF_STORAGE_FILES")] public const string ConfigRefStorageFiles = "files";

	/// <summary>The "jmx" section</summary>
	[Sharpen.JavaName("CONFIG_JMX_SECTION")] public const string ConfigJmxSection = "jmx";

	/// <summary>The "pack.bigfilethreshold" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BIGFILE_THRESHOLD")] public const string ConfigKeyBigfileThreshold = "bigfilethreshold";

	/// <summary>The "pack.bitmapContiguousCommitCount" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_CONTIGUOUS_COMMIT_COUNT")] public const string ConfigKeyBitmapContiguousCommitCount = "bitmapcontiguouscommitcount";

	/// <summary>The "pack.bitmapDistantCommitSpan" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_DISTANT_COMMIT_SPAN")] public const string ConfigKeyBitmapDistantCommitSpan = "bitmapdistantcommitspan";

	/// <summary>The "pack.bitmapExcessiveBranchCount" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_COUNT")] public const string ConfigKeyBitmapExcessiveBranchCount = "bitmapexcessivebranchcount";

	/// <summary>The "pack.bitmapExcessiveBranchTipCount" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_EXCESSIVE_BRANCH_TIP_COUNT")] public const string ConfigKeyBitmapExcessiveBranchTipCount = "bitmapexcessivebranchtipcount";

	/// <summary>The "pack.bitmapExcludedRefsPrefixes" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_EXCLUDED_REFS_PREFIXES")] public const string ConfigKeyBitmapExcludedRefsPrefixes = "bitmapexcludedrefsprefixes";

	/// <summary>The "pack.bitmapInactiveBranchAgeInDays" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_INACTIVE_BRANCH_AGE_INDAYS")] public const string ConfigKeyBitmapInactiveBranchAgeIndays = "bitmapinactivebranchageindays";

	/// <summary>The "pack.bitmapRecentCommitCount" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_RECENT_COMMIT_COUNT")] public const string ConfigKeyBitmapRecentCommitCount = "bitmaprecentcommitcount";

	/// <summary>The "pack.bitmapRecentCommitSpan" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BITMAP_RECENT_COMMIT_SPAN")] public const string ConfigKeyBitmapRecentCommitSpan = "bitmaprecentcommitspan";

	/// <summary>The "pack.writeReverseIndex" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WRITE_REVERSE_INDEX")] public const string ConfigKeyWriteReverseIndex = "writeReverseIndex";

	/// <summary>The "pack.buildBitmaps" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_BUILD_BITMAPS")] public const string ConfigKeyBuildBitmaps = "buildbitmaps";

	/// <summary>The "pack.cutDeltaChains" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CUT_DELTACHAINS")] public const string ConfigKeyCutDeltachains = "cutdeltachains";

	/// <summary>The "pack.deltaCacheLimit" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DELTA_CACHE_LIMIT")] public const string ConfigKeyDeltaCacheLimit = "deltacachelimit";

	/// <summary>The "pack.deltaCacheSize" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DELTA_CACHE_SIZE")] public const string ConfigKeyDeltaCacheSize = "deltacachesize";

	/// <summary>The "pack.deltaCompression" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DELTA_COMPRESSION")] public const string ConfigKeyDeltaCompression = "deltacompression";

	/// <summary>The "pack.depth" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DEPTH")] public const string ConfigKeyDepth = "depth";

	/// <summary>The "pack.minSizePreventRacyPack" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MIN_SIZE_PREVENT_RACYPACK")] public const string ConfigKeyMinSizePreventRacypack = "minsizepreventracypack";

	/// <summary>The "pack.reuseDeltas" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REUSE_DELTAS")] public const string ConfigKeyReuseDeltas = "reusedeltas";

	/// <summary>The "pack.reuseObjects" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_REUSE_OBJECTS")] public const string ConfigKeyReuseObjects = "reuseobjects";

	/// <summary>The "pack.singlePack" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_SINGLE_PACK")] public const string ConfigKeySinglePack = "singlepack";

	/// <summary>The "pack.threads" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_THREADS")] public const string ConfigKeyThreads = "threads";

	/// <summary>The "pack.waitPreventRacyPack" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WAIT_PREVENT_RACYPACK")] public const string ConfigKeyWaitPreventRacypack = "waitpreventracypack";

	/// <summary>The "pack.window" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WINDOW")] public const string ConfigKeyWindow = "window";

	/// <summary>The "pack.windowMemory" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WINDOW_MEMORY")] public const string ConfigKeyWindowMemory = "windowmemory";

	/// <summary>the "pack.minBytesForObjSizeIndex" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MIN_BYTES_OBJ_SIZE_INDEX")] public const string ConfigKeyMinBytesObjSizeIndex = "minBytesForObjSizeIndex";

	/// <summary>The "repack.packKeptObjects" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACK_KEPT_OBJECTS")] public const string ConfigKeyPackKeptObjects = "packkeptobjects";

	/// <summary>The "feature" section</summary>
	[Sharpen.JavaName("CONFIG_FEATURE_SECTION")] public const string ConfigFeatureSection = "feature";

	/// <summary>The "feature.manyFiles" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MANYFILES")] public const string ConfigKeyManyfiles = "manyFiles";

	/// <summary>The "index" section</summary>
	[Sharpen.JavaName("CONFIG_INDEX_SECTION")] public const string ConfigIndexSection = "index";

	/// <summary>The "version" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_VERSION")] public const string ConfigKeyVersion = "version";

	/// <summary>The "init" section</summary>
	[Sharpen.JavaName("CONFIG_INIT_SECTION")] public const string ConfigInitSection = "init";

	/// <summary>The "defaultBranch" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_DEFAULT_BRANCH")] public const string ConfigKeyDefaultBranch = "defaultbranch";

	/// <summary>The "init.defaultRefFormat" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_DEFAULT_REF_FORMAT")] public const string ConfigKeyDefaultRefFormat = "defaultRefFormat";

	/// <summary>The "pack.searchForReuseTimeout" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_SEARCH_FOR_REUSE_TIMEOUT")] public const string ConfigKeySearchForReuseTimeout = "searchforreusetimeout";

	/// <summary>The "push" section.</summary>
	[Sharpen.JavaName("CONFIG_PUSH_SECTION")] public const string ConfigPushSection = "push";

	/// <summary>The "default" key.</summary>
	[Sharpen.JavaName("CONFIG_KEY_DEFAULT")] public const string ConfigKeyDefault = "default";

	/// <summary>The "abbrev" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_ABBREV")] public const string ConfigKeyAbbrev = "abbrev";

	/// <summary>The "writeCommitGraph" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WRITE_COMMIT_GRAPH")] public const string ConfigKeyWriteCommitGraph = "writeCommitGraph";

	/// <summary>The "commitGraph" used by commit-graph feature</summary>
	[Sharpen.JavaName("CONFIG_COMMIT_GRAPH")] public const string ConfigCommitGraph = "commitGraph";

	/// <summary>The "trustPackedRefsStat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_PACKED_REFS_STAT")] public const string ConfigKeyTrustPackedRefsStat = "trustPackedRefsStat";

	/// <summary>The "trustLooseRefStat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_LOOSE_REF_STAT")] public const string ConfigKeyTrustLooseRefStat = "trustLooseRefStat";

	/// <summary>The "trustLooseRefStat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_PACK_STAT")] public const string ConfigKeyTrustPackStat = "trustPackStat";

	/// <summary>The "trustLooseObjectFileStat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_LOOSE_OBJECT_STAT")] public const string ConfigKeyTrustLooseObjectStat = "trustLooseObjectStat";

	/// <summary>The "trustTablesListStat" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_TRUST_TABLESLIST_STAT")] public const string ConfigKeyTrustTableslistStat = "trustTablesListStat";

	/// <summary>The "pack.preserveOldPacks" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRESERVE_OLD_PACKS")] public const string ConfigKeyPreserveOldPacks = "preserveoldpacks";

	/// <summary>The "pack.prunePreserved" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PRUNE_PRESERVED")] public const string ConfigKeyPrunePreserved = "prunepreserved";

	/// <summary>The "commitGraph" section</summary>
	[Sharpen.JavaName("CONFIG_COMMIT_GRAPH_SECTION")] public const string ConfigCommitGraphSection = "commitGraph";

	/// <summary>The "writeChangedPaths" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_WRITE_CHANGED_PATHS")] public const string ConfigKeyWriteChangedPaths = "writeChangedPaths";

	/// <summary>The "changedPathsVersion" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_CHANGED_PATHS_VERSION")] public const string ConfigKeyChangedPathsVersion = "changedPathsVersion";

	/// <summary>The "readChangedPaths" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_READ_CHANGED_PATHS")] public const string ConfigKeyReadChangedPaths = "readChangedPaths";

	/// <summary>The "useObjectSizeIndex" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_USE_OBJECT_SIZE_INDEX")] public const string ConfigKeyUseObjectSizeIndex = "useObjectSizeIndex";

	/// <summary>The "loadRevIndexInParallel" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_LOAD_REV_INDEX_IN_PARALLEL")] public const string ConfigKeyLoadRevIndexInParallel = "loadRevIndexInParallel";

	/// <summary>The "reftable" section</summary>
	[Sharpen.JavaName("CONFIG_REFTABLE_SECTION")] public const string ConfigReftableSection = "reftable";

	/// <summary>The "autorefresh" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_AUTOREFRESH")] public const string ConfigKeyAutorefresh = "autorefresh";

	/// <summary>The "multiPackIndex" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_MULTIPACKINDEX")] public const string ConfigKeyMultipackindex = "multiPackIndex";

	/// <summary>The "packRefs" key</summary>
	[Sharpen.JavaName("CONFIG_KEY_PACK_REFS")] public const string ConfigKeyPackRefs = "packRefs";
}
