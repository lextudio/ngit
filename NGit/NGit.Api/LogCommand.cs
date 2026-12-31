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
using IRef = NGit.IRef;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using MaxCountRevFilter = NGit.Revwalk.Filter.MaxCountRevFilter;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NoHeadException = NGit.Api.Errors.NoHeadException;
using ObjectId = NGit.ObjectId;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using PathFilterGroup = NGit.Treewalk.Filter.PathFilterGroup;
using RevCommit = NGit.Revwalk.RevCommit;
using RevFilter = NGit.Revwalk.Filter.RevFilter;
using RevWalk = NGit.Revwalk.RevWalk;
using SkipRevFilter = NGit.Revwalk.Filter.SkipRevFilter;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>
/// A class used to execute a <c>Log</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-log.html"/>
/// <remarks>
/// <para>
/// Examples (<c>git</c> is a <see cref="Git"/> instance):
/// </para><para>
/// Get newest 10 commits, starting from the current branch:
///
/// <code>
/// ObjectId head = repository.resolve(Constants.HEAD);
///
/// Iterable&lt;RevCommit&gt; commits = git.log().add(head).setMaxCount(10).call();
/// </code>
/// </para><para>
///
/// Get commits only for a specific file:
///
/// <code>
/// git.log().add(head).addPath(&quot;dir/filename.txt&quot;).call();
/// </code></para>
/// </remarks>
public class LogCommand : GitCommand<Iterable<RevCommit>> {
	private RevWalk walk;

	private bool startSpecified = false;

	private RevFilter revFilter;

	private readonly List<PathFilter> pathFilters = new ArrayList<PathFilter>();

	private readonly List<TreeFilter> excludeTreeFilters = new ArrayList<TreeFilter>();

	private int maxCount = -1;

	private int skip = -1;

