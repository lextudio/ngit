/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using AndRevFilter = NGit.Revwalk.Filter.AndRevFilter;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MaxCountRevFilter = NGit.Revwalk.Filter.MaxCountRevFilter;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using Ref = NGit.Ref;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevWalk = NGit.Revwalk.RevWalk;
using SkipRevFilter = NGit.Revwalk.Filter.SkipRevFilter;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/*
 * A class used to execute a {@code Log} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 * <p>
 * Examples (<code>git</code> is a {@link org.eclipse.jgit.api.Git} instance):
 * <p>
 * Get newest 10 commits, starting from the current branch:
 *
 * <pre>
 * ObjectId head = repository.resolve(Constants.HEAD);
 *
 * Iterable&lt;RevCommit&gt; commits = git.log().add(head).setMaxCount(10).call();
 * </pre>
 * <p>
 *
 * Get commits only for a specific file:
 *
 * <pre>
 * git.log().add(head).addPath(&quot;dir/filename.txt&quot;).call();
 * </pre>
 *
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-log.html"
 *      >Git documentation about Log</a>
 */
public class LogCommand : GitCommand<Iterable<RevCommit>> {
	private RevWalk walk;

	private bool startSpecified = false;

	private RevFilter revFilter;

	private readonly List<PathFilter> pathFilters = new ArrayList<PathFilter>();

	private readonly List<TreeFilter> excludeTreeFilters = new ArrayList<TreeFilter>();

	private int maxCount = -1;

	private int skip = -1;

	/*
	 * Constructor for LogCommand.
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	protected internal LogCommand(Repository repo) : base(repo) {
		walk = new RevWalk(repo);
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Executes the {@code Log} command with all the options and parameters
	 * collected by the setter methods (e.g. {@link #add(AnyObjectId)},
	 * {@link #not(AnyObjectId)}, ..) of this class. Each instance of this class
	 * should only be used for one invocation of the command. Don't call this
	 * method twice on an instance.
	 */
	public override Iterable<RevCommit> Call() {
		CheckCallable();
		List<TreeFilter> filters = new ArrayList<TreeFilter>();
		if (!pathFilters.IsEmpty()) {
			filters.Add(AndTreeFilter.Create(PathFilterGroup.Create(pathFilters), TreeFilter.ANY_DIFF));
		}
		if (!excludeTreeFilters.IsEmpty()) {
			foreach (TreeFilter f in excludeTreeFilters) {
				filters.Add(AndTreeFilter.Create(f, TreeFilter.ANY_DIFF));
			}
		}
		if (!filters.IsEmpty()) {
			if (filters.Size() == 1) {
				walk.SetTreeFilter(filters.Get(0));
			}
			else {
				walk.SetTreeFilter(AndTreeFilter.Create(filters));
			}
		}
		if (skip > -1 && maxCount > -1) {
			walk.SetRevFilter(AndRevFilter.Create(SkipRevFilter.Create(skip), MaxCountRevFilter.Create(maxCount)));
		}
		else if (skip > -1) {
			walk.SetRevFilter(SkipRevFilter.Create(skip));
		}
		else if (maxCount > -1) {
			walk.SetRevFilter(MaxCountRevFilter.Create(maxCount));
		}
		if (!startSpecified) {
			try {
				ObjectId headId = repo.Resolve(Constants.HEAD);
				if (headId == null) {
					throw new NoHeadException(JGitText.Get().noHEADExistsAndNoExplicitStartingRevisionWasSpecified);
				}
				Add(headId);
			}
			catch (System.IO.IOException e) {
				// all exceptions thrown by add() shouldn't occur and represent
				// severe low-level exception which are therefore wrapped
				throw new JGitInternalException(JGitText.Get().anExceptionOccurredWhileTryingToAddTheIdOfHEAD, e);
			}
		}
		if (this.revFilter != null) {
			walk.SetRevFilter(this.revFilter);
		}
		SetCallable(false);
		return walk;
	}

	/*
	 * Mark a commit to start graph traversal from.
	 *
	 * @see RevWalk#markStart(RevCommit)
	 * @param start
	 *            the id of the commit to start from
	 * @return {@code this}
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the commit supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}. Expect only
	 *             {@code IOException's} to be wrapped. Subclasses of
	 *             {@link java.io.IOException} (e.g.
	 *             {@link org.eclipse.jgit.errors.MissingObjectException}) are
	 *             typically not wrapped here but thrown as original exception
	 */
	public virtual LogCommand Add(AnyObjectId start) {
		return Add(true, start);
	}

	/*
	 * Same as {@code --not start}, or {@code ^start}
	 *
	 * @param start
	 *            a {@link org.eclipse.jgit.lib.AnyObjectId}
	 * @return {@code this}
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the commit supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}. Expect only
	 *             {@code IOException's} to be wrapped. Subclasses of
	 *             {@link java.io.IOException} (e.g.
	 *             {@link org.eclipse.jgit.errors.MissingObjectException}) are
	 *             typically not wrapped here but thrown as original exception
	 */
	public virtual LogCommand Not(AnyObjectId start) {
		return Add(false, start);
	}

