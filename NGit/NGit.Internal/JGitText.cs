/*
 * Copyright (C) 2010, 2013 Sasa Zivkov <sasa.zivkov@sap.com>
 * Copyright (C) 2012, 2021 Research In Motion Limited and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal;

using Sharpen;
using NLS = NGit.Nls.NLS;
using TranslationBundle = NGit.Nls.TranslationBundle;

/*
 * Translation bundle for JGit core
 */
public class JGitText : TranslationBundle {
	/*
	 * Get an instance of this translation bundle
	 *
	 * @return an instance of this translation bundle
	 */
	public static JGitText Get() {
		return NLS.GetBundleFor<JGitText>(typeof(JGitText));
	}

	// @formatter:off
	/**/
	public string abbreviationLengthMustBeNonNegative;

	/**/
	public string abortingRebase;

	/**/
	public string abortingRebaseFailed;

	/**/
	public string abortingRebaseFailedNoOrigHead;

	/**/
	public string advertisementCameBefore;

	/**/
	public string advertisementOfCameBefore;

	/**/
	public string amazonS3ActionFailed;

	/**/
	public string amazonS3ActionFailedGivingUp;

	/**/
	public string ambiguousObjectAbbreviation;

	/**/
	public string aNewObjectIdIsRequired;

	/**/
	public string anExceptionOccurredWhileTryingToAddTheIdOfHEAD;

	/**/
	public string anSSHSessionHasBeenAlreadyCreated;

	/**/
	public string applyBinaryBaseOidWrong;

	/**/
	public string applyBinaryForInCoreNotSupported;

	/**/
	public string applyBinaryOidTooShort;

	/**/
	public string applyBinaryPatchTypeNotSupported;

	/**/
	public string applyBinaryResultOidWrong;

	/**/
	public string applyPatchDestInvalid;

	/**/
	public string applyPatchSourceInvalid;

	/**/
	public string applyPatchWithoutSourceOnAlreadyExistingSource;

	/**/
	public string applyPatchWithCreationOverAlreadyExistingDestination;

	/**/
	public string applyPatchWithSourceOnNonExistentSource;

	/**/
	public string applyTextPatchCannotApplyHunk;

	/**/
	public string applyTextPatchSingleClearingHunk;

	/**/
	public string applyTextPatchUnorderedHunkApplications;

	/**/
	public string applyTextPatchUnorderedHunks;

	/**/
	public string applyingCommit;

	/**/
	public string archiveFormatAlreadyAbsent;

	/**/
	public string archiveFormatAlreadyRegistered;

	/**/
	public string argumentIsNotAValidCommentString;

	/**/
	public string assumeAtomicCreateNewFile;

	/**/
	public string atLeastOnePathIsRequired;

	/**/
	public string atLeastOnePatternIsRequired;

	/**/
	public string atLeastTwoFiltersNeeded;

	/**/
	public string atomicPushNotSupported;

	/**/
	public string atomicRefUpdatesNotSupported;

	/**/
	public string atomicSymRefNotSupported;

	/**/
	public string authenticationNotSupported;

	/**/
	public string badBase64InputCharacterAt;

	/**/
	public string badEntryDelimiter;

	/**/
	public string badEntryName;

	/**/
	public string badEscape;

	/**/
	public string badGroupHeader;

	/**/
	public string badIgnorePattern;

	/**/
	public string badIgnorePatternFull;

	/**/
	public string badObjectType;

	/**/
	public string badRef;

	/**/
	public string badSectionEntry;

	/**/
	public string badShallowLine;

	/**/
	public string bareRepositoryNoWorkdirAndIndex;

	/**/
	public string base85invalidChar;

	/**/
	public string base85length;

	/**/
	public string base85overflow;

	/**/
	public string base85tooLong;

	/**/
	public string base85tooShort;

	/**/
	public string baseLengthIncorrect;

	/**/
	public string binaryDeltaBaseLengthMismatch;

	/**/
	public string binaryDeltaInvalidOffset;

	/**/
	public string binaryDeltaInvalidResultLength;

	/**/
	public string binaryHunkDecodeError;

	/**/
	public string binaryHunkInvalidLength;

	/**/
	public string binaryHunkLineTooShort;

	/**/
	public string binaryHunkMissingNewline;

	/**/
	public string bitmapMissingObject;

	/**/
	public string bitmapsMustBePrepared;

	/**/
	public string bitmapUseNoopNoListener;

	/**/
	public string blameNotCommittedYet;

	/**/
	public string blameRegionCoverAllLines;

	/**/
	public string blockLimitNotMultipleOfBlockSize;

	/**/
	public string blockLimitNotPositive;

	/**/
	public string blockSizeNotPowerOf2;

	/**/
	public string bothRefTargetsMustNotBeNull;

	/**/
	public string branchNameInvalid;

	/**/
	public string buildingBitmaps;

	/**/
	public string cachedPacksPreventsIndexCreation;

	/**/
	public string cachedPacksPreventsListingObjects;

	/**/
	public string cacheRegionAllOrNoneNull;

	/**/
	public string cannotAccessLastModifiedForSafeDeletion;

	/**/
	public string cannotBeCombined;

	/**/
	public string cannotBeRecursiveWhenTreesAreIncluded;

	/**/
	public string cannotChangeActionOnComment;

	/**/
	public string cannotChangeRefStorageFormat;

	/**/
	public string cannotCheckoutFromUnbornBranch;

	/**/
	public string cannotCheckoutOursSwitchBranch;

	/**/
	public string cannotCombineSquashWithNoff;

	/**/
	public string cannotCombineTopoSortWithTopoKeepBranchTogetherSort;

	/**/
	public string cannotCombineTreeFilterWithRevFilter;

	/**/
	public string cannotCommitOnARepoWithState;

	/**/
	public string cannotCommitWriteTo;

	/**/
	public string cannotConnectPipes;

	/**/
	public string cannotConvertScriptToText;

	/**/
	public string cannotCreateConfig;

	/**/
	public string cannotCreateDirectory;

	/**/
	public string cannotCreateHEAD;

	/**/
	public string cannotCreateIndexfile;

	/**/
	public string cannotCreateTempDir;

