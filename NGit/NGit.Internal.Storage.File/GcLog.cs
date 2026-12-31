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

/// <summary>This class manages the gc.log file for a <see cref="FileRepository"/>.</summary>
internal class GcLog {
	private readonly FileRepository repo;

	private readonly File logFile;

	private readonly LockFile @lock;

	private Instant gcLogExpire;

	[Sharpen.JavaName("LOG_EXPIRY_DEFAULT")] private const string LogExpiryDefault = "1.day.ago";

	//$NON-NLS-1$
	private bool nonEmpty = false;

	/// <summary>Construct a GcLog object for a <see cref="FileRepository"/></summary>
	/// <param name="repo">the repository</param>
	internal GcLog(FileRepository repo) {
		this.repo = repo;
		logFile = new File(repo.CommonDirectory, "gc.log");
		//$NON-NLS-1$
		@lock = new LockFile(logFile);
	}

	private Instant GetLogExpiry() {
		if (gcLogExpire == null) {
			string logExpiryStr = repo.GetConfig().GetString(ConfigConstants.ConfigGcSection, null, ConfigConstants.ConfigKeyLogexpiry);
			if (logExpiryStr == null) {
				logExpiryStr = LogExpiryDefault;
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

	/// <summary>Lock the GC log file for updates</summary>
	/// <returns><c>true</c> if we hold the lock</returns>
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

	/// <summary>Unlock (roll back) the GC log lock</summary>
	internal virtual void Unlock() {
		@lock.Unlock();
	}

	/// <summary>
	/// Commit changes to the gc log, if there have been any writes. Otherwise,
	/// just unlock and delete the existing file (if any)
	/// </summary>
	/// <returns>true if committing (or unlocking/deleting) succeeds.</returns>
	internal virtual bool Commit() {
		if (nonEmpty) {
			return @lock.Commit();
		}
		logFile.Delete();
		@lock.Unlock();
		return true;
	}

	/// <summary>
	/// Write to the pending gc log. Content will be committed upon a call to
	/// commit()
	/// </summary>
	/// <param name="content">The content to write</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	internal virtual void Write(string content) {
		if (content.Length > 0) {
			nonEmpty = true;
		}
		@lock.Write(content.GetBytes(StandardCharsets.UTF_8));
	}
}
