/*
 * Copyright (C) 2010, Google Inc.
 * Copyright (C) 2009, Robin Rosenberg and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using ObjectId = NGit.ObjectId;
using RefRename = NGit.RefRename;
using RefUpdate = NGit.RefUpdate;
using RevWalk = NGit.Revwalk.RevWalk;

/// <summary>Rename any reference stored by <see cref="RefDirectory"/>.</summary>
/// <remarks>
/// <para>
/// This class works by first renaming the source reference to a temporary name,
/// then renaming the temporary name to the final destination reference.
/// </para><para>
/// This strategy permits switching a reference like <c>refs/heads/foo</c>,
/// which is a file, to <c>refs/heads/foo/bar</c>, which is stored inside a
/// directory that happens to match the source name.</para>
/// </remarks>
public class RefDirectoryRename : RefRename {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(RefDirectoryRename));

	private readonly global::NGit.Internal.Storage.File.RefDirectory refdb;

	/// <summary>The value of the source reference at the start of the rename.</summary>
	/// <remarks>
	/// At the end of the rename the destination reference must have this same
	/// value, otherwise we have a concurrent update and the rename must fail
	/// without making any changes.
	/// </remarks>
	private ObjectId objId;

	/// <summary>A reference we backup <c>objId</c> into during the rename.</summary>
	private RefDirectoryUpdate tmp;

	internal RefDirectoryRename(RefDirectoryUpdate src, RefDirectoryUpdate dst) : base(src, dst) {
		refdb = src.RefDatabase;
	}

	/// <summary>Get the ref directory associated with this rename.</summary>
	/// <value>the ref directory.</value>
	public virtual global::NGit.Internal.Storage.File.RefDirectory RefDirectory => refdb;

	protected internal override RefUpdate.Result DoRename() {
		if (source.Ref.IsSymbolic) {
			return RefUpdate.Result.IoFailure;
		}
		// not supported
		objId = source.OldObjectId;
		bool updateHEAD = NeedToUpdateHEAD();
		tmp = refdb.NewTemporaryUpdate();
		try {
			using (RevWalk rw = new RevWalk(refdb.Repository))
			{
				// First backup the source so its never unreachable.
				tmp.SetNewObjectId(objId);
				tmp.IsForceUpdate = true;
				tmp.DisableRefLog();
				switch (tmp.Update(rw).Ordinal()) {
				case 3 /* NEW */:
				case 4 /* FORCED */:
				case 2 /* NO_CHANGE */:
					break;
				default:
					return tmp.GetResult();
				}
				// Save the source's log under the temporary name, we must do
				// this before we delete the source, otherwise we lose the log.
				if (!RenameLog(source, tmp)) {
					return RefUpdate.Result.IoFailure;
				}
				// If HEAD has to be updated, link it now to destination.
				// We have to link before we delete, otherwise the delete
				// fails because its the current branch.
				RefUpdate dst = destination;
				if (updateHEAD) {
					if (!LinkHEAD(destination)) {
						RenameLog(tmp, source);
						return RefUpdate.Result.LockFailure;
					}
					// Replace the update operation so HEAD will log the rename.
					dst = refdb.NewUpdate(Constants.Head, false);
					dst.SetRefLogIdent(destination.RefLogIdent);
					dst.SetRefLogMessage(destination.RefLogMessage, false);
				}
				// Delete the source name so its path is free for replacement.
				source.SetExpectedOldObjectId(objId);
				source.IsForceUpdate = true;
				source.DisableRefLog();
				if (source.Delete(rw) != RefUpdate.Result.Forced) {
					RenameLog(tmp, source);
					if (updateHEAD) {
						LinkHEAD(source);
					}
					return source.GetResult();
				}
				// Move the log to the destination.
				if (!RenameLog(tmp, destination)) {
					RenameLog(tmp, source);
					source.SetExpectedOldObjectId(ObjectId.ZeroId());
					source.SetNewObjectId(objId);
					source.Update(rw);
					if (updateHEAD) {
						LinkHEAD(source);
					}
					return RefUpdate.Result.IoFailure;
				}
				// Create the destination, logging the rename during the creation.
				dst.SetExpectedOldObjectId(ObjectId.ZeroId());
				dst.SetNewObjectId(objId);
				if (dst.Update(rw) != RefUpdate.Result.New) {
					// If we didn't create the destination we have to undo
					// our work. Put the log back and restore source.
					if (RenameLog(destination, tmp)) {
						RenameLog(tmp, source);
					}
					source.SetExpectedOldObjectId(ObjectId.ZeroId());
					source.SetNewObjectId(objId);
					source.Update(rw);
					if (updateHEAD) {
						LinkHEAD(source);
					}
					return dst.GetResult();
				}
				return RefUpdate.Result.Renamed;
			}
		}
		finally {
			// Always try to free the temporary name.
			try {
				refdb.Delete(tmp);
			}
			catch (System.IO.IOException err) {
				FileUtils.Delete(refdb.FileFor(tmp.Name));
			}
		}
	}

	private bool RenameLog(RefUpdate src, RefUpdate dst) {
		File srcLog = refdb.LogFor(src.Name);
		File dstLog = refdb.LogFor(dst.Name);
		if (!srcLog.Exists()) {
			return true;
		}
		if (!Rename(srcLog, dstLog)) {
			return false;
		}
		try {
			int levels = global::NGit.Internal.Storage.File.RefDirectory.LevelsIn(src.Name) - 2;
			global::NGit.Internal.Storage.File.RefDirectory.Delete(srcLog, levels);
			return true;
		}
		catch (System.IO.IOException e) {
			Rename(dstLog, srcLog);
			return false;
		}
	}

	private static bool Rename(File src, File dst) {
		try {
			FileUtils.Rename(src, dst, StandardCopyOption.ATOMIC_MOVE);
			return true;
		}
		catch (AtomicMoveNotSupportedException e) {
			Log.Error(e.Message, e);
		}
		catch (System.IO.IOException e) {
			// ignore
		}
		File dir = dst.GetParentFile();
		if ((dir.Exists() || !dir.Mkdirs()) && !dir.IsDirectory()) {
			return false;
		}
		try {
			FileUtils.Rename(src, dst, StandardCopyOption.ATOMIC_MOVE);
			return true;
		}
		catch (System.IO.IOException e) {
			Log.Error(e.Message, e);
			return false;
		}
	}

	private bool LinkHEAD(RefUpdate target) {
		try {
			RefUpdate u = refdb.NewUpdate(Constants.Head, false);
			u.DisableRefLog();
			switch (u.Link(target.Name).Ordinal()) {
			case 3 /* NEW */:
			case 4 /* FORCED */:
			case 2 /* NO_CHANGE */:
				return true;
			default:
				return false;
			}
		}
		catch (System.IO.IOException e) {
			return false;
		}
	}
}
