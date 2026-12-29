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
using Ref = NGit.Ref;
using RefDirectory = NGit.Internal.Storage.File.RefDirectory;
using RefNotFoundException = NGit.Api.Errors.RefNotFoundException;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using ReflogWriter = NGit.Internal.Storage.File.ReflogWriter;
using Repository = NGit.Repository;

/*
 * Command class to delete a stashed commit reference
 * <p>
 * Currently only supported on a traditional file repository using
 * one-file-per-ref reflogs.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-stash.html"
 *      >Git documentation about Stash</a>
 * @since 2.0
 */
public class StashDropCommand : GitCommand<ObjectId> {
	private int stashRefEntry;

	private bool all;

	/*
	 * Constructor for StashDropCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public StashDropCommand(Repository repo) : base(repo) {
		if (!(repo.GetRefDatabase() is RefDirectory)) {
			throw new System.NotSupportedException(JGitText.Get().stashDropNotSupported);
		}
	}

	/*
	 * Set the stash reference to drop (0-based).
	 * <p>
	 * This will default to drop the latest stashed commit (stash@{0}) if
	 * unspecified
	 *
	 * @param stashRef
	 *            the 0-based index of the stash reference
	 * @return {@code this}
	 */
	public virtual StashDropCommand SetStashRef(int stashRef) {
		if (stashRef < 0) {
			throw new System.ArgumentException();
		}
		stashRefEntry = stashRef;
		return this;
	}

	/*
	 * Set whether to drop all stashed commits
	 *
	 * @param all
	 *            {@code true} to drop all stashed commits, {@code false} to
	 *            drop only the stashed commit set via calling
	 *            {@link #setStashRef(int)}
	 * @return {@code this}
	 */
	public virtual StashDropCommand SetAll(bool all) {
		this.all = all;
		return this;
	}

	private Ref GetRef() {
		try {
			return repo.ExactRef(Constants.R_STASH);
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.R_STASH), e);
		}
	}

	private RefUpdate CreateRefUpdate(Ref stashRef) {
		RefUpdate update = repo.UpdateRef(Constants.R_STASH);
		update.DisableRefLog();
		update.SetExpectedOldObjectId(stashRef.GetObjectId());
		update.SetForceUpdate(true);
		return update;
	}

	private void DeleteRef(Ref stashRef) {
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

	private void UpdateRef(Ref stashRef, ObjectId newId) {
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

	/*
	 * {@inheritDoc}
	 * <p>
	 * Drop the configured entry from the stash reflog and return value of the
	 * stash reference after the drop occurs
	 */
	public override ObjectId Call() {
		CheckCallable();
		Ref stashRef = GetRef();
		if (stashRef == null) {
			return null;
		}
		if (all) {
			DeleteRef(stashRef);
			return null;
		}
		List<ReflogEntry> entries;
		try {
			ReflogReader reader = repo.GetRefDatabase().GetReflogReader(Constants.R_STASH);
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
		RefDirectory refdb = (RefDirectory)repo.GetRefDatabase();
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
				writer.Log(stashLockRef, entryId, entry.GetNewId(), entry.GetWho(), entry.GetComment());
				entryId = entry.GetNewId();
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
			Ref newStashRef = repo.ExactRef(Constants.R_STASH);
			return newStashRef != null ? newStashRef.GetObjectId() : null;
		}
		catch (System.IO.IOException e) {
			throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().cannotRead, Constants.R_STASH), e);
		}
	}
}