	/// <summary>Constructor for LogCommand.</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	protected internal LogCommand(global::NGit.Repository repo) : base(repo) {
		walk = new RevWalk(repo);
	}

	/// <summary>
	/// Executes the <c>Log</c> command with all the options and parameters
	/// collected by the setter methods (e.g. <see cref="LogCommand.Add"/>,
	/// <see cref="LogCommand.Not"/>, ..) of this class. Each instance of this class
	/// should only be used for one invocation of the command. Don't call this
	/// method twice on an instance.
	/// </summary>
	public override Iterable<RevCommit> Call() {
		CheckCallable();
		List<TreeFilter> filters = new ArrayList<TreeFilter>();
		if (!pathFilters.IsEmpty()) {
			filters.Add(AndTreeFilter.Create(PathFilterGroup.Create(pathFilters), TreeFilter.AnyDiff));
		}
		if (!excludeTreeFilters.IsEmpty()) {
			foreach (TreeFilter f in excludeTreeFilters) {
				filters.Add(AndTreeFilter.Create(f, TreeFilter.AnyDiff));
			}
		}
		if (!filters.IsEmpty()) {
			if (filters.Size() == 1) {
				walk.TreeFilter = filters.Get(0);
			}
			else {
				walk.TreeFilter = AndTreeFilter.Create(filters);
			}
		}
		if (skip > -1 && maxCount > -1) {
			walk.RevFilter = AndRevFilter.Create(SkipRevFilter.Create(skip), MaxCountRevFilter.Create(maxCount));
		}
		else if (skip > -1) {
			walk.RevFilter = SkipRevFilter.Create(skip);
		}
		else if (maxCount > -1) {
			walk.RevFilter = MaxCountRevFilter.Create(maxCount);
		}
		if (!startSpecified) {
			try {
				ObjectId headId = repo.Resolve(Constants.Head);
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
			walk.RevFilter = this.revFilter;
		}
		SetCallable(false);
		return walk;
	}

	/// <summary>Mark a commit to start graph traversal from.</summary>
	/// <seealso cref="RevWalk.MarkStart"/>
	/// <param name="start">the id of the commit to start from</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">
	/// the commit supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>. Expect only
	///             <c>IOException's</c> to be wrapped. Subclasses of
	///             <see cref="System.IO.IOException"/> (e.g.
	///             <see cref="MissingObjectException"/>) are
	///             typically not wrapped here but thrown as original exception
	/// </exception>
	public virtual LogCommand Add(AnyObjectId start) {
		return Add(true, start);
	}

	/// <summary>Same as <c>--not start</c>, or <c>^start</c></summary>
	/// <param name="start">a <see cref="AnyObjectId"/></param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">
	/// the commit supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>. Expect only
	///             <c>IOException's</c> to be wrapped. Subclasses of
	///             <see cref="System.IO.IOException"/> (e.g.
	///             <see cref="MissingObjectException"/>) are
	///             typically not wrapped here but thrown as original exception
	/// </exception>
	public virtual LogCommand Not(AnyObjectId start) {
		return Add(false, start);
	}

	/// <summary>Adds the range <c>since..until</c></summary>
	/// <param name="since">a <see cref="AnyObjectId"/> object.</param>
	/// <param name="until">a <see cref="AnyObjectId"/> object.</param>
	/// <returns><c>this</c></returns>
	/// <exception cref="MissingObjectException">
	/// the commit supplied is not available from the object
	///             database. This usually indicates the supplied commit is
	///             invalid, but the reference was constructed during an earlier
	///             invocation to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object was not parsed yet and it was discovered during
	///             parsing that it is not actually a commit. This usually
	///             indicates the caller supplied a non-commit SHA-1 to
	///             <see cref="RevWalk.LookupCommit"/>.
	/// </exception>
	/// <exception cref="JGitInternalException">
	/// a low-level exception of JGit has occurred. The original
	///             exception can be retrieved by calling
	///             <c>java.lang.Exception.getCause()</c>. Expect only
	///             <c>IOException's</c> to be wrapped. Subclasses of
	///             <see cref="System.IO.IOException"/> (e.g.
	///             <see cref="MissingObjectException"/>) are
	///             typically not wrapped here but thrown as original exception
	/// </exception>
	public virtual LogCommand AddRange(AnyObjectId since, AnyObjectId until) {
		return Not(since).Add(until);
	}

	/// <summary>Add all refs as commits to start the graph traversal from.</summary>
	/// <seealso cref="LogCommand.Add"/>
	/// <returns><c>this</c></returns>
	/// <exception cref="System.IO.IOException">the references could not be accessed</exception>
	public virtual LogCommand All() {
		foreach (IRef @ref_each in Repository.RefDatabase.GetRefs()) {
			IRef @ref = @ref_each;
			if (!@ref.IsPeeled) {
				@ref = Repository.RefDatabase.Peel(@ref);
			}
			ObjectId objectId = @ref.PeeledObjectId;
			if (objectId == null) {
				objectId = @ref.ObjectId;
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

	/// <summary>
	/// Show only commits that affect any of the specified paths. The path must
	/// either name a file or a directory exactly and use <c>/</c> (slash)
	/// as separator. Note that regex expressions or wildcards are not supported.
	/// </summary>
	/// <param name="path">a repository-relative path (with <c>/</c> as separator)</param>
	/// <returns><c>this</c></returns>
	public virtual LogCommand AddPath(string path) {
		CheckCallable();
		pathFilters.Add(PathFilter.Create(path));
		return this;
	}

	/// <summary>
	/// Show all commits that are not within any of the specified paths. The path
	/// must either name a file or a directory exactly and use <c>/</c>
	/// (slash) as separator. Note that regular expressions or wildcards are not
	/// yet supported. If a path is both added and excluded from the search, then
	/// the exclusion wins.
	/// </summary>
	/// <param name="path">a repository-relative path (with <c>/</c> as separator)</param>
	/// <returns><c>this</c></returns>
	public virtual LogCommand ExcludePath(string path) {
		CheckCallable();
		excludeTreeFilters.Add(PathFilter.Create(path).Negate());
		return this;
	}

	/// <summary>Skip the number of commits before starting to show the commit output.</summary>
	/// <param name="skip">the number of commits to skip</param>
	/// <returns><c>this</c></returns>
	public virtual LogCommand SetSkip(int skip) {
		CheckCallable();
		this.skip = skip;
		return this;
	}

	/// <summary>Limit the number of commits to output.</summary>
	/// <param name="maxCount">the limit</param>
	/// <returns><c>this</c></returns>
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

	/// <summary>Set a filter for the <c>LogCommand</c>.</summary>
	/// <param name="aFilter">
	/// the filter that this instance of <c>LogCommand</c>
	///            should use
	/// </param>
	/// <returns><c>this</c></returns>
	public virtual LogCommand SetRevFilter(RevFilter aFilter) {
		CheckCallable();
		this.revFilter = aFilter;
		return this;
	}
}
