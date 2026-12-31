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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectChecker = NGit.ObjectChecker;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectWalk = NGit.Revwalk.ObjectWalk;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using RevObject = NGit.Revwalk.RevObject;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;

/// <summary>Verify the validity and connectivity of a DFS repository.</summary>
public class DfsFsck {
	private readonly DfsRepository repo;

	private readonly DfsObjDatabase objdb;

	private ObjectChecker objChecker = new ObjectChecker();

	private bool connectivityOnly;

	/// <summary>Initialize DFS fsck.</summary>
	/// <param name="repository">the dfs repository to check.</param>
	public DfsFsck(DfsRepository repository) {
		repo = repository;
		objdb = repo.ObjectDatabase;
	}

	/// <summary>
	/// Verify the integrity and connectivity of all objects in the object
	/// database.
	/// </summary>
	/// <param name="pm">callback to provide progress feedback during the check.</param>
	/// <returns>all errors about the repository.</returns>
	/// <exception cref="System.IO.IOException">if encounters IO errors during the process.</exception>
	public virtual FsckError Check(IProgressMonitor pm) {
		if (pm == null) {
			pm = NullProgressMonitor.Instance;
		}
		FsckError errors = new FsckError();
		if (!connectivityOnly) {
			objChecker.Reset();
			CheckPacks(pm, errors);
		}
		CheckConnectivity(pm, errors);
		return errors;
	}

	private void CheckPacks(IProgressMonitor pm, FsckError errors) {
		using (DfsReader ctx = objdb.NewReader())
		{
			foreach (DfsPackFile pack in objdb.Packs) {
				DfsPackDescription packDesc = pack.PackDescription;
				if (packDesc.PackSource == DfsObjDatabase.PackSource.UnreachableGarbage) {
					continue;
				}
				try {
					using (IReadableChannel rc = objdb.OpenFile(packDesc, PackExt.Pack))
					{
						VerifyPack(pm, errors, ctx, pack, rc);
					}
				}
				catch (MissingObjectException e) {
					errors.MissingObjects.Add(e.ObjectId);
				}
				catch (CorruptPackIndexException e) {
					errors.CorruptIndices.Add(new FsckError.CorruptIndex(pack.PackDescription.GetFileName(PackExt.Index), e.GetErrorType()));
				}
			}
		}
		CheckGitModules(pm, errors);
	}

	private void VerifyPack(IProgressMonitor pm, FsckError errors, DfsReader ctx, DfsPackFile pack, IReadableChannel ch) {
		FsckPackParser fpp = new FsckPackParser(objdb, ch);
		fpp.SetObjectChecker(objChecker);
		fpp.OverwriteObjectCount(pack.PackDescription.ObjectCount);
		fpp.Parse(pm);
		errors.CorruptObjects.AddAll(fpp.CorruptObjects);
		fpp.VerifyIndex(pack.GetPackIndex(ctx));
	}

	private void CheckGitModules(IProgressMonitor pm, FsckError errors) {
		pm.BeginTask(JGitText.Get().validatingGitModules, objChecker.Gitsubmodules.Size());
		foreach (GitmoduleEntry entry in objChecker.Gitsubmodules) {
			AnyObjectId blobId = entry.BlobId;
			ObjectLoader blob = objdb.Open(blobId, Constants.ObjBlob);
			try {
				SubmoduleValidator.AssertValidGitModulesFile(Strings.New(blob.Bytes, StandardCharsets.UTF_8));
			}
			catch (SubmoduleValidator.SubmoduleValidationException e) {
				FsckError.CorruptObject co = new FsckError.CorruptObject(blobId.ToObjectId(), Constants.ObjBlob, e.FsckMessageId);
				errors.CorruptObjects.Add(co);
			}
			pm.Update(1);
		}
		pm.EndTask();
	}

	private void CheckConnectivity(IProgressMonitor pm, FsckError errors) {
		pm.BeginTask(JGitText.Get().countingObjects, IProgressMonitor.Unknown);
		using (ObjectWalk ow = new ObjectWalk(repo))
		{
			foreach (IRef r in repo.RefDatabase.GetRefs()) {
				ObjectId objectId = r.ObjectId;
				if (objectId == null) {
					// skip unborn branch
					continue;
				}
				RevObject tip;
				try {
					tip = ow.ParseAny(objectId);
					if (r.Leaf.Name.StartsWithOrdinal(Constants.RHeads) && tip.Type != Constants.ObjCommit) {
						// heads should only point to a commit object
						errors.NonCommitHeads.Add(r.Leaf.Name);
					}
					ow.MarkStart(tip);
				}
				catch (MissingObjectException e) {
					errors.MissingObjects.Add(e.ObjectId);
					continue;
				}
			}
			try {
				ow.CheckConnectivity();
			}
			catch (MissingObjectException e) {
				errors.MissingObjects.Add(e.ObjectId);
			}
		}
		pm.EndTask();
	}

	/// <summary>
	/// Use a customized object checker instead of the default one. Caller can
	/// specify a skip list to ignore some errors.
	///
	/// It will be reset at the start of each {<see cref="DfsFsck.Check"/>
	/// call.
	///
	/// @param objChecker
	///            A customized object checker.
	/// </summary>
	public virtual void SetObjectChecker(ObjectChecker objChecker) {
		this.objChecker = objChecker;
	}

	/// <summary>
	/// Whether fsck should bypass object validity and integrity checks and only
	/// check connectivity.
	/// </summary>
	/// <param name="connectivityOnly">
	/// whether fsck should bypass object validity and integrity
	///            checks and only check connectivity. The default is
	///            <c>false</c>, meaning to run all checks.
	/// </param>
	public virtual void SetConnectivityOnly(bool connectivityOnly) {
		this.connectivityOnly = connectivityOnly;
	}
}
