/*
 * Copyright (C) 2010, 2012 Chris Aniszczyk <caniszczyk@gmail.com> and others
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
using DirCache = NGit.Dircache.DirCache;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheBuilder = NGit.Dircache.DirCacheBuilder;
using FileMode = NGit.FileMode;
using IWorkingTreeModifiedListener = NGit.Events.IWorkingTreeModifiedListener;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoFilepatternException = NGit.Api.Errors.NoFilepatternException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;

/// <summary>
/// Remove files from the index and working directory (or optionally only from
/// the index).
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-rm.html"/>
/// <remarks>
/// <para>
/// It has setters for all supported options and arguments of this command and a
/// <c>call()</c> method to finally execute the command. Each instance of this
/// class should only be used for one invocation of the command (means: one call
/// to <c>call()</c>).
/// </para><para>
/// Examples (<c>git</c> is a <see cref="Git"/> instance):
/// </para><para>
/// Remove file "test.txt" from both index and working directory:
///
/// <code>
/// git.rm().addFilepattern(&quot;test.txt&quot;).call();
/// </code>
/// </para><para>
/// Remove file "new.txt" from the index (but not from the working directory):
///
/// <code>
/// git.rm().setCached(true).addFilepattern(&quot;new.txt&quot;).call();
/// </code></para>
/// </remarks>
public class RmCommand : GitCommand<DirCache> {
	private Collection<string> filepatterns;

	/// <summary>Only remove files from index, not from working directory</summary>
	private bool cached = false;

	/// <summary>Constructor for RmCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public RmCommand(global::NGit.Repository repo) : base(repo) {
		filepatterns = new ArrayList<string>();
	}

	/// <summary>Add file name pattern of files to be removed</summary>
	/// <param name="filepattern">
	/// repository-relative path of file to remove (with
	///            <c>/</c> as separator)
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual RmCommand AddFilepattern(string filepattern) {
		CheckCallable();
		filepatterns.Add(filepattern);
		return this;
	}

	/// <summary>Only remove the specified files from the index.</summary>
	/// <param name="cached">
	/// <c>true</c> if files should only be removed from index,
	///            <c>false</c> if files should also be deleted from the working
	///            directory
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual RmCommand SetCached(bool cached) {
		CheckCallable();
		this.cached = cached;
		return this;
	}

	/// <summary>
	/// Executes the <c>Rm</c> command. Each instance of this class should only
	/// be used for one invocation of the command. Don't call this method twice
	/// on an instance.
	/// </summary>
	public override DirCache Call() {
		if (filepatterns.IsEmpty()) {
			throw new NoFilepatternException(JGitText.Get().atLeastOnePatternIsRequired);
		}
		CheckCallable();
		DirCache dc = null;
		List<string> actuallyDeletedFiles = new ArrayList<string>();
		try {
			using (TreeWalk tw = new TreeWalk(repo))
			{
				dc = repo.LockDirCache();
				DirCacheBuilder builder = dc.Builder();
				tw.Reset();
				// drop the first empty tree, which we do not need here
				tw.IsRecursive = true;
				tw.Filter = PathFilterGroup.CreateFromStrings(filepatterns);
				tw.AddTree(new DirCacheBuildIterator(builder));
				while (tw.Next()) {
					if (!cached) {
						FileMode mode = tw.GetFileMode(0);
						if (mode.ObjectType == Constants.ObjBlob) {
							string relativePath = tw.PathString;
							File path = new File(repo.WorkTree, relativePath);
							// Deleting a blob is simply a matter of removing
							// the file or symlink named by the tree entry.
							if (Delete(path)) {
								actuallyDeletedFiles.Add(relativePath);
							}
						}
					}
				}
				builder.Commit();
				SetCallable(false);
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().exceptionCaughtDuringExecutionOfRmCommand, e);
		}
		finally {
			try {
				if (dc != null) {
					dc.Unlock();
				}
			}
			finally {
				if (!actuallyDeletedFiles.IsEmpty()) {
					repo.FireEvent<IWorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(null, actuallyDeletedFiles));
				}
			}
		}
		return dc;
	}

	private bool Delete(File p) {
		bool deleted = false;
		while (p != null && !p.Equals(repo.WorkTree) && p.Delete()) {
			deleted = true;
			p = p.GetParentFile();
		}
		return deleted;
	}
}
