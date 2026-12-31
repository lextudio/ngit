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
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileTreeIterator = NGit.Treewalk.FileTreeIterator;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using NullOutputStream = NGit.Util.Io.NullOutputStream;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>Show changes between commits, commit and working tree, etc.</summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-diff.html"/>
public class DiffCommand : GitCommand<List<DiffEntry>> {
	private AbstractTreeIterator oldTree;

	private AbstractTreeIterator newTree;

	private bool cached;

	private TreeFilter pathFilter = TreeFilter.All;

	private bool showNameAndStatusOnly;

	private bool showNameOnly;

	private OutputStream @out;

	private int contextLines = -1;

	private string sourcePrefix;

	private string destinationPrefix;

	private IProgressMonitor monitor = NullProgressMonitor.Instance;

	/// <summary>Constructor for DiffCommand</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal DiffCommand(global::NGit.Repository repo) : base(repo) {
	}

	private global::NGit.Diff.DiffFormatter DiffFormatter => @out != null && !showNameAndStatusOnly && !showNameOnly ? new global::NGit.Diff.DiffFormatter(new BufferedOutputStream(@out)) : new global::NGit.Diff.DiffFormatter(NullOutputStream.Instance);

	/// <summary>
	/// Executes the <c>Diff</c> command with all the options and parameters
	/// collected by the setter methods (e.g. <see cref="DiffCommand.SetCached"/> of this
	/// class. Each instance of this class should only be used for one invocation
	/// of the command. Don't call this method twice on an instance.
	/// </summary>
	public override List<DiffEntry> Call() {
		try {
			using (global::NGit.Diff.DiffFormatter diffFmt = DiffFormatter)
			{
				diffFmt.SetRepository(repo);
				diffFmt.SetProgressMonitor(monitor);
				if (cached) {
					if (oldTree == null) {
						ObjectId head = repo.Resolve(Constants.Head + "^{tree}");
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
				diffFmt.PathFilter = pathFilter;
				List<DiffEntry> result = diffFmt.Scan(oldTree, newTree);
				if (showNameAndStatusOnly || showNameOnly) {
					return result;
				}
				if (contextLines >= 0) {
					diffFmt.SetContext(contextLines);
				}
				if (destinationPrefix != null) {
					diffFmt.NewPrefix = destinationPrefix;
				}
				if (sourcePrefix != null) {
					diffFmt.OldPrefix = sourcePrefix;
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

	/// <summary>Whether to view the changes staged for the next commit</summary>
	/// <param name="cached">whether to view the changes staged for the next commit</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetCached(bool cached) {
		this.cached = cached;
		return this;
	}

	/// <summary>Set path filter</summary>
	/// <param name="pathFilter">parameter, used to limit the diff to the named path</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetPathFilter(TreeFilter pathFilter) {
		this.pathFilter = pathFilter;
		return this;
	}

	/// <summary>Set old tree</summary>
	/// <param name="oldTree">the previous state</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetOldTree(AbstractTreeIterator oldTree) {
		this.oldTree = oldTree;
		return this;
	}

	/// <summary>Set new tree</summary>
	/// <param name="newTree">the updated state</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetNewTree(AbstractTreeIterator newTree) {
		this.newTree = newTree;
		return this;
	}

	/// <summary>Set whether to return only names and status of changed files</summary>
	/// <param name="showNameAndStatusOnly">whether to return only names and status of changed files</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetShowNameAndStatusOnly(bool showNameAndStatusOnly) {
		this.showNameAndStatusOnly = showNameAndStatusOnly;
		return this;
	}

	/// <summary>Set whether to return only names of changed files</summary>
	/// <param name="showNameOnly">whether to return only names files</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetShowNameOnly(bool showNameOnly) {
		this.showNameOnly = showNameOnly;
		return this;
	}

	/// <summary>Set output stream</summary>
	/// <param name="out">the stream to write line data</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetOutputStream(OutputStream @out) {
		this.@out = @out;
		return this;
	}

	/// <summary>Set number of context lines instead of the usual three.</summary>
	/// <param name="contextLines">the number of context lines</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetContextLines(int contextLines) {
		this.contextLines = contextLines;
		return this;
	}

	/// <summary>Set the given source prefix instead of "a/".</summary>
	/// <param name="sourcePrefix">the prefix</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetSourcePrefix(string sourcePrefix) {
		this.sourcePrefix = sourcePrefix;
		return this;
	}

	/// <summary>Set the given destination prefix instead of "b/".</summary>
	/// <param name="destinationPrefix">the prefix</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetDestinationPrefix(string destinationPrefix) {
		this.destinationPrefix = destinationPrefix;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the diff operation. By default, this
	/// is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual DiffCommand SetProgressMonitor(IProgressMonitor monitor) {
		if (monitor == null) {
			monitor = NullProgressMonitor.Instance;
		}
		this.monitor = monitor;
		return this;
	}
}