	/**/
	public string cannotDeleteCheckedOutBranch;

	/**/
	public string cannotDeleteFile;

	/**/
	public string cannotDeleteObjectsPath;

	/**/
	public string cannotDetermineProxyFor;

	/**/
	public string cannotDownload;

	/**/
	public string cannotEnterObjectsPath;

	/**/
	public string cannotEnterPathFromParent;

	/**/
	public string cannotExecute;

	/**/
	public string cannotFindMergeBaseUsingFirstParent;

	/**/
	public string cannotGet;

	/**/
	public string cannotGetObjectsPath;

	/**/
	public string cannotListObjectsPath;

	/**/
	public string cannotListPackPath;

	/**/
	public string cannotListRefs;

	/**/
	public string cannotLock;

	/**/
	public string cannotLockPackIn;

	/**/
	public string cannotMatchOnEmptyString;

	/**/
	public string cannotMkdirObjectPath;

	/**/
	public string cannotMoveIndexTo;

	/**/
	public string cannotMovePackTo;

	/**/
	public string cannotOpenService;

	/**/
	public string cannotOpenMidx;

	/**/
	public string cannotParseDate;

	/**/
	public string cannotParseGitURIish;

	/**/
	public string cannotPullOnARepoWithState;

	/**/
	public string cannotRead;

	/**/
	public string cannotReadBackDelta;

	/**/
	public string cannotReadBlob;

	/**/
	public string cannotReadByte;

	/**/
	public string cannotReadCommit;

	/**/
	public string cannotReadFile;

	/**/
	public string cannotReadHEAD;

	/**/
	public string cannotReadIndex;

	/**/
	public string cannotReadObject;

	/**/
	public string cannotReadObjectsPath;

	/**/
	public string cannotReadTree;

	/**/
	public string cannotRebaseWithoutCurrentHead;

	/**/
	public string cannotSaveConfig;

	/**/
	public string cannotSquashFixupWithoutPreviousCommit;

	/**/
	public string cannotStoreObjects;

	/**/
	public string cannotResolveUniquelyAbbrevObjectId;

	/**/
	public string cannotUpdateUnbornBranch;

	/**/
	public string cannotWriteObjectsPath;

	/**/
	public string canOnlyCherryPickCommitsWithOneParent;

	/**/
	public string canOnlyRevertCommitsWithOneParent;

	/**/
	public string commitDoesNotHaveGivenParent;

	/**/
	public string cantFindObjectInReversePackIndexForTheSpecifiedOffset;

	/**/
	public string channelMustBeInRange1_255;

	/**/
	public string characterClassIsNotSupported;

	/**/
	public string checkingOutFiles;

	/**/
	public string checkoutConflictWithFile;

	/**/
	public string checkoutConflictWithFiles;

	/**/
	public string checkoutExceededMaxBytes;

	/**/
	public string checkoutExceededMaxFiles;

	/**/
	public string checkoutLimitMustBeNonNegative;

	/**/
	public string checkoutNegativeByteCount;

	/**/
	public string checkoutUnexpectedResult;

	/**/
	public string classCastNotA;

	/**/
	public string cloneNonEmptyDirectory;

	/**/
	public string closeLockTokenFailed;

	/**/
	public string closed;

	/**/
	public string closePidLockFailed;

	/**/
	public string collisionOn;

	/**/
	public string commandClosedStderrButDidntExit;

	/**/
	public string commandRejectedByHook;

	/**/
	public string commandWasCalledInTheWrongState;

	/**/
	public string commitGraphChunkNeeded;

	/**/
	public string commitGraphChunkRepeated;

	/**/
	public string commitGraphChunkUnknown;

	/**/
	public string commitGraphFileIsTooLargeForJgit;

	/**/
	public string commitGraphUnexpectedSize;

	/**/
	public string commitGraphWritingCancelled;

	/**/
	public string commitMessageNotSpecified;

	/**/
	public string commitOnRepoWithoutHEADCurrentlyNotSupported;

	/**/
	public string commitAmendOnInitialNotPossible;

	/**/
	public string commitsHaveAlreadyBeenMarkedAsStart;

	/**/
	public string compressingObjects;

	/**/
	public string computingCommitGeneration;

	/**/
	public string computingPathBloomFilters;

	/**/
	public string configSubsectionContainsNewline;

	/**/
	public string configSubsectionContainsNullByte;

	/**/
	public string configValueContainsNullByte;

	/**/
	public string configHandleIsStale;

	/**/
	public string configHandleMayBeLocked;

	/**/
	public string connectionFailed;

	/**/
	public string connectionTimeOut;

	/**/
	public string contextMustBeNonNegative;

	/**/
	public string cookieFilePathRelative;

	/**/
	public string copyFileFailedNullFiles;

	/**/
	public string corruptCommitGraph;

	/**/
	public string corruptionDetectedReReadingAt;

	/**/
	public string corruptObjectBadDate;

	/**/
	public string corruptObjectBadEmail;

	/**/
	public string corruptObjectBadStream;

	/**/
	public string corruptObjectBadTimezone;

	/**/
	public string corruptObjectDuplicateEntryNames;

	/**/
	public string corruptObjectGarbageAfterSize;

	/**/
	public string corruptObjectIncorrectLength;

	/**/
	public string corruptObjectIncorrectSorting;

	/**/
	public string corruptObjectInvalidModeChar;

	/**/
	public string corruptObjectInvalidModeStartsZero;

	/**/
	public string corruptObjectInvalidMode2;

	/**/
	public string corruptObjectInvalidMode3;

	/**/
	public string corruptObjectInvalidName;

	/**/
	public string corruptObjectInvalidNameAux;

	/**/
	public string corruptObjectInvalidNameCon;

	/**/
	public string corruptObjectInvalidNameCom;

	/**/
	public string corruptObjectInvalidNameEnd;

	/**/
	public string corruptObjectInvalidNameIgnorableUnicode;

	/**/
	public string corruptObjectInvalidNameInvalidUtf8;

	/**/
	public string corruptObjectInvalidNameLpt;

	/**/
	public string corruptObjectInvalidNameNul;

	/**/
	public string corruptObjectInvalidNamePrn;

