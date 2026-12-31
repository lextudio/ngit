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
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using SubmoduleAddCommand = NGit.Api.SubmoduleAddCommand;
using SubmoduleValidator = NGit.Internal.Submodule.SubmoduleValidator;

/// <summary>
/// Writes .gitmodules and gitlinks of parsed manifest projects into a regular
/// repository (using git submodule commands)
///
/// To write on a bare repository, use <see cref="BareSuperprojectWriter"/>
/// </summary>
internal class RegularSuperprojectWriter {
	private Repository repo;

	private IProgressMonitor monitor;

	internal RegularSuperprojectWriter(Repository repo, IProgressMonitor monitor) {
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
					AddSubmodule(proj.Name, proj.Url, proj.Path, proj.Revision, proj.CopyFiles, proj.LinkFiles, git);
				}
				return git.Commit().SetMessage(RepoText.Get().repoCommitMessage).Call();
			}
		}
		catch (System.IO.IOException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
	}

	private void AssertManifestPathsSafe(List<RepoProject> repoProjects) {
		File workTree = repo.WorkTree;
		foreach (RepoProject proj in repoProjects) {
			try {
				SubmoduleValidator.AssertPathInTree(workTree, proj.Path);
				File projectDir = new File(workTree, proj.Path);
				foreach (RepoProject.CopyFile copyfile in proj.CopyFiles) {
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
		System.Diagnostics.Debug.Assert(!repo.IsBare);
		System.Diagnostics.Debug.Assert(git != null);
		if (!linkfiles.IsEmpty()) {
			throw new System.NotSupportedException(JGitText.Get().nonBareLinkFilesNotSupported);
		}
		try {
			SubmoduleValidator.AssertPathInTree(repo.WorkTree, path);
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
				SubmoduleValidator.AssertPathInTree(repo.WorkTree, copyfile.dest);
				SubmoduleValidator.AssertPathInTree(new File(repo.WorkTree, path), copyfile.src);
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
			IRef r = repo.ExactRef(Constants.RRemotes + Constants.DefaultRemoteName + "/" + @ref);
			//$NON-NLS-1$
			if (r != null) {
				return r.Name;
			}
		}
		return @ref;
	}
}
