/*
 * Copyright (C) 2012, GitHub Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using LockFailedException = NGit.Errors.LockFailedException;
using ObjectId = NGit.ObjectId;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using ReflogWriter = NGit.Internal.Storage.File.ReflogWriter;

/// <summary>Command class to delete a stashed commit reference</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"/>
/// <remarks>
/// Currently only supported on a traditional file repository using
/// one-file-per-ref reflogs.
/// </remarks>
public class StashDropCommand : GitCommand<ObjectId> {
	private int stashRefEntry;

	private bool all;

	/// <summary>Constructor for StashDropCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	public StashDropCommand(global::NGit.Repository repo) : base(repo) {
		if (!(repo.RefDatabase is RefDirectory)) {
			throw new System.NotSupportedException(JGitText.Get().stashDropNotSupported);
		}
	}

	/// <summary>Set the stash reference to drop (0-based).</summary>
	/// <param name="stashRef">the 0-based index of the stash reference</param>
	/// <returns><c>this</c></returns>
	/// <remarks>
	/// This will default to drop the latest stashed commit (stash@{0}) if
	/// unspecified
	/// </remarks>
	public virtual StashDropCommand SetStashRef(int stashRef) {
		if (stashRef < 0) {
			throw new System.ArgumentException();
		}
		stashRefEntry = stashRef;
		return this;
	}

	/// <summary>Set whether to drop all stashed commits</summary>
	/// <param name="all">
	/// <c>true</c> to drop all stashed commits, <c>false</c> to
	///            drop only the stashed commit set via calling
	///            <see cref="StashDropCommand.SetStashRef"/>
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual StashDropCommand SetAll(bool all) {
		this.all = all;
		return this;
	}

	private global::NGit.Ref Ref {
		get {
			try {
				return repo.ExactRef(Constants.R_STASH);
			}
			catch (System.IO.IOException e) {
				throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.R_STASH), e);
			}
		}
	}

	private RefUpdate CreateRefUpdate(global::NGit.Ref stashRef) {
		RefUpdate update = repo.UpdateRef(Constants.R_STASH);
		update.DisableRefLog();
		update.SetExpectedOldObjectId(stashRef.ObjectId);
		update.IsForceUpdate = true;
		return update;
	}

	private void DeleteRef(global::NGit.Ref stashRef) {
		try {
			RefUpdate.Result result = CreateRefUpdate(stashRef).Delete();
			if (RefUpdate.Result.FORCED != result) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().stashDropDeleteRefFailed, result));
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashDropFailed, e);
		}
	}

	private void UpdateRef(global::NGit.Ref stashRef, ObjectId newId) {
		try {
			RefUpdate update = CreateRefUpdate(stashRef);
			update.SetNewObjectId(newId);
			RefUpdate.Result result = update.Update();
			switch (result.Ordinal()) {
			case 4 /* FORCED */:
			case 3 /* NEW */:
			case 2 /* NO_CHANGE */:
				return;
			default:
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, Constants.R_STASH, newId, result));
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashDropFailed, e);
		}
	}

	/// <summary>
	/// Drop the configured entry from the stash reflog and return value of the
	/// stash reference after the drop occurs
	/// </summary>
	public override ObjectId Call() {
		CheckCallable();
		global::NGit.Ref stashRef = Ref;
		if (stashRef == null) {
			return null;
		}
		if (all) {
			DeleteRef(stashRef);
			return null;
		}
		List<ReflogEntry> entries;
		try {
			ReflogReader reader = repo.RefDatabase.GetReflogReader(Constants.R_STASH);
			if (reader == null) {
				throw new RefNotFoundException(MessageFormat.Format(JGitText.Get().refNotResolved, stashRef));
			}
			entries = reader.GetReverseEntries();
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashDropFailed, e);
		}
		if (stashRefEntry >= entries.Size()) {
			throw new JGitInternalException(JGitText.Get().stashDropMissingReflog);
		}
		if (entries.Size() == 1) {
			DeleteRef(stashRef);
			return null;
		}
		RefDirectory refdb = (RefDirectory)repo.RefDatabase;
		ReflogWriter writer = new ReflogWriter(refdb, true);
		string stashLockRef = ReflogWriter.RefLockFor(Constants.R_STASH);
		File stashLockFile = refdb.LogFor(stashLockRef);
		File stashFile = refdb.LogFor(Constants.R_STASH);
		if (stashLockFile.Exists()) {
			throw new JGitInternalException(JGitText.Get().stashDropFailed, new LockFailedException(stashFile));
		}
		entries.Remove(stashRefEntry);
		ObjectId entryId = ObjectId.ZeroId();
		try {
			for (int i = entries.Size() - 1; i >= 0; i--) {
				ReflogEntry entry = entries.Get(i);
				writer.Log(stashLockRef, entryId, entry.NewId, entry.Who, entry.Comment);
				entryId = entry.NewId;
			}
			try {
				FileUtils.Rename(stashLockFile, stashFile, StandardCopyOption.ATOMIC_MOVE);
			}
			catch (System.IO.IOException e) {
				throw new JGitInternalException(MessageFormat.Format(JGitText.Get().renameFileFailed, stashLockFile.GetPath(), stashFile.GetPath()), e);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().stashDropFailed, e);
		}
		UpdateRef(stashRef, entryId);
		try {
			global::NGit.Ref newStashRef = repo.ExactRef(Constants.R_STASH);
			return newStashRef != null ? newStashRef.ObjectId : null;
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.R_STASH), e);
		}
	}
}