	/**/
	public string corruptObjectInvalidObject;

	/**/
	public string corruptObjectInvalidParent;

	/**/
	public string corruptObjectInvalidTree;

	/**/
	public string corruptObjectInvalidType;

	/**/
	public string corruptObjectInvalidType2;

	/**/
	public string corruptObjectMissingEmail;

	/**/
	public string corruptObjectNameContainsByte;

	/**/
	public string corruptObjectNameContainsChar;

	/**/
	public string corruptObjectNameContainsNullByte;

	/**/
	public string corruptObjectNameContainsSlash;

	/**/
	public string corruptObjectNameDot;

	/**/
	public string corruptObjectNameDotDot;

	/**/
	public string corruptObjectNameZeroLength;

	/**/
	public string corruptObjectNegativeSize;

	/**/
	public string corruptObjectNoAuthor;

	/**/
	public string corruptObjectNoCommitter;

	/**/
	public string corruptObjectNoHeader;

	/**/
	public string corruptObjectNoObjectHeader;

	/**/
	public string corruptObjectNoTagHeader;

	/**/
	public string corruptObjectNotreeHeader;

	/**/
	public string corruptObjectNoTypeHeader;

	/**/
	public string corruptObjectPackfileChecksumIncorrect;

	/**/
	public string corruptObjectTruncatedInMode;

	/**/
	public string corruptObjectTruncatedInName;

	/**/
	public string corruptObjectTruncatedInObjectId;

	/**/
	public string corruptObjectZeroId;

	/**/
	public string corruptReverseIndexChecksumIncorrect;

	/**/
	public string corruptPack;

	/**/
	public string corruptUseCnt;

	/**/
	public string couldNotFindTabInLine;

	/**/
	public string couldNotFindSixTabsInLine;

	/**/
	public string couldNotGetAdvertisedRef;

	/**/
	public string couldNotGetRepoStatistics;

	/**/
	public string couldNotHashByteArrayWithSha256;

	/**/
	public string couldNotLockHEAD;

	/**/
	public string couldNotPersistCookies;

	/**/
	public string couldNotReadCookieFile;

	/**/
	public string couldNotReadIndexInOneGo;

	/**/
	public string couldNotReadObjectWhileParsingCommit;

	/**/
	public string couldNotRewindToUpstreamCommit;

	/**/
	public string couldNotSignStringWithKey;

	/**/
	public string couldNotURLEncodeToUTF8;

	/**/
	public string countingObjects;

	/**/
	public string createBranchFailedUnknownReason;

	/**/
	public string createBranchUnexpectedResult;

	/**/
	public string createNewFileFailed;

	/**/
	public string createRequiresZeroOldId;

	/**/
	public string credentialPassword;

	/**/
	public string credentialPassphrase;

	/**/
	public string credentialUsername;

	/**/
	public string daemonAlreadyRunning;

	/**/
	public string daysAgo;

	/**/
	public string deepenNotWithDeepen;

	/**/
	public string deepenSinceWithDeepen;

	/**/
	public string deleteBranchUnexpectedResult;

	/**/
	public string deleteFileFailed;

	/**/
	public string deleteLooseRef;

	/**/
	public string deletedOrphanInPackDir;

	/**/
	public string deleteRequiresZeroNewId;

	/**/
	public string deleteTagUnexpectedResult;

	/**/
	public string deletingBranches;

	/**/
	public string deletingNotSupported;

	/**/
	public string deprecatedTrustFolderStat;

	/**/
	public string depthMustBeAt1;

	/**/
	public string depthWithUnshallow;

	/**/
	public string destinationIsNotAWildcard;

	/**/
	public string detachedHeadDetected;

	/**/
	public string diffToolNotGivenError;

	/**/
	public string diffToolNotSpecifiedInGitAttributesError;

	/**/
	public string diffToolNullError;

	/**/
	public string dirCacheDoesNotHaveABackingFile;

	/**/
	public string dirCacheFileIsNotLocked;

	/**/
	public string dirCacheIsNotLocked;

	/**/
	public string DIRCChecksumMismatch;

	/**/
	public string DIRCCorruptLength;

	/**/
	public string DIRCCorruptLengthFirst;

	/**/
	public string DIRCExtensionIsTooLargeAt;

	/**/
	public string DIRCExtensionNotSupportedByThisVersion;

	/**/
	public string DIRCHasTooManyEntries;

	/**/
	public string DIRCUnrecognizedExtendedFlags;

	/**/
	public string downloadCancelled;

	/**/
	public string downloadCancelledDuringIndexing;

	/**/
	public string duplicateAdvertisementsOf;

	/**/
	public string duplicateCacheTablesGiven;

	/**/
	public string duplicatePackExtensionsForCacheTables;

	/**/
	public string duplicatePackExtensionsSet;

	/**/
	public string duplicateRef;

	/**/
	public string duplicateRefAttribute;

	/**/
	public string duplicateRemoteRefUpdateIsIllegal;

	/**/
	public string duplicateStagesNotAllowed;

	/**/
	public string eitherGitDirOrWorkTreeRequired;

	/**/
	public string emptyCommit;

	/**/
	public string emptyPathNotPermitted;

	/**/
	public string emptyRef;

	/**/
	public string encryptionError;

	/**/
	public string encryptionOnlyPBE;

	/**/
	public string endOfFileInEscape;

	/**/
	public string entryNotFoundByPath;

	/**/
	public string enumValueNotSupported0;

	/**/
	public string enumValueNotSupported2;

	/**/
	public string enumValueNotSupported3;

	/**/
	public string enumValuesNotAvailable;

	/**/
	public string errorInPackedRefs;

	/**/
	public string errorInvalidProtocolWantedOldNewRef;

	/**/
	public string errorListing;

	/**/
	public string errorOccurredDuringUnpackingOnTheRemoteEnd;

	/**/
	public string errorReadingInfoRefs;

	/**/
	public string exceptionCaughtDuringExecutionOfHook;

	/**/
	public string exceptionCaughtDuringExecutionOfAddCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfArchiveCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfCherryPickCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfCommitCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfFetchCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfLsRemoteCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfMergeCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfPullCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfPushCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfResetCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfRevertCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfRmCommand;

