/*
 * Copyright (C) 2011, Tomasz Zarna <Tomasz.Zarna@pl.ibm.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using Constants = NGit.Constants;
using DiffEntry = NGit.Diff.DiffEntry;
using DiffFormatter = NGit.Diff.DiffFormatter;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullOutputStream = NGit.Util.Io.NullOutputStream;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/*
 * Show changes between commits, commit and working tree, etc.
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-diff.html"
 *      >Git documentation about diff</a>
 */
public class DiffCommand : GitCommand<List<DiffEntry>> {
	private AbstractTreeIterator oldTree;

	private AbstractTreeIterator newTree;

	private bool cached;

	private TreeFilter pathFilter = TreeFilter.ALL;

	private bool showNameAndStatusOnly;

	private bool showNameOnly;

	private OutputStream @out;

	private int contextLines = -1;

	private string sourcePrefix;

	private string destinationPrefix;

	private ProgressMonitor monitor = NullProgressMonitor.INSTANCE;

	/*
	 * Constructor for DiffCommand
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal DiffCommand(Repository repo) : base(repo) {
	}

	private DiffFormatter GetDiffFormatter() {
		return @out != null && !showNameAndStatusOnly && !showNameOnly ? new DiffFormatter(new BufferedOutputStream(@out)) : new DiffFormatter(NullOutputStream.INSTANCE);
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Diff} command with all the options and parameters
	 * collected by the setter methods (e.g. {@link #setCached(boolean)} of this
	 * class. Each instance of this class should only be used for one invocation
	 * of the command. Don't call this method twice on an instance.
	 */
	public override List<DiffEntry> Call() {
		try {
			using (DiffFormatter diffFmt = GetDiffFormatter())
			{
				diffFmt.SetRepository(repo);
				diffFmt.SetProgressMonitor(monitor);
				if (cached) {
					if (oldTree == null) {
						ObjectId head = repo.Resolve(Constants.HEAD + "^{tree}");
						//$NON-NLS-1$
						if (head == null) {
							throw new NoHeadException(JGitText.Get().cannotReadTree);
						}
						CanonicalTreeParser p = new CanonicalTreeParser();
						using (ObjectReader reader = repo.NewObjectReader())
						{
							p.Reset(reader, head);
						}
						oldTree = p;
					}
					newTree = new DirCacheIterator(repo.ReadDirCache());
				}
				else {
					if (oldTree == null) {
						oldTree = new DirCacheIterator(repo.ReadDirCache());
					}
					if (newTree == null) {
						newTree = new FileTreeIterator(repo);
					}
				}
				diffFmt.SetPathFilter(pathFilter);
				List<DiffEntry> result = diffFmt.Scan(oldTree, newTree);
				if (showNameAndStatusOnly || showNameOnly) {
					return result;
				}
				if (contextLines >= 0) {
					diffFmt.SetContext(contextLines);
				}
				if (destinationPrefix != null) {
					diffFmt.SetNewPrefix(destinationPrefix);
				}
				if (sourcePrefix != null) {
					diffFmt.SetOldPrefix(sourcePrefix);
				}
				diffFmt.Format(result);
				diffFmt.Flush();
				return result;
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(e.Message, e);
		}
	}

	/*
	 * Whether to view the changes staged for the next commit
	 *
	 * @param cached
	 *            whether to view the changes staged for the next commit
	 * @return this instance
	 */
	public virtual DiffCommand SetCached(bool cached) {
		this.cached = cached;
		return this;
	}

	/*
	 * Set path filter
	 *
	 * @param pathFilter
	 *            parameter, used to limit the diff to the named path
	 * @return this instance
	 */
	public virtual DiffCommand SetPathFilter(TreeFilter pathFilter) {
		this.pathFilter = pathFilter;
		return this;
	}

	/*
	 * Set old tree
	 *
	 * @param oldTree
	 *            the previous state
	 * @return this instance
	 */
	public virtual DiffCommand SetOldTree(AbstractTreeIterator oldTree) {
		this.oldTree = oldTree;
		return this;
	}

	/*
	 * Set new tree
	 *
	 * @param newTree
	 *            the updated state
	 * @return this instance
	 */
	public virtual DiffCommand SetNewTree(AbstractTreeIterator newTree) {
		this.newTree = newTree;
		return this;
	}

	/*
	 * Set whether to return only names and status of changed files
	 *
	 * @param showNameAndStatusOnly
	 *            whether to return only names and status of changed files
	 * @return this instance
	 */
	public virtual DiffCommand SetShowNameAndStatusOnly(bool showNameAndStatusOnly) {
		this.showNameAndStatusOnly = showNameAndStatusOnly;
		return this;
	}

	/*
	 * Set whether to return only names of changed files
	 *
	 * @param showNameOnly
	 *            whether to return only names files
	 * @return this instance
	 * @since 6.4
	 */
	public virtual DiffCommand SetShowNameOnly(bool showNameOnly) {
		this.showNameOnly = showNameOnly;
		return this;
	}

	/*
	 * Set output stream
	 *
	 * @param out
	 *            the stream to write line data
	 * @return this instance
	 */
	public virtual DiffCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/*
	 * Set number of context lines instead of the usual three.
	 *
	 * @param contextLines
	 *            the number of context lines
	 * @return this instance
	 */
	public virtual DiffCommand SetContextLines(int contextLines) {
		this.contextLines = contextLines;
		return this;
	}

	/*
	 * Set the given source prefix instead of "a/".
	 *
	 * @param sourcePrefix
	 *            the prefix
	 * @return this instance
	 */
	public virtual DiffCommand SetSourcePrefix(string sourcePrefix) {
		this.sourcePrefix = sourcePrefix;
		return this;
	}

	/*
	 * Set the given destination prefix instead of "b/".
	 *
	 * @param destinationPrefix
	 *            the prefix
	 * @return this instance
	 */
	public virtual DiffCommand SetDestinationPrefix(string destinationPrefix) {
		this.destinationPrefix = destinationPrefix;
		return this;
	}

	/*
	 * The progress monitor associated with the diff operation. By default, this
	 * is set to <code>NullProgressMonitor</code>
	 *
	 * @see NullProgressMonitor
	 * @param monitor
	 *            a progress monitor
	 * @return this instance
	 */
	public virtual DiffCommand SetProgressMonitor(ProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.INSTANCE;
		}
		this.monitor = monitor;
		return this;
	}
}
