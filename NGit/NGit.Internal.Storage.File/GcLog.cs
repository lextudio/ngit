/*
 * Copyright (C) 2017 Two Sigma Open Source and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using FileUtils = NGit.Util.FileUtils;
using GitTimeParser = NGit.Util.GitTimeParser;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;

/*
 * This class manages the gc.log file for a {@link FileRepository}.
 */
internal class GcLog {
	private readonly FileRepository repo;

	private readonly File logFile;

	private readonly LockFile @lock;

	private Instant gcLogExpire;

	private const string LOG_EXPIRY_DEFAULT = "1.day.ago";

	//$NON-NLS-1$
	private bool nonEmpty = false;

	/*
	 * Construct a GcLog object for a {@link FileRepository}
	 *
	 * @param repo
	 *            the repository
	 */
	internal GcLog(FileRepository repo) {
		this.repo = repo;
		logFile = new File(repo.GetCommonDirectory(), "gc.log");
		//$NON-NLS-1$
		@lock = new LockFile(logFile);
	}

	private Instant GetLogExpiry() {
		if (gcLogExpire == null) {
			string logExpiryStr = repo.GetConfig().GetString(ConfigConstants.CONFIG_GC_SECTION, null, ConfigConstants.CONFIG_KEY_LOGEXPIRY);
			if (logExpiryStr == null) {
				logExpiryStr = LOG_EXPIRY_DEFAULT;
			}
			gcLogExpire = GitTimeParser.ParseInstant(logExpiryStr);
		}
		return gcLogExpire;
	}

	private bool AutoGcBlockedByOldLockFile() {
		try {
			FileTime lastModified = Files.GetLastModifiedTime(FileUtils.ToPath(logFile));
			if (lastModified.ToInstant().CompareTo(GetLogExpiry()) > 0) {
				// There is an existing log file, which is too recent to ignore
				return true;
			}
		}
		catch (NoSuchFileException e) {
			// No existing log file, OK.
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		catch (ParseException e) {
			throw new JGitInternalException(e.Message, e);
		}
		return false;
	}

	/*
	 * Lock the GC log file for updates
	 *
	 * @return {@code true} if we hold the lock
	 */
	internal virtual bool Lock() {
		try {
			if (!@lock.Lock()) {
				return false;
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
		if (AutoGcBlockedByOldLockFile()) {
			@lock.Unlock();
			return false;
		}
		return true;
	}

	/*
	 * Unlock (roll back) the GC log lock
	 */
	internal virtual void Unlock() {
		@lock.Unlock();
	}

	/*
	 * Commit changes to the gc log, if there have been any writes. Otherwise,
	 * just unlock and delete the existing file (if any)
	 *
	 * @return true if committing (or unlocking/deleting) succeeds.
	 */
	internal virtual bool Commit() {
		if (nonEmpty) {
			return @lock.Commit();
		}
		logFile.Delete();
		@lock.Unlock();
		return true;
	}

	/*
	 * Write to the pending gc log. Content will be committed upon a call to
	 * commit()
	 *
	 * @param content
	 *            The content to write
	 * @throws IOException
	 *             if an IO error occurred
	 */
	internal virtual void Write(string content) {
		if (content.Length > 0) {
			nonEmpty = true;
		}
		@lock.Write(content.GetBytes(StandardCharsets.UTF_8));
	}
}