	/**/
	public string exceptionCaughtDuringExecutionOfTagCommand;

	/**/
	public string exceptionHookExecutionInterrupted;

	/**/
	public string exceptionOccurredDuringAddingOfOptionToALogCommand;

	/**/
	public string exceptionOccurredDuringReadingOfGIT_DIR;

	/**/
	public string exceptionWhileFindingUserHome;

	/**/
	public string exceptionWhileLoadingCommitGraph;

	/**/
	public string exceptionWhileReadingPack;

	/**/
	public string expectedACKNAKFoundEOF;

	/**/
	public string expectedACKNAKGot;

	/**/
	public string expectedBooleanStringValue;

	/**/
	public string expectedCharacterEncodingGuesses;

	/**/
	public string expectedDirectoryNotSubmodule;

	/**/
	public string expectedEOFReceived;

	/**/
	public string expectedGot;

	/**/
	public string expectedLessThanGot;

	/**/
	public string expectedPktLineWithService;

	/**/
	public string expectedReceivedContentType;

	/**/
	public string expectedReportForRefNotReceived;

	/**/
	public string failedAtomicFileCreation;

	/**/
	public string failedCreateLockFile;

	/**/
	public string failedPidLock;

	/**/
	public string failedReadHttpsProtocols;

	/**/
	public string failedToDetermineFilterDefinition;

	/**/
	public string failedToConvert;

	/**/
	public string failedUpdatingRefs;

	/**/
	public string failureDueToOneOfTheFollowing;

	/**/
	public string failureUpdatingFETCH_HEAD;

	/**/
	public string failureUpdatingTrackingRef;

	/**/
	public string fileAlreadyExists;

	/**/
	public string fileCannotBeDeleted;

	/**/
	public string fileIsTooLarge;

	/**/
	public string fileModeNotSetForPath;

	/**/
	public string filterExecutionFailed;

	/**/
	public string filterExecutionFailedRc;

	/**/
	public string filterRequiresCapability;

	/**/
	public string findingCommitsForCommitGraph;

	/**/
	public string findingGarbage;

	/**/
	public string flagIsDisposed;

	/**/
	public string flagNotFromThis;

	/**/
	public string flagsAlreadyCreated;

	/**/
	public string funnyRefname;

	/**/
	public string gcAlreadyRunning;

	/**/
	public string gcFailed;

	/**/
	public string gcTooManyUnpruned;

	/**/
	public string headRequiredToStash;

	/**/
	public string hoursAgo;

	/**/
	public string httpConfigCannotNormalizeURL;

	/**/
	public string httpConfigInvalidURL;

	/**/
	public string httpFactoryInUse;

	/**/
	public string httpPreAuthTooLate;

	/**/
	public string httpUserInfoDecodeError;

	/**/
	public string httpWrongConnectionType;

	/**/
	public string hugeIndexesAreNotSupportedByJgitYet;

	/**/
	public string hunkBelongsToAnotherFile;

	/**/
	public string hunkDisconnectedFromFile;

	/**/
	public string hunkHeaderDoesNotMatchBodyLineCountOf;

	/**/
	public string ignoringFunnyRefLocally;

	/**/
	public string illegalArgumentNotA;

	/**/
	public string illegalCombinationOfArguments;

	/**/
	public string illegalHookName;

	/**/
	public string illegalPackingPhase;

	/**/
	public string illegalTernarySearchTreeKey;

	/**/
	public string illegalTernarySearchTreeValue;

	/**/
	public string incorrectHashFor;

	/**/
	public string incorrectOBJECT_ID_LENGTH;

	/**/
	public string indexFileCorruptedNegativeBucketCount;

	/**/
	public string indexFileIsTooLargeForJgit;

	/**/
	public string indexNumbersNotIncreasing;

	/**/
	public string indexWriteException;

	/**/
	public string initFailedBareRepoDifferentDirs;

	/**/
	public string initFailedDirIsNoDirectory;

	/**/
	public string initFailedGitDirIsNoDirectory;

	/**/
	public string initFailedNonBareRepoSameDirs;

	/**/
	public string inMemoryBufferLimitExceeded;

	/**/
	public string inputDidntMatchLength;

	/**/
	public string inputStreamClosed;

	/**/
	public string inputStreamMustSupportMark;

	/**/
	public string integerValueNotInRange;

	/**/
	public string integerValueNotInRangeSubSection;

	/**/
	public string integerValueOutOfRange;

	/**/
	public string internalRevisionError;

	/**/
	public string internalServerError;

	/**/
	public string interruptedWriting;

	/**/
	public string inTheFuture;

	/**/
	public string invalidAdvertisementOf;

	/**/
	public string invalidAncestryLength;

	/**/
	public string invalidAwsApiSignatureVersion;

	/**/
	public string invalidBooleanValue;

	/**/
	public string invalidChannel;

	/**/
	public string invalidCommitParentNumber;

	/**/
	public string invalidCoreAbbrev;

	/**/
	public string invalidDepth;

	/**/
	public string invalidEncoding;

	/**/
	public string invalidEncryption;

	/**/
	public string invalidExpandWildcard;

	/**/
	public string invalidExtraEdgeListPosition;

	/**/
	public string invalidFilter;

	/**/
	public string invalidGitdirRef;

	/**/
	public string invalidGitModules;

	/**/
	public string invalidGitType;

	/**/
	public string invalidHeaderFormat;

	/**/
	public string invalidHeaderKey;

	/**/
	public string invalidHeaderValue;

	/**/
	public string invalidHexString;

	/**/
	public string invalidHomeDirectory;

	/**/
	public string invalidHooksPath;

	/**/
	public string invalidId;

	/**/
	public string invalidId0;

	/**/
	public string invalidIdLength;

	/**/
	public string invalidIgnoreParamSubmodule;

	/**/
	public string invalidIgnoreRule;

	/**/
	public string invalidIntegerValue;

	/**/
	public string invalidKey;

	/**/
	public string invalidLineInConfigFile;

	/**/
	public string invalidLineInConfigFileWithParam;

	/**/
	public string invalidModeFor;

	/**/
	public string invalidModeForPath;

	/**/
	public string invalidNameContainsDotDot;

