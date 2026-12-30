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
using Constants = NGit.Constants;
using Git = NGit.Api.Git;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using SubmoduleAddCommand = NGit.Api.SubmoduleAddCommand;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;

/*
 * Writes .gitmodules and gitlinks of parsed manifest projects into a regular
 * repository (using git submodule commands)
 *
 * To write on a bare repository, use {@link BareSuperprojectWriter}
 */
internal class RegularSuperprojectWriter {
	private Repository repo;

	private ProgressMonitor monitor;

	internal RegularSuperprojectWriter(Repository repo, ProgressMonitor monitor) {
		this.repo = repo;
		this.monitor = monitor;
	}

	internal virtual RevCommit Write(List<RepoProject> repoProjects) {
		try {
			using (Git git = new Git(repo))
			{
				// Validate the whole plan first: projects are path-sorted, so a
				// benign one could be written before a later unsafe path is rejected.
				AssertManifestPathsSafe(repoProjects);
				foreach (RepoProject proj in repoProjects) {
					AddSubmodule(proj.GetName(), proj.GetUrl(), proj.GetPath(), proj.GetRevision(), proj.GetCopyFiles(), proj.GetLinkFiles(), git);
				}
				return git.Commit().SetMessage(RepoText.Get().repoCommitMessage).Call();
			}
		}
		catch (System.IO.IOException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
	}

	private void AssertManifestPathsSafe(List<RepoProject> repoProjects) {
		File workTree = repo.GetWorkTree();
		foreach (RepoProject proj in repoProjects) {
			try {
				SubmoduleValidator.AssertPathInTree(workTree, proj.GetPath());
				File projectDir = new File(workTree, proj.GetPath());
				foreach (RepoProject.CopyFile copyfile in proj.GetCopyFiles()) {
					SubmoduleValidator.AssertPathInTree(workTree, copyfile.dest);
					SubmoduleValidator.AssertPathInTree(projectDir, copyfile.src);
				}
			}
			catch (SubmoduleValidator.SubmoduleValidationException e) {
				throw new RepoCommand.ManifestErrorException(e);
			}
		}
	}

	private void AddSubmodule(string name, string url, string path, string revision, List<RepoProject.CopyFile> copyfiles, List<RepoProject.LinkFile> linkfiles, Git git) {
		System.Diagnostics.Debug.Assert(!repo.IsBare());
		System.Diagnostics.Debug.Assert(git != null);
		if (!linkfiles.IsEmpty()) {
			throw new System.NotSupportedException(JGitText.Get().nonBareLinkFilesNotSupported);
		}
		try {
			SubmoduleValidator.AssertPathInTree(repo.GetWorkTree(), path);
		}
		catch (SubmoduleValidator.SubmoduleValidationException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
		SubmoduleAddCommand add = git.SubmoduleAdd().SetName(name).SetPath(path).SetURI(url);
		if (monitor != null) {
			add.SetProgressMonitor(monitor);
		}
		Repository subRepo = add.Call();
		if (revision != null) {
			using (Git sub = new Git(subRepo))
			{
				sub.Checkout().SetName(FindRef(revision, subRepo)).Call();
			}
			subRepo.Close();
			git.Add().AddFilepattern(path).Call();
		}
		foreach (RepoProject.CopyFile copyfile in copyfiles) {
			try {
				SubmoduleValidator.AssertPathInTree(repo.GetWorkTree(), copyfile.dest);
				SubmoduleValidator.AssertPathInTree(new File(repo.GetWorkTree(), path), copyfile.src);
			}
			catch (SubmoduleValidator.SubmoduleValidationException e) {
				throw new RepoCommand.ManifestErrorException(e);
			}
			copyfile.Copy();
			git.Add().AddFilepattern(copyfile.dest).Call();
		}
	}

	private static string FindRef(string @ref, Repository repo) {
		if (!ObjectId.IsId(@ref)) {
			Ref r = repo.ExactRef(Constants.R_REMOTES + Constants.DEFAULT_REMOTE_NAME + "/" + @ref);
			//$NON-NLS-1$
			if (r != null) {
				return r.GetName();
			}
		}
		return @ref;
	}
}