	/*
	 * Adds the range {@code since..until}
	 *
	 * @param since
	 *            a {@link org.eclipse.jgit.lib.AnyObjectId} object.
	 * @param until
	 *            a {@link org.eclipse.jgit.lib.AnyObjectId} object.
	 * @return {@code this}
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the commit supplied is not available from the object
	 *             database. This usually indicates the supplied commit is
	 *             invalid, but the reference was constructed during an earlier
	 *             invocation to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the object was not parsed yet and it was discovered during
	 *             parsing that it is not actually a commit. This usually
	 *             indicates the caller supplied a non-commit SHA-1 to
	 *             {@link org.eclipse.jgit.revwalk.RevWalk#lookupCommit(AnyObjectId)}.
	 * @throws JGitInternalException
	 *             a low-level exception of JGit has occurred. The original
	 *             exception can be retrieved by calling
	 *             {@link java.lang.Exception#getCause()}. Expect only
	 *             {@code IOException's} to be wrapped. Subclasses of
	 *             {@link java.io.IOException} (e.g.
	 *             {@link org.eclipse.jgit.errors.MissingObjectException}) are
	 *             typically not wrapped here but thrown as original exception
	 */
	public virtual LogCommand AddRange(AnyObjectId since, AnyObjectId until) {
		return Not(since).Add(until);
	}

	/*
	 * Add all refs as commits to start the graph traversal from.
	 *
	 * @see #add(AnyObjectId)
	 * @return {@code this}
	 * @throws java.io.IOException
	 *             the references could not be accessed
	 */
	public virtual LogCommand All() {
		foreach (Ref @ref_each in GetRepository().GetRefDatabase().GetRefs()) {
			Ref @ref = @ref_each;
			if (!@ref.IsPeeled()) {
				@ref = GetRepository().GetRefDatabase().Peel(@ref);
			}
			ObjectId objectId = @ref.GetPeeledObjectId();
			if (objectId == null) {
				objectId = @ref.GetObjectId();
			}
			RevCommit commit = null;
			try {
				commit = walk.ParseCommit(objectId);
			}
			catch (MissingObjectException e) {
				// ignore as traversal starting point:
				// - the ref points to an object that does not exist
				// - the ref points to an object that is not a commit (e.g. a
				// tree or a blob)
			}
			catch (IncorrectObjectTypeException e) {
				// ignore as traversal starting point:
				// - the ref points to an object that does not exist
				// - the ref points to an object that is not a commit (e.g. a
				// tree or a blob)
			}
			if (commit != null) {
				Add(commit);
			}
		}
		return this;
	}

	/*
	 * Show only commits that affect any of the specified paths. The path must
	 * either name a file or a directory exactly and use <code>/</code> (slash)
	 * as separator. Note that regex expressions or wildcards are not supported.
	 *
	 * @param path
	 *            a repository-relative path (with <code>/</code> as separator)
	 * @return {@code this}
	 */
	public virtual LogCommand AddPath(string path) {
		CheckCallable();
		pathFilters.Add(PathFilter.Create(path));
		return this;
	}

	/*
	 * Show all commits that are not within any of the specified paths. The path
	 * must either name a file or a directory exactly and use <code>/</code>
	 * (slash) as separator. Note that regular expressions or wildcards are not
	 * yet supported. If a path is both added and excluded from the search, then
	 * the exclusion wins.
	 *
	 * @param path
	 *            a repository-relative path (with <code>/</code> as separator)
	 * @return {@code this}
	 * @since 5.6
	 */
	public virtual LogCommand ExcludePath(string path) {
		CheckCallable();
		excludeTreeFilters.Add(PathFilter.Create(path).Negate());
		return this;
	}

	/*
	 * Skip the number of commits before starting to show the commit output.
	 *
	 * @param skip
	 *            the number of commits to skip
	 * @return {@code this}
	 */
	public virtual LogCommand SetSkip(int skip) {
		CheckCallable();
		this.skip = skip;
		return this;
	}

	/*
	 * Limit the number of commits to output.
	 *
	 * @param maxCount
	 *            the limit
	 * @return {@code this}
	 */
	public virtual LogCommand SetMaxCount(int maxCount) {
		CheckCallable();
		this.maxCount = maxCount;
		return this;
	}

	private LogCommand Add(bool include, AnyObjectId start) {
		CheckCallable();
		try {
			if (include) {
				walk.MarkStart(walk.LookupCommit(start));
				startSpecified = true;
			}
			else {
				walk.MarkUninteresting(walk.LookupCommit(start));
			}
			return this;
		}
		catch (MissingObjectException e) {
			throw e;
		}
		catch (IncorrectObjectTypeException e) {
			throw e;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(MessageFormat.Format(JGitText.Get().exceptionOccurredDuringAddingOfOptionToALogCommand, start), e);
		}
	}

	/*
	 * Set a filter for the <code>LogCommand</code>.
	 *
	 * @param aFilter
	 *            the filter that this instance of <code>LogCommand</code>
	 *            should use
	 * @return {@code this}
	 * @since 4.4
	 */
	public virtual LogCommand SetRevFilter(RevFilter aFilter) {
		CheckCallable();
		this.revFilter = aFilter;
		return this;
	}
}