	/**/
	public string invalidNegativeAndForce;

	/**/
	public string invalidObject;

	/**/
	public string invalidOldIdSent;

	/**/
	public string invalidPacketLineHeader;

	/**/
	public string invalidPath;

	/**/
	public string invalidPurgeFactor;

	/**/
	public string invalidRedirectLocation;

	/**/
	public string invalidRefAdvertisementLine;

	/**/
	public string invalidReflogRevision;

	/**/
	public string invalidRefName;

	/**/
	public string invalidReftableBlock;

	/**/
	public string invalidReftableCRC;

	/**/
	public string invalidReftableFile;

	/**/
	public string invalidRemote;

	/**/
	public string invalidShallowObject;

	/**/
	public string invalidStageForPath;

	/**/
	public string invalidSystemProperty;

	/**/
	public string invalidTagOption;

	/**/
	public string invalidTimeout;

	/**/
	public string invalidTimestamp;

	/**/
	public string invalidTimeUnitValue2;

	/**/
	public string invalidTimeUnitValue3;

	/**/
	public string invalidTreeZeroLengthName;

	/**/
	public string invalidTrustStat;

	/**/
	public string invalidURL;

	/**/
	public string invalidWildcards;

	/**/
	public string invalidRefSpec;

	/**/
	public string invalidRepositoryStateNoHead;

	/**/
	public string invalidWindowSize;

	/**/
	public string isAStaticFlagAndHasNorevWalkInstance;

	/**/
	public string JRELacksMD5Implementation;

	/**/
	public string kNotInRange;

	/**/
	public string largeObjectExceedsByteArray;

	/**/
	public string largeObjectExceedsLimit;

	/**/
	public string largeObjectException;

	/**/
	public string largeObjectOutOfMemory;

	/**/
	public string lengthExceedsMaximumArraySize;

	/**/
	public string lfsHookConflict;

	/**/
	public string listingAlternates;

	/**/
	public string listingPacks;

	/**/
	public string localObjectsIncomplete;

	/**/
	public string localRefIsMissingObjects;

	/**/
	public string localRepository;

	/**/
	public string lockCountMustBeGreaterOrEqual1;

	/**/
	public string lockAlreadyHeld;

	/**/
	public string lockError;

	/**/
	public string lockFailedRetry;

	/**/
	public string lockOnNotClosed;

	/**/
	public string lockOnNotHeld;

	/**/
	public string lockStreamClosed;

	/**/
	public string lockStreamMultiple;

	/**/
	public string logInconsistentFiletimeDiff;

	/**/
	public string logInvalidDefaultCharset;

	/**/
	public string logLargerFiletimeDiff;

	/**/
	public string logSmallerFiletime;

	/**/
	public string logXDGConfigHomeInvalid;

	/**/
	public string logXDGCacheHomeInvalid;

	/**/
	public string looseObjectHandleIsStale;

	/**/
	public string maxCountMustBeNonNegative;

	/**/
	public string mergeConflictOnNonNoteEntries;

	/**/
	public string mergeConflictOnNotes;

	/**/
	public string mergeStrategyAlreadyExistsAsDefault;

	/**/
	public string mergeStrategyDoesNotSupportHeads;

	/**/
	public string mergeUsingStrategyResultedInDescription;

	/**/
	public string mergeRecursiveConflictsWhenMergingCommonAncestors;

	/**/
	public string mergeRecursiveTooManyMergeBasesFor;

	/**/
	public string mergeToolNotGivenError;

	/**/
	public string mergeToolNullError;

	/**/
	public string messageAndTaggerNotAllowedInUnannotatedTags;

	/**/
	public string midxBitmapWithoutReverseIndex;

	/**/
	public string midxChunkNeeded;

	/**/
	public string midxChunkRepeated;

	/**/
	public string midxChunkTooBig;

	/**/
	public string midxChunkUnknown;

	/**/
	public string minutesAgo;

	/**/
	public string mismatchOffset;

	/**/
	public string mismatchCRC;

	/**/
	public string missingAccesskey;

	/**/
	public string missingAwsRegion;

	/**/
	public string missingConfigurationForKey;

	/**/
	public string missingCookieFile;

	/**/
	public string missingCRC;

	/**/
	public string missingDeltaBase;

	/**/
	public string missingForwardImageInGITBinaryPatch;

	/**/
	public string missingObject;

	/**/
	public string missingPrerequisiteCommits;

	/**/
	public string missingRequiredParameter;

	/**/
	public string missingSecretkey;

	/**/
	public string mixedStagesNotAllowed;

	/**/
	public string mkDirFailed;

	/**/
	public string mkDirsFailed;

	/**/
	public string month;

	/**/
	public string months;

	/**/
	public string monthsAgo;

	/**/
	public string multiPackIndexFileIsTooLargeForJgit;

	/**/
	public string multiPackIndexPackCountMismatch;

	/**/
	public string multiPackIndexUnexpectedSize;

	/**/
	public string multiPackIndexWritingCancelled;

	/**/
	public string multipleMergeBasesFor;

	/**/
	public string nameMustNotBeNullOrEmpty;

	/**/
	public string need2Arguments;

	/**/
	public string newIdMustNotBeNull;

	/**/
	public string newlineInQuotesNotAllowed;

	/**/
	public string noApplyInDelete;

	/**/
	public string noClosingBracket;

	/**/
	public string noCommitsSelectedForShallow;

	/**/
	public string noCredentialsProvider;

	/**/
	public string noHEADExistsAndNoExplicitStartingRevisionWasSpecified;

	/**/
	public string noHMACsupport;

	/**/
	public string noMergeBase;

	/**/
	public string noMergeHeadSpecified;

	/**/
	public string nonBareLinkFilesNotSupported;

	/**/
	public string nonCommitToHeads;

	/**/
	public string noPackExtConfigurationGiven;

	/**/
	public string noPackExtGivenForConfiguration;

	/**/
	public string noPathAttributesFound;

	/**/
	public string noSuchRef;

	/**/
	public string noSuchRefKnown;

	/**/
	public string noSuchSubmodule;

	/**/
	public string notABoolean;

	/**/
	public string notABundle;

	/**/
	public string notACommitGraph;

