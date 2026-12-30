/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.Dfs;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using CorruptPackIndexException = NGit.Errors.CorruptPackIndexException;
using FsckError = NGit.Internal.Fsck.FsckError;
using FsckPackParser = NGit.Internal.Fsck.FsckPackParser;
using GitmoduleEntry = NGit.GitmoduleEntry;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RevObject = NGit.Revwalk.RevObject;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;

/*
 * Verify the validity and connectivity of a DFS repository.
 */
public class DfsFsck {
	private readonly DfsRepository repo;

	private readonly DfsObjDatabase objdb;

	private ObjectChecker objChecker = new ObjectChecker();

	private bool connectivityOnly;

	/*
	 * Initialize DFS fsck.
	 *
	 * @param repository
	 *            the dfs repository to check.
	 */
	public DfsFsck(DfsRepository repository) {
		repo = repository;
		objdb = repo.GetObjectDatabase();
	}

	/*
	 * Verify the integrity and connectivity of all objects in the object
	 * database.
	 *
	 * @param pm
	 *            callback to provide progress feedback during the check.
	 * @return all errors about the repository.
	 * @throws java.io.IOException
	 *             if encounters IO errors during the process.
	 */
	public virtual FsckError Check(ProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.INSTANCE;
		}
		FsckError errors = new FsckError();
		if (!connectivityOnly) {
			objChecker.Reset();
			CheckPacks(pm, errors);
		}
		CheckConnectivity(pm, errors);
		return errors;
	}

	private void CheckPacks(ProgressMonitor pm, FsckError errors) {
		using (DfsReader ctx = objdb.NewReader())
		{
			foreach (DfsPackFile pack in objdb.GetPacks()) {
				DfsPackDescription packDesc = pack.GetPackDescription();
				if (packDesc.GetPackSource() == DfsObjDatabase.PackSource.UNREACHABLE_GARBAGE) {
					continue;
				}
				try {
					using (ReadableChannel rc = objdb.OpenFile(packDesc, PackExt.PACK))
					{
						VerifyPack(pm, errors, ctx, pack, rc);
					}
				}
				catch (MissingObjectException e) {
					errors.GetMissingObjects().Add(e.GetObjectId());
				}
				catch (CorruptPackIndexException e) {
					errors.GetCorruptIndices().Add(new FsckError.CorruptIndex(pack.GetPackDescription().GetFileName(PackExt.INDEX), e.GetErrorType()));
				}
			}
		}
		CheckGitModules(pm, errors);
	}

	private void VerifyPack(ProgressMonitor pm, FsckError errors, DfsReader ctx, DfsPackFile pack, ReadableChannel ch) {
		FsckPackParser fpp = new FsckPackParser(objdb, ch);
		fpp.SetObjectChecker(objChecker);
		fpp.OverwriteObjectCount(pack.GetPackDescription().GetObjectCount());
		fpp.Parse(pm);
		errors.GetCorruptObjects().AddAll(fpp.GetCorruptObjects());
		fpp.VerifyIndex(pack.GetPackIndex(ctx));
	}

	private void CheckGitModules(ProgressMonitor pm, FsckError errors) {
		pm.BeginTask(JGitText.Get().validatingGitModules, objChecker.GetGitsubmodules().Size());
		foreach (GitmoduleEntry entry in objChecker.GetGitsubmodules()) {
			AnyObjectId blobId = entry.GetBlobId();
			ObjectLoader blob = objdb.Open(blobId, Constants.OBJ_BLOB);
			try {
				SubmoduleValidator.AssertValidGitModulesFile(Strings.New(blob.GetBytes(), StandardCharsets.UTF_8));
			}
			catch (SubmoduleValidator.SubmoduleValidationException e) {
				FsckError.CorruptObject co = new FsckError.CorruptObject(blobId.ToObjectId(), Constants.OBJ_BLOB, e.GetFsckMessageId());
				errors.GetCorruptObjects().Add(co);
			}
			pm.Update(1);
		}
		pm.EndTask();
	}

	private void CheckConnectivity(ProgressMonitor pm, FsckError errors) {
		pm.BeginTask(JGitText.Get().countingObjects, ProgressMonitor.UNKNOWN);
		using (ObjectWalk ow = new ObjectWalk(repo))
		{
			foreach (Ref r in repo.GetRefDatabase().GetRefs()) {
				ObjectId objectId = r.GetObjectId();
				if (objectId == null) {
					// skip unborn branch
					continue;
				}
				RevObject tip;
				try {
					tip = ow.ParseAny(objectId);
					if (r.GetLeaf().GetName().StartsWithOrdinal(Constants.R_HEADS) && tip.GetType() != Constants.OBJ_COMMIT) {
						// heads should only point to a commit object
						errors.GetNonCommitHeads().Add(r.GetLeaf().GetName());
					}
					ow.MarkStart(tip);
				}
				catch (MissingObjectException e) {
					errors.GetMissingObjects().Add(e.GetObjectId());
					continue;
				}
			}
			try {
				ow.CheckConnectivity();
			}
			catch (MissingObjectException e) {
				errors.GetMissingObjects().Add(e.GetObjectId());
			}
		}
		pm.EndTask();
	}

	/*
	 * Use a customized object checker instead of the default one. Caller can
	 * specify a skip list to ignore some errors.
	 *
	 * It will be reset at the start of each {{@link #check(ProgressMonitor)}
	 * call.
	 *
	 * @param objChecker
	 *            A customized object checker.
	 */
	public virtual void SetObjectChecker(ObjectChecker objChecker) {
		this.objChecker = objChecker;
	}

	/*
	 * Whether fsck should bypass object validity and integrity checks and only
	 * check connectivity.
	 *
	 * @param connectivityOnly
	 *            whether fsck should bypass object validity and integrity
	 *            checks and only check connectivity. The default is
	 *            {@code false}, meaning to run all checks.
	 */
	public virtual void SetConnectivityOnly(bool connectivityOnly) {
		this.connectivityOnly = connectivityOnly;
	}
}
