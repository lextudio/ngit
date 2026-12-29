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
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoFilepatternException = NGit.Api.Errors.NoFilepatternException;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Repository = NGit.Repository;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeModifiedEvent = NGit.Events.WorkingTreeModifiedEvent;
using WorkingTreeModifiedListener = NGit.Events.WorkingTreeModifiedListener;

/*
 * Remove files from the index and working directory (or optionally only from
 * the index).
 * <p>
 * It has setters for all supported options and arguments of this command and a
 * {@link #call()} method to finally execute the command. Each instance of this
 * class should only be used for one invocation of the command (means: one call
 * to {@link #call()}).
 * <p>
 * Examples (<code>git</code> is a {@link org.eclipse.jgit.api.Git} instance):
 * <p>
 * Remove file "test.txt" from both index and working directory:
 *
 * <pre>
 * git.rm().addFilepattern(&quot;test.txt&quot;).call();
 * </pre>
 * <p>
 * Remove file "new.txt" from the index (but not from the working directory):
 *
 * <pre>
 * git.rm().setCached(true).addFilepattern(&quot;new.txt&quot;).call();
 * </pre>
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-rm.html"
 *      >Git documentation about Rm</a>
 */
public class RmCommand : GitCommand<DirCache> {
	private Collection<string> filepatterns;

	/* Only remove files from index, not from working directory */
	private bool cached = false;

	/*
	 * Constructor for RmCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public RmCommand(Repository repo) : base(repo) {
		filepatterns = new ArrayList<string>();
	}

	/*
	 * Add file name pattern of files to be removed
	 *
	 * @param filepattern
	 *            repository-relative path of file to remove (with
	 *            <code>/</code> as separator)
	 * @return {@code this}
	 */
	public virtual RmCommand AddFilepattern(string filepattern) {
		CheckCallable();
		filepatterns.Add(filepattern);
		return this;
	}

	/*
	 * Only remove the specified files from the index.
	 *
	 * @param cached
	 *            {@code true} if files should only be removed from index,
	 *            {@code false} if files should also be deleted from the working
	 *            directory
	 * @return {@code this}
	 * @since 2.2
	 */
	public virtual RmCommand SetCached(bool cached) {
		CheckCallable();
		this.cached = cached;
		return this;
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Rm} command. Each instance of this class should only
	 * be used for one invocation of the command. Don't call this method twice
	 * on an instance.
	 */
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
				tw.SetRecursive(true);
				tw.SetFilter(PathFilterGroup.CreateFromStrings(filepatterns));
				tw.AddTree(new DirCacheBuildIterator(builder));
				while (tw.Next()) {
					if (!cached) {
						FileMode mode = tw.GetFileMode(0);
						if (mode.GetObjectType() == Constants.OBJ_BLOB) {
							string relativePath = tw.GetPathString();
							File path = new File(repo.GetWorkTree(), relativePath);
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
					repo.FireEvent<WorkingTreeModifiedListener>(new WorkingTreeModifiedEvent(null, actuallyDeletedFiles));
				}
			}
		}
		return dc;
	}

	private bool Delete(File p) {
		bool deleted = false;
		while (p != null && !p.Equals(repo.GetWorkTree()) && p.Delete()) {
			deleted = true;
			p = p.GetParentFile();
		}
		return deleted;
	}
}