	/**/
	public string notADIRCFile;

	/**/
	public string notAGitDirectory;

	/**/
	public string notAMIDX;

	/**/
	public string notAPACKFile;

	/**/
	public string notARef;

	/**/
	public string notASCIIString;

	/**/
	public string notAuthorized;

	/**/
	public string notAValidPack;

	/**/
	public string notFound;

	/**/
	public string nothingToFetch;

	/**/
	public string nothingToPush;

	/**/
	public string notMergedExceptionMessage;

	/**/
	public string notShallowedUnshallow;

	/**/
	public string noXMLParserAvailable;

	/**/
	public string nullRevCommit;

	/**/
	public string numberDoesntFit;

	/**/
	public string objectAtHasBadZlibStream;

	/**/
	public string objectIsCorrupt;

	/**/
	public string objectIsCorrupt3;

	/**/
	public string objectIsNotA;

	/**/
	public string objectNotFound;

	/**/
	public string objectNotFoundIn;

	/**/
	public string obtainingCommitsForCherryPick;

	/**/
	public string oldIdMustNotBeNull;

	/**/
	public string onlyOneFetchSupported;

	/**/
	public string onlyOneOperationCallPerConnectionIsSupported;

	/**/
	public string openFilesMustBeAtLeast1;

	/**/
	public string openingConnection;

	/**/
	public string operationCanceled;

	/**/
	public string outputHasAlreadyBeenStarted;

	/**/
	public string overflowedReftableBlock;

	/**/
	public string packChecksumMismatch;

	/**/
	public string packCorruptedWhileWritingToFilesystem;

	/**/
	public string packedRefsHandleIsStale;

	/**/
	public string packetSizeMustBeAtLeast;

	/**/
	public string packetSizeMustBeAtMost;

	/**/
	public string packedRefsCorruptionDetected;

	/**/
	public string packfileCorruptionDetected;

	/**/
	public string packFileInvalid;

	/**/
	public string packfileIsTruncated;

	/**/
	public string packfileIsTruncatedNoParam;

	/**/
	public string packHandleIsStale;

	/**/
	public string packHasUnresolvedDeltas;

	/**/
	public string packInaccessible;

	/**/
	public string packingCancelledDuringObjectsWriting;

	/**/
	public string packObjectCountMismatch;

	/**/
	public string packRefs;

	/**/
	public string packRefsFailed;

	/**/
	public string packRefsSuccessful;

	/**/
	public string packSizeNotSetYet;

	/**/
	public string packTooLargeForIndexVersion1;

	/**/
	public string packWasDeleted;

	/**/
	public string packWriterStatistics;

	/**/
	public string panicCantRenameIndexFile;

	/**/
	public string patchApplyException;

	/**/
	public string patchApplyErrorWithHunk;

	/**/
	public string patchApplyErrorWithoutHunk;

	/**/
	public string patchFormatException;

	/**/
	public string pathNotConfigured;

	/**/
	public string peeledLineBeforeRef;

	/**/
	public string peeledRefIsRequired;

	/**/
	public string peerDidNotSupplyACompleteObjectGraph;

	/**/
	public string personIdentEmailNonNull;

	/**/
	public string personIdentNameNonNull;

	/**/
	public string postCommitHookFailed;

	/**/
	public string precedenceTrustConfig;

	/**/
	public string prefixRemote;

	/**/
	public string problemWithResolvingPushRefSpecsLocally;

	/**/
	public string progressMonUploading;

	/**/
	public string propertyIsAlreadyNonNull;

	/**/
	public string pruneLoosePackedObjects;

	/**/
	public string pruneLooseUnreferencedObjects;

	/**/
	public string pullTaskName;

	/**/
	public string pushCancelled;

	/**/
	public string pushCertificateInvalidField;

	/**/
	public string pushCertificateInvalidFieldValue;

	/**/
	public string pushCertificateInvalidHeader;

	/**/
	public string pushCertificateInvalidSignature;

	/**/
	public string pushCertificateInconsistentPushOptions;

	/**/
	public string pushDefaultNothing;

	/**/
	public string pushDefaultNoUpstream;

	/**/
	public string pushDefaultSimple;

	/**/
	public string pushDefaultTriangularUpstream;

	/**/
	public string pushDefaultUnknown;

	/**/
	public string pushIsNotSupportedForBundleTransport;

	/**/
	public string pushNotPermitted;

	/**/
	public string pushOptionsNotSupported;

	/**/
	public string rawLogMessageDoesNotParseAsLogEntry;

	/**/
	public string readConfigFailed;

	/**/
	public string readShallowFailed;

	/**/
	public string readFileStoreAttributesFailed;

	/**/
	public string readerIsRequired;

	/**/
	public string readingObjectsFromLocalRepositoryFailed;

	/**/
	public string readLastModifiedFailed;

	/**/
	public string readTimedOut;

	/**/
	public string receivePackObjectTooLarge1;

	/**/
	public string receivePackObjectTooLarge2;

	/**/
	public string receivePackInvalidLimit;

	/**/
	public string receivePackTooLarge;

	/**/
	public string receivingObjects;

	/**/
	public string redirectBlocked;

	/**/
	public string redirectHttp;

	/**/
	public string redirectLimitExceeded;

	/**/
	public string redirectLocationMissing;

	/**/
	public string redirectsOff;

	/**/
	public string refAlreadyExists;

	/**/
	public string refAlreadyExists1;

	/**/
	public string reflogEntryNotFound;

	/**/
	public string refNotResolved;

	/**/
	public string reftableDirExists;

	/**/
	public string reftableRecordsMustIncrease;

	/**/
	public string refUpdateReturnCodeWas;

	/**/
	public string remoteBranchNotFound;

	/**/
	public string remoteConfigHasNoURIAssociated;

	/**/
	public string remoteDoesNotHaveSpec;

	/**/
	public string remoteDoesNotSupportSmartHTTPPush;

	/**/
	public string remoteHungUpUnexpectedly;

	/**/
	public string remoteNameCannotBeNull;

	/**/
	public string renameBranchFailedAmbiguous;

	/**/
	public string renameBranchFailedNotABranch;

	/**/
	public string renameBranchFailedUnknownReason;

