/*
 * Copyright (C) 2021, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Gitrepo;

using Sharpen;
using CommitBuilder = NGit.CommitBuilder;
using ConcurrentRefUpdateException = NGit.Api.Errors.ConcurrentRefUpdateException;
using Config = NGit.Config;
using Constants = NGit.Constants;
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using InvalidPathException = NGit.Dircache.InvalidPathException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectInserter = NGit.ObjectInserter;
using PersonIdent = NGit.PersonIdent;
using RefUpdate = NGit.RefUpdate;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevWalk = NGit.Revwalk.RevWalk;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;

/// <summary>
/// Writes .gitmodules and gitlinks of parsed manifest projects into a bare
/// repository.
///
/// To write on a regular repository, see <see cref="RegularSuperprojectWriter"/>.
/// </summary>
internal class BareSuperprojectWriter {
	[Sharpen.JavaName("LOCK_FAILURE_MAX_RETRIES")] private const int LockFailureMaxRetries = 5;

	// Retry exponentially with delays in this range
	[Sharpen.JavaName("LOCK_FAILURE_MIN_RETRY_DELAY_MILLIS")] private const int LockFailureMinRetryDelayMillis = 50;

	[Sharpen.JavaName("LOCK_FAILURE_MAX_RETRY_DELAY_MILLIS")] private const int LockFailureMaxRetryDelayMillis = 5000;

	private readonly Repository repo;

	private readonly URI targetUri;

	private readonly string targetBranch;

	private readonly RepoCommand.IRemoteReader callback;

	private readonly BareSuperprojectWriter.BareWriterConfig config;

	private readonly PersonIdent author;

	private List<BareSuperprojectWriter.ExtraContent> extraContents;

	internal class BareWriterConfig {
		internal bool ignoreRemoteFailures = false;

		internal bool recordRemoteBranch = true;

		internal bool recordSubmoduleLabels = true;

		internal bool recordShallowSubmodules = true;

		internal static BareSuperprojectWriter.BareWriterConfig GetDefault() {
			return new BareSuperprojectWriter.BareWriterConfig();
		}

		internal BareWriterConfig() {
		}
	}

	internal class ExtraContent {
		internal readonly string path;

		internal readonly string content;

		internal ExtraContent(string path, string content) {
			this.path = path;
			this.content = content;
		}
	}

	internal BareSuperprojectWriter(Repository repo, URI targetUri, string targetBranch, PersonIdent author, RepoCommand.IRemoteReader callback, BareSuperprojectWriter.BareWriterConfig config, List<BareSuperprojectWriter.ExtraContent> extraContents) {
		System.Diagnostics.Debug.Assert(repo.IsBare);
		this.repo = repo;
		this.targetUri = targetUri;
		this.targetBranch = targetBranch;
		this.author = author;
		this.callback = callback;
		this.config = config;
		this.extraContents = extraContents;
	}

	internal virtual RevCommit Write(List<RepoProject> repoProjects) {
		DirCache index = DirCache.NewInCore();
		ObjectInserter inserter = repo.NewObjectInserter();
		try {
			using (RevWalk rw = new RevWalk(repo))
			{
				PrepareIndex(repoProjects, index, inserter);
				ObjectId treeId = index.WriteTree(inserter);
				long prevDelay = 0;
				for (int i = 0; i < LockFailureMaxRetries - 1; i++) {
					try {
						return CommitTreeOnCurrentTip(inserter, rw, treeId);
					}
					catch (ConcurrentRefUpdateException e) {
						prevDelay = FileUtils.Delay(prevDelay, LockFailureMinRetryDelayMillis, LockFailureMaxRetryDelayMillis);
						Thread.Sleep(prevDelay);
						repo.RefDatabase.Refresh();
					}
				}
				// In the last try, just propagate the exceptions
				return CommitTreeOnCurrentTip(inserter, rw, treeId);
			}
		}
		catch (System.IO.IOException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
		catch (System.Threading.ThreadInterruptedException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
		catch (InvalidPathException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
	}

	private void PrepareIndex(List<RepoProject> projects, DirCache index, ObjectInserter inserter) {
		Config cfg = new Config();
		StringBuilder attributes = new StringBuilder();
		DirCacheBuilder builder = index.Builder();
		foreach (RepoProject proj in projects) {
			string name = proj.Name;
			string path = proj.Path;
			string url = proj.Url;
			try {
				SubmoduleValidator.AssertValidSubmoduleUri(url);
			}
			catch (SubmoduleValidator.SubmoduleValidationException e) {
				throw new RepoCommand.ManifestErrorException(e);
			}
			ObjectId objectId;
			if (ObjectId.IsId(proj.Revision)) {
				objectId = ObjectId.FromString(proj.Revision);
				if (config.recordRemoteBranch && proj.Upstream != null) {
					cfg.SetString("submodule", name, "ref", proj.Upstream);
					//$NON-NLS-1$//$NON-NLS-2$
				}
			}
			else {
				objectId = callback.Sha1(url, proj.Revision);
				if (objectId == null && !config.ignoreRemoteFailures) {
					throw new RepoCommand.RemoteUnavailableException(url);
				}
				if (config.recordRemoteBranch) {
					// "branch" field is only for non-tag references.
					// Keep tags in "ref" field as hint for other tools.
					string field = proj.Revision.StartsWithOrdinal(Constants.RTags) ? "ref" : "branch";
					//$NON-NLS-1$
					cfg.SetString("submodule", name, field, proj.Revision);
				}
				if (config.recordShallowSubmodules && proj.RecommendShallow != null) {
					// The shallow recommendation is losing information.
					// As the repo manifests stores the recommended
					// depth in the 'clone-depth' field, while
					// git core only uses a binary 'shallow = true/false'
					// hint, we'll map any depth to 'shallow = true'
					cfg.SetBoolean("submodule", name, "shallow", true);
				}
			}
			if (config.recordSubmoduleLabels) {
				StringBuilder rec = new StringBuilder();
				rec.Append("/");
				//$NON-NLS-1$
				rec.Append(path);
				foreach (string group in proj.Groups) {
					rec.Append(" ");
					//$NON-NLS-1$
					rec.Append(group);
				}
				string reviewHost = GetPlainHost(proj.Review);
				if (reviewHost != null && !reviewHost.IsEmpty()) {
					rec.Append(" remote-review=");
					//$NON-NLS-1$
					rec.Append(reviewHost);
				}
				rec.Append("\n");
				//$NON-NLS-1$
				attributes.Append(rec.ToString());
			}
			URI submodUrl = URI.Create(url);
			if (targetUri != null) {
				submodUrl = RepoCommand.Relativize(targetUri, submodUrl);
			}
			cfg.SetString("submodule", name, "path", path);
			//$NON-NLS-1$ //$NON-NLS-2$
			cfg.SetString("submodule", name, "url", submodUrl.ToString());
			// create gitlink
			if (objectId != null) {
				DirCacheEntry dcEntry = new DirCacheEntry(path);
				dcEntry.SetObjectId(objectId);
				dcEntry.FileMode = FileMode.Gitlink;
				builder.Add(dcEntry);
				foreach (RepoProject.CopyFile copyfile in proj.CopyFiles) {
					RepoCommand.RemoteFile rf = callback.ReadFileWithMode(url, proj.Revision, copyfile.src);
					objectId = inserter.Insert(Constants.ObjBlob, rf.Contents);
					dcEntry = new DirCacheEntry(copyfile.dest);
					dcEntry.SetObjectId(objectId);
					dcEntry.FileMode = rf.FileMode;
					builder.Add(dcEntry);
				}
				foreach (RepoProject.LinkFile linkfile in proj.LinkFiles) {
					string link;
					if (linkfile.dest.Contains("/")) {
						//$NON-NLS-1$
						link = FileUtils.RelativizeGitPath(linkfile.dest.SubstringTo(0, linkfile.dest.LastIndexOfOrdinal('/')), proj.Path + "/" + linkfile.src);
						//$NON-NLS-1$
					}
					else {
						link = proj.Path + "/" + linkfile.src;
						//$NON-NLS-1$
					}
					objectId = inserter.Insert(Constants.ObjBlob, link.GetBytes(StandardCharsets.UTF_8));
					dcEntry = new DirCacheEntry(linkfile.dest);
					dcEntry.SetObjectId(objectId);
					dcEntry.FileMode = FileMode.Symlink;
					builder.Add(dcEntry);
				}
			}
		}
		string content = cfg.ToText();
		// create a new DirCacheEntry for .gitmodules file.
		DirCacheEntry dcEntry_1 = new DirCacheEntry(Constants.DotGitModules);
		ObjectId objectId_1 = inserter.Insert(Constants.ObjBlob, content.GetBytes(StandardCharsets.UTF_8));
		dcEntry_1.SetObjectId(objectId_1);
		dcEntry_1.FileMode = FileMode.RegularFile;
		builder.Add(dcEntry_1);
		if (config.recordSubmoduleLabels) {
			// create a new DirCacheEntry for .gitattributes file.
			DirCacheEntry dcEntryAttr = new DirCacheEntry(Constants.DotGitAttributes);
			ObjectId attrId = inserter.Insert(Constants.ObjBlob, attributes.ToString().GetBytes(StandardCharsets.UTF_8));
			dcEntryAttr.SetObjectId(attrId);
			dcEntryAttr.FileMode = FileMode.RegularFile;
			builder.Add(dcEntryAttr);
		}
		foreach (BareSuperprojectWriter.ExtraContent ec in extraContents) {
			DirCacheEntry extraDcEntry = new DirCacheEntry(ec.path);
			ObjectId oid = inserter.Insert(Constants.ObjBlob, ec.content.GetBytes(StandardCharsets.UTF_8));
			extraDcEntry.SetObjectId(oid);
			extraDcEntry.FileMode = FileMode.RegularFile;
			builder.Add(extraDcEntry);
		}
		builder.Finish();
	}

	private RevCommit CommitTreeOnCurrentTip(ObjectInserter inserter, RevWalk rw, ObjectId treeId) {
		ObjectId headId = repo.Resolve(targetBranch + "^{commit}");
		//$NON-NLS-1$
		if (headId != null && rw.ParseCommit(headId).Tree.Id.Equals(treeId)) {
			// No change. Do nothing.
			return rw.ParseCommit(headId);
		}
		CommitBuilder commit = new CommitBuilder();
		commit.SetTreeId(treeId);
		if (headId != null) {
			commit.SetParentIds(headId);
		}
		commit.Author = author;
		commit.Committer = author;
		commit.Message = RepoText.Get().repoCommitMessage;
		ObjectId commitId = inserter.Insert(commit);
		inserter.Flush();
		RefUpdate ru = repo.UpdateRef(targetBranch);
		ru.SetNewObjectId(commitId);
		ru.SetExpectedOldObjectId(headId != null ? headId : ObjectId.ZeroId());
		RefUpdate.Result rc = ru.Update(rw);
		switch (rc.Ordinal()) {
		case 3 /* NEW */:
		case 4 /* FORCED */:
		case 5 /* FAST_FORWARD */:
			// Successful. Do nothing.
			break;
		case 6 /* REJECTED */:
		case 1 /* LOCK_FAILURE */:
			throw new ConcurrentRefUpdateException(MessageFormat.Format(JGitText.Get().cannotLock, targetBranch), ru.Ref, rc);
		default:
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().updatingRefFailed, targetBranch, commitId.Name(), rc));
		}
		return rw.ParseCommit(commitId);
	}

	private static string GetReviewHost(string reviewUrl) {
		if (reviewUrl == null) {
			return null;
		}
		try {
			if (!reviewUrl.Contains("://")) {
				//$NON-NLS-1$
				reviewUrl = "https://" + reviewUrl;
				//$NON-NLS-1$
			}
			return URI.Create(reviewUrl).GetHost();
		}
		catch (System.ArgumentException e) {
			return null;
		}
	}

	/// <summary>Return the host name without "-review" suffix.</summary>
	/// <param name="reviewUrl">the review URL</param>
	/// <returns>host name without "-review" suffix</returns>
	private static string GetPlainHost(string reviewUrl) {
		string host = GetReviewHost(reviewUrl);
		if (host == null) {
			return null;
		}
		int reviewIdx = host.IndexOfOrdinal("-review");
		//$NON-NLS-1$
		if (reviewIdx != -1) {
			return host.SubstringTo(0, reviewIdx);
		}
		return host;
	}
}