	/**/
	public string renameBranchUnexpectedResult;

	/**/
	public string renameCancelled;

	/**/
	public string renameFileFailed;

	/**/
	public string renameFileFailedNullFiles;

	/**/
	public string renamesAlreadyFound;

	/**/
	public string renamesBreakingModifies;

	/**/
	public string renamesFindingByContent;

	/**/
	public string renamesFindingExact;

	/**/
	public string renamesRejoiningModifies;

	/**/
	public string repositoryAlreadyExists;

	/**/
	public string repositoryConfigFileInvalid;

	/**/
	public string repositoryIsRequired;

	/**/
	public string repositoryNotFound;

	/**/
	public string repositoryState_applyMailbox;

	/**/
	public string repositoryState_bare;

	/**/
	public string repositoryState_bisecting;

	/**/
	public string repositoryState_conflicts;

	/**/
	public string repositoryState_merged;

	/**/
	public string repositoryState_normal;

	/**/
	public string repositoryState_rebase;

	/**/
	public string repositoryState_rebaseInteractive;

	/**/
	public string repositoryState_rebaseOrApplyMailbox;

	/**/
	public string repositoryState_rebaseWithMerge;

	/**/
	public string requiredHashFunctionNotAvailable;

	/**/
	public string resettingHead;

	/**/
	public string resolvingDeltas;

	/**/
	public string resultLengthIncorrect;

	/**/
	public string rewinding;

	/**/
	public string s3ActionDeletion;

	/**/
	public string s3ActionReading;

	/**/
	public string s3ActionWriting;

	/**/
	public string saveFileStoreAttributesFailed;

	/**/
	public string searchForReachableBranches;

	/**/
	public string searchForReuse;

	/**/
	public string searchForReuseTimeout;

	/**/
	public string searchForSizes;

	/**/
	public string secondsAgo;

	/**/
	public string selectingCommits;

	/**/
	public string sequenceTooLargeForDiffAlgorithm;

	/**/
	public string serviceNotEnabledNoName;

	/**/
	public string serviceNotPermitted;

	/**/
	public string sha1CollisionDetected;

	/**/
	public string shallowCommitsAlreadyInitialized;

	/**/
	public string shallowNotSupported;

	/**/
	public string shallowPacksRequireDepthWalk;

	/**/
	public string shortCompressedStreamAt;

	/**/
	public string shortReadOfBlock;

	/**/
	public string shortReadOfOptionalDIRCExtensionExpectedAnotherBytes;

	/**/
	public string shortSkipOfBlock;

	/**/
	public string shutdownCleanup;

	/**/
	public string shutdownCleanupFailed;

	/**/
	public string shutdownCleanupListenerFailed;

	/**/
	public string signatureServiceConflict;

	/**/
	public string signatureTypeUnknown;

	/**/
	public string signatureVerificationError;

	/**/
	public string signatureVerificationUnavailable;

	/**/
	public string signedTagMessageNoLf;

	/**/
	public string signingServiceUnavailable;

	/**/
	public string similarityScoreMustBeWithinBounds;

	/**/
	public string skipMustBeNonNegative;

	/**/
	public string skipNotAccessiblePath;

	/**/
	public string smartHTTPPushDisabled;

	/**/
	public string sourceDestinationMustMatch;

	/**/
	public string sourceIsNotAWildcard;

	/**/
	public string sourceRefDoesntResolveToAnyObject;

	/**/
	public string sourceRefNotSpecifiedForRefspec;

	/**/
	public string squashCommitNotUpdatingHEAD;

	/**/
	public string sshCommandFailed;

	/**/
	public string sshCommandTimeout;

	/**/
	public string sslFailureExceptionMessage;

	/**/
	public string sslFailureInfo;

	/**/
	public string sslFailureCause;

	/**/
	public string sslFailureTrustExplanation;

	/**/
	public string sslTrustAlways;

	/**/
	public string sslTrustForRepo;

	/**/
	public string sslTrustNow;

	/**/
	public string sslVerifyCannotSave;

	/**/
	public string stalePidLock;

	/**/
	public string staleRevFlagsOn;

	/**/
	public string startingReadStageWithoutWrittenRequestDataPendingIsNotSupported;

	/**/
	public string stashApplyConflict;

	/**/
	public string stashApplyFailed;

	/**/
	public string stashApplyWithoutHead;

	/**/
	public string stashApplyOnUnsafeRepository;

	/**/
	public string stashCommitIncorrectNumberOfParents;

	/**/
	public string stashDropDeleteRefFailed;

	/**/
	public string stashDropFailed;

	/**/
	public string stashDropMissingReflog;

	/**/
	public string stashDropNotSupported;

	/**/
	public string stashFailed;

	/**/
	public string stashResolveFailed;

	/**/
	public string statelessRPCRequiresOptionToBeEnabled;

	/**/
	public string storePushCertMultipleRefs;

	/**/
	public string storePushCertOneRef;

	/**/
	public string storePushCertReflog;

	/**/
	public string submoduleExists;

	/**/
	public string submoduleNameInvalid;

	/**/
	public string submoduleParentRemoteUrlInvalid;

	/**/
	public string submodulePathInvalid;

	/**/
	public string submoduleUrlInvalid;

	/**/
	public string supportOnlyPackIndexVersion2;

	/**/
	public string systemConfigFileInvalid;

	/**/
	public string tagAlreadyExists;

	/**/
	public string tagNameInvalid;

	/**/
	public string tagOnRepoWithoutHEADCurrentlyNotSupported;

	/**/
	public string temporaryBufferIsDestroyed;

	/**/
	public string timeoutMeasureFsTimestampResolution;

	/**/
	public string transactionAborted;

	/**/
	public string theFactoryMustNotBeNull;

	/**/
	public string threadInterruptedWhileRunning;

	/**/
	public string timeIsUncertain;

	/**/
	public string timerAlreadyTerminated;

	/**/
	public string tooManyCommands;

	/**/
	public string tooManyFilters;

	/**/
	public string tooManyIncludeRecursions;

	/**/
	public string topologicalSortRequired;

	/**/
	public string transportExceptionBadRef;

	/**/
	public string transportExceptionEmptyRef;

	/**/
	public string transportExceptionInvalid;

	/**/
	public string transportExceptionMissingAssumed;

	/**/
	public string transportExceptionReadRef;

	/**/
	public string transportNeedsRepository;

	/**/
	public string transportProtoBundleFile;

	/**/
	public string transportProtoFTP;

	/**/
	public string transportProtoGitAnon;

	/**/
	public string transportProtoHTTP;

	/**/
	public string transportProtoLocal;

	/**/
	public string transportProtoSFTP;

	/**/
	public string transportProtoSSH;

	/**/
	public string transportProtoTest;

	/**/
	public string transportProvidedRefWithNoObjectId;

	/**/
	public string treeEntryAlreadyExists;

	/**/
	public string treeFilterMarkerTooManyFilters;

	/**/
	public string treeWalkMustHaveExactlyTwoTrees;

	/**/
	public string truncatedHunkLinesMissingForAncestor;

	/**/
	public string truncatedHunkNewLinesMissing;

	/**/
	public string truncatedHunkOldLinesMissing;

	/**/
	public string tSizeMustBeGreaterOrEqual1;

	/**/
	public string unableToCheckConnectivity;

	/**/
	public string unableToCreateNewObject;

	/**/
	public string unableToReadFullInt;

	/**/
	public string unableToReadFullArray;

	/**/
	public string unableToRemovePath;

	/**/
	public string unableToWrite;

	/**/
	public string unableToSignCommitNoSecretKey;

	/**/
	public string unauthorized;

	/**/
	public string unencodeableFile;

	/**/
	public string unexpectedAwsApiSignatureVersion;

	/**/
	public string unexpectedCompareResult;

	/**/
	public string unexpectedEndOfConfigFile;

	/**/
	public string unexpectedEndOfInput;

	/**/
	public string unexpectedEofInPack;

	/**/
	public string unexpectedHunkTrailer;

	/**/
	public string unexpectedOddResult;

	/**/
	public string unexpectedPacketLine;

	/**/
	public string unexpectedRefReport;

	/**/
	public string unexpectedReportLine;

	/**/
	public string unexpectedReportLine2;

	/**/
	public string unexpectedSubmoduleStatus;

	/**/
	public string unknownOrUnsupportedCommand;

	/**/
	public string unknownDIRCVersion;

	/**/
	public string unknownHost;

	/**/
	public string unknownObject;

	/**/
	public string unknownObjectInIndex;

	/**/
	public string unknownObjectType;

	/**/
	public string unknownObjectType2;

	/**/
	public string unknownPackExtension;

	/**/
	public string unknownPositionEncoding;

	/**/
	public string unknownRefStorageFormat;

	/**/
	public string unknownRepositoryFormat;

	/**/
	public string unknownRepositoryFormat2;

	/**/
	public string unknownTransportCommand;

	/**/
	public string unknownZlibError;

	/**/
	public string unlockLockFileFailed;

	/**/
	public string unmergedPath;

	/**/
	public string unmergedPaths;

	/**/
	public string unpackException;

	/**/
	public string unreadableCommitGraph;

	/**/
	public string unreadableMIDX;

	/**/
	public string unreadableObjectSizeIndex;

	/**/
	public string unreadablePackIndex;

	/**/
	public string unrecognizedPackExtension;

	/**/
	public string unrecognizedRef;

	/**/
	public string unsetMark;

	/**/
	public string unsupportedAlternates;

	/**/
	public string unsupportedArchiveFormat;

	/**/
	public string unsupportedCommand0;

	/**/
	public string unsupportedCommitGraphVersion;

	/**/
	public string unsupportedEncryptionAlgorithm;

	/**/
	public string unsupportedEncryptionVersion;

	/**/
	public string unsupportedGC;

	/**/
	public string unsupportedMark;

	/**/
	public string unsupportedMIDXVersion;

	/**/
	public string unsupportedObjectIdVersion;

	/**/
	public string unsupportedObjectSizeIndexVersion;

	/**/
	public string unsupportedOperationNotAddAtEnd;

	/**/
	public string unsupportedPackIndexVersion;

	/**/
	public string unsupportedPackReverseIndexVersion;

	/**/
	public string unsupportedPackVersion;

	/**/
	public string unsupportedReftableVersion;

	/**/
	public string unsupportedRepositoryDescription;

	/**/
	public string unsupportedSizesObjSizeIndex;

	/**/
	public string updateRequiresOldIdAndNewId;

	/**/
	public string updatingConfig;

	/**/
	public string updatingHeadFailed;

	/**/
	public string updatingReferences;

	/**/
	public string updatingRefFailed;

	/**/
	public string upstreamBranchName;

	/**/
	public string uriNotConfigured;

	/**/
	public string uriNotFound;

	/**/
	public string uriNotFoundWithMessage;

	/**/
	public string URINotSupported;

	/**/
	public string userConfigInvalid;

	/**/
	public string validatingGitModules;

	/**/
	public string valueExceedsRange;

	/**/
	public string verifySignatureBad;

	/**/
	public string verifySignatureExpired;

	/**/
	public string verifySignatureGood;

	/**/
	public string verifySignatureIssuer;

	/**/
	public string verifySignatureKey;

	/**/
	public string verifySignatureMade;

	/**/
	public string verifySignatureTrust;

	/**/
	public string walkFailure;

	/**/
	public string wantNoSpaceWithCapabilities;

	/**/
	public string wantNotValid;

	/**/
	public string weeksAgo;

	/**/
	public string windowSizeMustBeLesserThanLimit;

	/**/
	public string windowSizeMustBePowerOf2;

	/**/
	public string writerAlreadyInitialized;

	/**/
	public string writeTimedOut;

	/**/
	public string writingNotPermitted;

	/**/
	public string writingNotSupported;

	/**/
	public string writingOutCommitGraph;

	/**/
	public string writingObjects;

	/**/
	public string wrongDecompressedLength;

	/**/
	public string wrongRepositoryState;

	/**/
	public string year;

	/**/
	public string years;

	/**/
	public string years0MonthsAgo;

	/**/
	public string yearsAgo;

	/**/
	public string yearsMonthsAgo;
}
