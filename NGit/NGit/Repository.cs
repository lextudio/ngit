/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2006-2010, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2012, Shawn O. Pearce <spearce@spearce.org>
 * Copyright (C) 2012, Daniel Megert <daniel_megert@ch.ibm.com>
 * Copyright (C) 2017, Wim Jongman <wim.jongman@remainsoftware.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using AmbiguousObjectException = NGit.Errors.AmbiguousObjectException;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCache = NGit.Dircache.DirCache;
using FileUtils = NGit.Util.FileUtils;
using GC = NGit.Internal.Storage.File.GC;
using IAttributesNodeProvider = NGit.Attributes.IAttributesNodeProvider;
using IIndexChangedListener = NGit.Events.IIndexChangedListener;
using IO = NGit.Util.IO;
using IRepositoryListener = NGit.Events.IRepositoryListener;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using IndexChangedListenerLambda = NGit.Events.IndexChangedListenerLambda;
using JGitText = NGit.Internal.JGitText;
using MissingObjectException = NGit.Errors.MissingObjectException;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using RawParseUtils = NGit.Util.RawParseUtils;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;
using RevBlob = NGit.Revwalk.RevBlob;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using RevisionSyntaxException = NGit.Errors.RevisionSyntaxException;
using SystemReader = NGit.Util.SystemReader;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>Represents a Git repository.</summary>
/// <remarks>
/// <para>
/// A repository holds all objects and refs used for managing source code (could
/// be any type of file, but source code is what SCM's are typically used for).
/// </para><para>
/// The thread-safety of a <see cref="Repository"/> very much
/// depends on the concrete implementation. Applications working with a generic
/// <c>Repository</c> type must not assume the instance is thread-safe.
/// </para><list type="bullet">
/// <item><description><c>FileRepository</c> is thread-safe.
/// </description></item><item><description><c>DfsRepository</c> thread-safety is determined by its subclass.
/// </description></item></list>
/// </remarks>
public abstract class Repository : AutoCloseable {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(Repository));

	private static readonly global::NGit.Events.ListenerList globalListeners = new global::NGit.Events.ListenerList();

	/// <summary>
	/// Branch names containing slashes should not have a name component that is
	/// one of the reserved device names on Windows.
	/// </summary>
	/// <seealso cref="Repository.NormalizeBranchName"/>
	[Sharpen.JavaName("FORBIDDEN_BRANCH_NAME_COMPONENTS")] private static readonly Pattern ForbiddenBranchNameComponents = Pattern.Compile("(^|/)(aux|com[1-9]|con|lpt[1-9]|nul|prn)(\\.[^/]*)?", Pattern.CASE_INSENSITIVE);

	/// <summary>Get the global listener list observing all events in this JVM.</summary>
	/// <returns>the global listener list observing all events in this JVM.</returns>
	public static global::NGit.Events.ListenerList GetGlobalListenerList() {
		return globalListeners;
	}

	/// <summary>Use counter</summary>
	internal readonly AtomicInteger useCnt = new AtomicInteger(1);

	internal readonly AtomicLong closedAt = new AtomicLong();

	/// <summary>$GIT_DIR: metadata directory holding the repository's critical files.</summary>
	private readonly File gitDir;

	/// <summary>$GIT_COMMON_DIR: metadata directory holding the common repository's critical files.</summary>
	private readonly File gitCommonDir;

	/// <summary>File abstraction used to resolve paths.</summary>
	private readonly global::NGit.Util.FS fs;

	private readonly global::NGit.Events.ListenerList myListeners = new global::NGit.Events.ListenerList();

	/// <summary>If not bare, the top level directory of the working files.</summary>
	private readonly File workTree;

	/// <summary>If not bare, the index file caching the working file states.</summary>
	private readonly File indexFile;

	private readonly string initialBranch;

	private readonly AtomicReference<bool?> caseInsensitiveWorktree = new AtomicReference<bool?>();

	/// <summary>Initialize a new repository instance.</summary>
	/// <param name="options">options to configure the repository.</param>
	protected internal Repository(BaseRepositoryBuilder options) {
		gitDir = options.GitDir;
		gitCommonDir = options.GitCommonDir;
		fs = options.FS;
		workTree = options.WorkTree;
		indexFile = options.IndexFile;
		initialBranch = options.InitialBranch;
	}

	/// <summary>Get listeners observing only events on this repository.</summary>
	/// <value>listeners observing only events on this repository.</value>
	public virtual global::NGit.Events.ListenerList ListenerList => myListeners;

	/// <summary>Fire an event to all registered listeners.</summary>
	/// <param name="event">the event to deliver.</param>
	/// <remarks>
	/// The source repository of the event is automatically set to this
	/// repository, before the event is delivered to any listeners.
	/// </remarks>
	public virtual void FireEvent<T>(global::NGit.Events.RepositoryEvent<T> @event) where T : IRepositoryListener {
		@event.Repository = this;
		myListeners.Dispatch<T>(@event);
		globalListeners.Dispatch<T>(@event);
	}

	/// <summary>Create a new Git repository.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <seealso cref="Repository.Create"/>
	/// <remarks>
	/// Repository with working tree is created using this method. This method is
	/// the same as <c>create(false)</c>.
	/// </remarks>
	public virtual void Create() {
		Create(false);
	}

	/// <summary>
	/// Create a new Git repository initializing the necessary files and
	/// directories.
	/// </summary>
	/// <param name="bare">
	/// if true, a bare repository (a repository without a working
	///            directory) is created.
	/// </param>
	/// <exception cref="System.IO.IOException">in case of IO problem</exception>
	public abstract void Create(bool bare);

	/// <summary>Get local metadata directory</summary>
	/// <value>local metadata directory; <c>null</c> if repository isn't local.</value>
	/*
	 * TODO This method should be annotated as Nullable, because in some
	 * specific configurations metadata is not located in the local file system
	 * (for example in memory databases). In "usual" repositories this
	 * annotation would only cause compiler errors at places where the actual
	 * directory can never be null.
	 */
	public virtual File Directory => gitDir;

	/// <summary>Get repository identifier.</summary>
	/// <value>
	/// repository identifier. The returned identifier has to be unique
	///         within a given Git server.
	/// </value>
	public abstract string Identifier { get; }

	/// <summary>Get common dir.</summary>
	/// <value>$GIT_COMMON_DIR: local common metadata directory;</value>
	public virtual File CommonDirectory => gitCommonDir;

	/// <summary>Get the object database which stores this repository's data.</summary>
	/// <value>the object database which stores this repository's data.</value>
	public abstract global::NGit.ObjectDatabase ObjectDatabase { get; }

	/// <summary>Create a new inserter to create objects in <see cref="Repository.ObjectDatabase"/>.</summary>
	/// <returns>a new inserter to create objects in <see cref="Repository.ObjectDatabase"/>.</returns>
	public virtual ObjectInserter NewObjectInserter() {
		return ObjectDatabase.NewInserter();
	}

	/// <summary>Create a new reader to read objects from <see cref="Repository.ObjectDatabase"/>.</summary>
	/// <returns>a new reader to read objects from <see cref="Repository.ObjectDatabase"/>.</returns>
	public virtual ObjectReader NewObjectReader() {
		return ObjectDatabase.NewReader();
	}

	/// <summary>Get the reference database which stores the reference namespace.</summary>
	/// <value>the reference database which stores the reference namespace.</value>
	public abstract global::NGit.RefDatabase RefDatabase { get; }

	/// <summary>Get the configuration of this repository.</summary>
	/// <returns>the configuration of this repository.</returns>
	public abstract StoredConfig GetConfig();

	/// <summary>Create a new <see cref="IAttributesNodeProvider"/>.</summary>
	/// <returns>
	/// a new <see cref="IAttributesNodeProvider"/>.
	///         This <see cref="IAttributesNodeProvider"/>
	///         is lazy loaded only once. It means that it will not be updated
	///         after loading. Prefer creating new instance for each use.
	/// </returns>
	public abstract IAttributesNodeProvider CreateAttributesNodeProvider();

	/// <summary>Get the used file system abstraction.</summary>
	/// <value>
	/// the used file system abstraction, or <c>null</c> if
	///         repository isn't local.
	/// </value>
	/*
	 * TODO This method should be annotated as Nullable, because in some
	 * specific configurations metadata is not located in the local file system
	 * (for example in memory databases). In "usual" repositories this
	 * annotation would only cause compiler errors at places where the actual
	 * directory can never be null.
	 */
	public virtual global::NGit.Util.FS FS => fs;

	/// <summary>Open an object from this repository.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <returns>
	/// a <see cref="ObjectLoader"/> for accessing the
	///         object.
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This is a one-shot call interface which may be faster than allocating a
	/// <see cref="Repository.NewObjectReader"/> to perform the lookup.
	/// </remarks>
	public virtual ObjectLoader Open(AnyObjectId objectId) {
		return ObjectDatabase.Open(objectId);
	}

	/// <summary>Open an object from this repository.</summary>
	/// <param name="objectId">identity of the object to open.</param>
	/// <param name="typeHint">
	/// hint about the type of object being requested, e.g.
	///            <see cref="Constants.ObjBlob"/>;
	///            <see cref="ObjectReader.ObjAny"/> if the
	///            object type is not known, or does not matter to the caller.
	/// </param>
	/// <returns>
	/// a <see cref="ObjectLoader"/> for accessing the
	///         object.
	/// </returns>
	/// <exception cref="MissingObjectException">the object does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// typeHint was not OBJ_ANY, and the object's actual type does
	///             not match typeHint.
	/// </exception>
	/// <exception cref="System.IO.IOException">the object store cannot be accessed.</exception>
	/// <remarks>
	/// This is a one-shot call interface which may be faster than allocating a
	/// <see cref="Repository.NewObjectReader"/> to perform the lookup.
	/// </remarks>
	public virtual ObjectLoader Open(AnyObjectId objectId, int typeHint) {
		return ObjectDatabase.Open(objectId, typeHint);
	}

	/// <summary>Create a command to update, create or delete a ref in this repository.</summary>
	/// <param name="ref">name of the ref the caller wants to modify.</param>
	/// <returns>
	/// an update command. The caller must finish populating this command
	///         and then invoke one of the update methods to actually make a
	///         change.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// a symbolic ref was passed in and could not be resolved back
	///             to the base ref, as the symbolic ref could not be read.
	/// </exception>
	public virtual RefUpdate UpdateRef(string @ref) {
		return UpdateRef(@ref, false);
	}

	/// <summary>Create a command to update, create or delete a ref in this repository.</summary>
	/// <param name="ref">name of the ref the caller wants to modify.</param>
	/// <param name="detach">true to create a detached head</param>
	/// <returns>
	/// an update command. The caller must finish populating this command
	///         and then invoke one of the update methods to actually make a
	///         change.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// a symbolic ref was passed in and could not be resolved back
	///             to the base ref, as the symbolic ref could not be read.
	/// </exception>
	public virtual RefUpdate UpdateRef(string @ref, bool detach) {
		return RefDatabase.NewUpdate(@ref, detach);
	}

	/// <summary>Create a command to rename a ref in this repository</summary>
	/// <param name="fromRef">name of ref to rename from</param>
	/// <param name="toRef">name of ref to rename to</param>
	/// <returns>an update command that knows how to rename a branch to another.</returns>
	/// <exception cref="System.IO.IOException">the rename could not be performed.</exception>
	public virtual RefRename RenameRef(string fromRef, string toRef) {
		return RefDatabase.NewRename(fromRef, toRef);
	}

	/// <summary>
	/// Parse a git revision string and return an object id.
	///
	/// Combinations of these operators are supported:
	/// </summary>
	/// <param name="revstr">A git object references expression</param>
	/// <returns>
	/// an ObjectId or <c>null</c> if revstr can't be resolved to any
	///         ObjectId
	/// </returns>
	/// <exception cref="AmbiguousObjectException">
	/// <c>revstr</c> contains an abbreviated ObjectId and this
	///             repository contains more than one object which match to the
	///             input abbreviation.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the id parsed does not meet the type required to finish
	///             applying the operators in the expression.
	/// </exception>
	/// <exception cref="RevisionSyntaxException">
	/// the expression is not supported by this implementation, or
	///             does not meet the standard syntax.
	/// </exception>
	/// <exception cref="System.IO.IOException">on serious errors</exception>
	/// <remarks>
	/// <list type="bullet">
	/// <item><description>HEAD, MERGE_HEAD, FETCH_HEAD</description></item>
	/// <item><description>SHA-1: a complete or abbreviated SHA-1</description></item>
	/// <item><description>refs/...: a complete reference name</description></item>
	/// <item><description>short-name: a short reference name under <c>refs/heads</c>,
	/// <c>refs/tags</c>, or <c>refs/remotes</c> namespace</description></item>
	/// <item><description>tag-NN-gABBREV: output from describe, parsed by treating
	/// <c>ABBREV</c> as an abbreviated SHA-1.</description></item>
	/// <item><description>id^: first parent of commit id, this is the same
	/// as <c>id^1</c></description></item>
	/// <item><description>id^0: ensure id is a commit</description></item>
	/// <item><description>id^n: n-th parent of commit id</description></item>
	/// <item><description>id~n: n-th historical ancestor of id, by first
	/// parent. <c>id~3</c> is equivalent to <c>id^1^1^1</c> or <c>id^^^</c>.</description></item>
	/// <item><description>id:path: Lookup path under tree named by id</description></item>
	/// <item><description>id^{commit}: ensure id is a commit</description></item>
	/// <item><description>id^{tree}: ensure id is a tree</description></item>
	/// <item><description>id^{tag}: ensure id is a tag</description></item>
	/// <item><description>id^{blob}: ensure id is a blob</description></item>
	/// </list>
	///
	/// <para>
	/// The following operators are specified by Git conventions, but are not
	/// supported by this method:
	/// </para><list type="bullet">
	/// <item><description>ref@{n}: n-th version of ref as given by its reflog</description></item>
	/// <item><description>ref@{time}: value of ref at the designated time</description></item>
	/// </list>
	/// </remarks>
	public virtual ObjectId Resolve(string revstr) {
		using (RevWalk rw = new RevWalk(this))
		{
			rw.RetainBody = false;
			object resolved = Resolve(rw, revstr);
			if (resolved is string) {
				IRef @ref = FindRef((string)resolved);
				return @ref != null ? @ref.Leaf.ObjectId : null;
			}
			return (ObjectId)resolved;
		}
	}

	/// <summary>
	/// Simplify an expression, but unlike <see cref="Repository.Resolve"/> it will not
	/// resolve a branch passed or resulting from the expression, such as @{-}.
	/// Thus this method can be used to process an expression to a method that
	/// expects a branch or revision id.
	/// </summary>
	/// <param name="revstr">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// object id or ref name from resolved expression or <c>null</c> if
	///         given expression cannot be resolved
	/// </returns>
	/// <exception cref="AmbiguousObjectException">if a shortened ObjectId was ambiguous</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string Simplify(string revstr) {
		using (RevWalk rw = new RevWalk(this))
		{
			rw.RetainBody = true;
			object resolved = Resolve(rw, revstr);
			if (resolved != null) {
				if (resolved is string) {
					return (string)resolved;
				}
				return ((AnyObjectId)resolved).GetName();
			}
			return null;
		}
	}

	private object Resolve(RevWalk rw, string revstr) {
		char[] revChars = revstr.ToCharArray();
		RevObject rev = null;
		string name = null;
		int done = 0;
		for (int i = 0; i < revChars.Length; ++i) {
			switch (revChars[i]) {
			case '^':
				if (rev == null) {
					if (name == null) {
						if (done == 0) {
							name = Strings.New(revChars, done, i);
						}
						else {
							done = i + 1;
							break;
						}
					}
					rev = ParseSimple(rw, name);
					name = null;
					if (rev == null) {
						return null;
					}
				}
				if (i + 1 < revChars.Length) {
					switch (revChars[i + 1]) {
					case '0':
					case '1':
					case '2':
					case '3':
					case '4':
					case '5':
					case '6':
					case '7':
					case '8':
					case '9':
						int j;
						rev = rw.ParseCommit(rev);
						for (j = i + 1; j < revChars.Length; ++j) {
							if (!Character.IsDigit(revChars[j])) {
								break;
							}
						}
						string parentnum = Strings.New(revChars, i + 1, j - i - 1);
						int pnum;
						try {
							pnum = Integer.ParseInt(parentnum);
						}
						catch (NumberFormatException e) {
							RevisionSyntaxException rse = new RevisionSyntaxException(JGitText.Get().invalidCommitParentNumber, revstr);
							rse.InitCause(e);
							throw rse;
						}
						if (pnum != 0) {
							RevCommit commit = (RevCommit)rev;
							if (pnum > commit.ParentCount) {
								rev = null;
							}
							else {
								rev = commit.GetParent(pnum - 1);
							}
						}
						i = j - 1;
						done = j;
						break;
					case '{':
						int k;
						string item = null;
						for (k = i + 2; k < revChars.Length; ++k) {
							if (revChars[k] == '}') {
								item = Strings.New(revChars, i + 2, k - i - 2);
								break;
							}
						}
						i = k;
						if (item != null) {
							if (item.Equals("tree")) {
								//$NON-NLS-1$
								rev = rw.ParseTree(rev);
							}
							else if (item.Equals("commit")) {
								//$NON-NLS-1$
								rev = rw.ParseCommit(rev);
							}
							else if (item.Equals("blob")) {
								//$NON-NLS-1$
								rev = rw.Peel(rev);
								if (!(rev is RevBlob)) {
									throw new IncorrectObjectTypeException(rev, Constants.TypeBlob);
								}
							}
							else if (item.IsEmpty()) {
								rev = rw.Peel(rev);
							}
							else {
								throw new RevisionSyntaxException(revstr);
							}
						}
						else {
							throw new RevisionSyntaxException(revstr);
						}
						done = k;
						break;
					default:
						rev = rw.Peel(rev);
						if (rev is RevCommit) {
							RevCommit commit = ((RevCommit)rev);
							if (commit.ParentCount == 0) {
								rev = null;
							}
							else {
								rev = commit.GetParent(0);
							}
						}
						else {
							throw new IncorrectObjectTypeException(rev, Constants.TypeCommit);
						}
						break;
					}
				}
				else {
					rev = rw.Peel(rev);
					if (rev is RevCommit) {
						RevCommit commit = ((RevCommit)rev);
						if (commit.ParentCount == 0) {
							rev = null;
						}
						else {
							rev = commit.GetParent(0);
						}
					}
					else {
						throw new IncorrectObjectTypeException(rev, Constants.TypeCommit);
					}
				}
				done = i + 1;
				break;
			case '~':
				if (rev == null) {
					if (name == null) {
						if (done == 0) {
							name = Strings.New(revChars, done, i);
						}
						else {
							done = i + 1;
							break;
						}
					}
					rev = ParseSimple(rw, name);
					name = null;
					if (rev == null) {
						return null;
					}
				}
				rev = rw.Peel(rev);
				if (!(rev is RevCommit)) {
					throw new IncorrectObjectTypeException(rev, Constants.TypeCommit);
				}
				int l;
				for (l = i + 1; l < revChars.Length; ++l) {
					if (!Character.IsDigit(revChars[l])) {
						break;
					}
				}
				int dist;
				if (l - i > 1) {
					string distnum = Strings.New(revChars, i + 1, l - i - 1);
					try {
						dist = Integer.ParseInt(distnum);
					}
					catch (NumberFormatException e) {
						RevisionSyntaxException rse = new RevisionSyntaxException(JGitText.Get().invalidAncestryLength, revstr);
						rse.InitCause(e);
						throw rse;
					}
				}
				else {
					dist = 1;
				}
				while (dist > 0) {
					RevCommit commit = (RevCommit)rev;
					if (commit.ParentCount == 0) {
						rev = null;
						break;
					}
					commit = commit.GetParent(0);
					rw.ParseHeaders(commit);
					rev = commit;
					--dist;
				}
				i = l - 1;
				done = l;
				break;
			case '@':
				if (rev != null) {
					throw new RevisionSyntaxException(revstr);
				}
				if (i + 1 == revChars.Length) {
					continue;
				}
				if (i + 1 < revChars.Length && revChars[i + 1] != '{') {
					continue;
				}
				int m;
				string time = null;
				for (m = i + 2; m < revChars.Length; ++m) {
					if (revChars[m] == '}') {
						time = Strings.New(revChars, i + 2, m - i - 2);
						break;
					}
				}
				if (time != null) {
					if (time.Equals("upstream")) {
						//$NON-NLS-1$
						if (name == null) {
							name = Strings.New(revChars, done, i);
						}
						if (name.IsEmpty()) {
							name = Constants.Head;
						}
						if (!IsValidRefName("x/" + name)) {
							throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidRefName, name), revstr);
						}
						IRef @ref = FindRef(name);
						name = null;
						if (@ref == null) {
							return null;
						}
						if (@ref.IsSymbolic) {
							@ref = @ref.Leaf;
						}
						name = @ref.Name;
						RemoteConfig remoteConfig;
						try {
							remoteConfig = new RemoteConfig(GetConfig(), "origin");
							//$NON-NLS-1$
						}
						catch (URISyntaxException e) {
							RevisionSyntaxException rse = new RevisionSyntaxException(revstr);
							rse.InitCause(e);
							throw rse;
						}
						string remoteBranchName = GetConfig().GetString(ConfigConstants.ConfigBranchSection, ShortenRefName(@ref.Name), ConfigConstants.ConfigKeyMerge);
						List<RefSpec> fetchRefSpecs = remoteConfig.FetchRefSpecs;
						foreach (RefSpec refSpec in fetchRefSpecs) {
							if (refSpec.MatchSource(remoteBranchName)) {
								RefSpec expandFromSource = refSpec.ExpandFromSource(remoteBranchName);
								name = expandFromSource.Destination;
								break;
							}
						}
						if (name == null) {
							throw new RevisionSyntaxException(revstr);
						}
					}
					else if (time.Matches("^-\\d+$")) {
						//$NON-NLS-1$
						if (name != null) {
							throw new RevisionSyntaxException(revstr);
						}
						string previousCheckout = ResolveReflogCheckout(-Integer.ParseInt(time));
						if (ObjectId.IsId(previousCheckout)) {
							rev = ParseSimple(rw, previousCheckout);
						}
						else {
							name = previousCheckout;
						}
					}
					else {
						if (name == null) {
							name = Strings.New(revChars, done, i);
						}
						if (name.IsEmpty()) {
							name = Constants.Head;
						}
						if (!IsValidRefName("x/" + name)) {
							throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidRefName, name), revstr);
						}
						IRef @ref = FindRef(name);
						name = null;
						if (@ref == null) {
							return null;
						}
						// @{n} means current branch, not HEAD@{1} unless
						// detached
						if (@ref.IsSymbolic) {
							@ref = @ref.Leaf;
						}
						rev = ResolveReflog(rw, @ref, time);
					}
					i = m;
				}
				else {
					throw new RevisionSyntaxException(revstr);
				}
				break;
			case ':':
				{
					RevTree tree;
					if (rev == null) {
						if (name == null) {
							name = Strings.New(revChars, done, i);
						}
						if (name.IsEmpty()) {
							name = Constants.Head;
						}
						rev = ParseSimple(rw, name);
						name = null;
					}
					if (rev == null) {
						return null;
					}
					tree = rw.ParseTree(rev);
					if (i == revChars.Length - 1) {
						return tree.Copy();
					}
					TreeWalk tw = TreeWalk.ForPath(rw.ObjectReader, Strings.New(revChars, i + 1, revChars.Length - i - 1), tree);
					return tw != null ? tw.GetObjectId(0) : null;
				}
			default:
				if (rev != null) {
					throw new RevisionSyntaxException(revstr);
				}
				break;
			}
		}
		if (rev != null) {
			return rev.Copy();
		}
		if (name != null) {
			return name;
		}
		if (done == revstr.Length) {
			return null;
		}
		name = revstr.Substring(done);
		if (!IsValidRefName("x/" + name)) {
			throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidRefName, name), revstr);
		}
		if (FindRef(name) != null) {
			return name;
		}
		return ResolveSimple(name);
	}

	private static bool IsHex(char c) {
		return ('0' <= c && c <= '9') || ('a' <= c && c <= 'f') || ('A' <= c && c <= 'F');
	}

	private static bool IsAllHex(string str, int ptr) {
		while (ptr < str.Length) {
			if (!IsHex(str[ptr++])) {
				return false;
			}
		}
		return true;
	}

	private RevObject ParseSimple(RevWalk rw, string revstr) {
		ObjectId id = ResolveSimple(revstr);
		return id != null ? rw.ParseAny(id) : null;
	}

	private ObjectId ResolveSimple(string revstr) {
		if (ObjectId.IsId(revstr)) {
			return ObjectId.FromString(revstr);
		}
		if (IsValidRefName("x/" + revstr)) {
			//$NON-NLS-1$
			IRef r = RefDatabase.FindRef(revstr);
			if (r != null) {
				return r.ObjectId;
			}
		}
		if (AbbreviatedObjectId.IsId(revstr)) {
			return ResolveAbbreviation(revstr);
		}
		int dashg = revstr.IndexOfOrdinal("-g");
		//$NON-NLS-1$
		if ((dashg + 5) < revstr.Length && 0 <= dashg && IsHex(revstr[dashg + 2]) && IsHex(revstr[dashg + 3]) && IsAllHex(revstr, dashg + 4)) {
			// Possibly output from git describe?
			string s = revstr.Substring(dashg + 2);
			if (AbbreviatedObjectId.IsId(s)) {
				return ResolveAbbreviation(s);
			}
		}
		return null;
	}

	private string ResolveReflogCheckout(int checkoutNo) {
		IReflogReader reader = GetReflogReader(Constants.Head);
		if (reader == null) {
			return null;
		}
		List<IReflogEntry> reflogEntries = reader.GetReverseEntries();
		foreach (IReflogEntry entry in reflogEntries) {
			ICheckoutEntry checkout = entry.ParseCheckout();
			if (checkout != null) {
				if (checkoutNo-- == 1) {
					return checkout.FromBranch;
				}
			}
		}
		return null;
	}

	private RevCommit ResolveReflog(RevWalk rw, IRef @ref, string time) {
		int number;
		try {
			number = Integer.ParseInt(time);
		}
		catch (NumberFormatException nfe) {
			RevisionSyntaxException rse = new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidReflogRevision, time));
			rse.InitCause(nfe);
			throw rse;
		}
		System.Diagnostics.Debug.Assert(number >= 0);
		IReflogReader reader = GetReflogReader(@ref.Name);
		if (reader == null) {
			throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().reflogEntryNotFound, Integer.ValueOf(number), @ref.Name));
		}
		IReflogEntry entry = reader.GetReverseEntry(number);
		if (entry == null) {
			throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().reflogEntryNotFound, Integer.ValueOf(number), @ref.Name));
		}
		return rw.ParseCommit(entry.NewId);
	}

	private ObjectId ResolveAbbreviation(string revstr) {
		AbbreviatedObjectId id = AbbreviatedObjectId.FromString(revstr);
		using (ObjectReader reader = NewObjectReader())
		{
			Collection<ObjectId> matches = reader.Resolve(id);
			if (matches.IsEmpty()) {
				return null;
			}
			else if (matches.Size() == 1) {
				return matches.Iterator().Next();
			}
			else {
				throw new AmbiguousObjectException(id, matches);
			}
		}
	}

	/// <summary>Increment the use counter by one, requiring a matched <c>close()</c>.</summary>
	public virtual void IncrementOpen() {
		useCnt.IncrementAndGet();
	}

	/// <summary>Decrement the use count, and maybe close resources.</summary>
	public virtual void Close() {
		int newCount = useCnt.DecrementAndGet();
		if (newCount == 0) {
			if (RepositoryCache.IsCached(this)) {
				closedAt.Set(JavaSystem.CurrentTimeMillis());
			}
			else {
				DoClose();
			}
		}
		else if (newCount == -1) {
			// should not happen, only log when useCnt became negative to
			// minimize number of log entries
			string message = MessageFormat.Format(JGitText.Get().corruptUseCnt, ToString());
			if (Log.IsDebugEnabled()) {
				Log.Debug(message, new System.InvalidOperationException());
			}
			else {
				Log.Warn(message);
			}
			if (RepositoryCache.IsCached(this)) {
				closedAt.Set(JavaSystem.CurrentTimeMillis());
			}
		}
	}

	/// <summary>Invoked when the use count drops to zero during <c>close()</c>.</summary>
	/// <remarks>The default implementation closes the object and ref databases.</remarks>
	protected internal virtual void DoClose() {
		ObjectDatabase.Close();
		RefDatabase.Close();
	}

	public override string ToString() {
		string desc;
		File directory = Directory;
		if (directory != null) {
			desc = directory.GetPath();
		}
		else {
			desc = this.GetType().GetSimpleName() + "-" + JavaSystem.IdentityHashCode(this);
		}
		return "Repository[" + desc + "]";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/// <summary>Get the name of the reference that <c>HEAD</c> points to.</summary>
	/// <value>
	/// name of current branch (for example <c>refs/heads/master</c>),
	///         an ObjectId in hex format if the current branch is detached, or
	///         <c>null</c> if the repository is corrupt and has no HEAD
	///         reference.
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// This is essentially the same as doing:
	///
	/// <code>
	/// return exactRef(Constants.HEAD).getTarget().getName()
	/// </code>
	///
	/// Except when HEAD is detached, in which case this method returns the
	/// current ObjectId in hexadecimal string format.
	/// </remarks>
	public virtual string FullBranch {
		get {
			IRef head = ExactRef(Constants.Head);
			if (head == null) {
				return null;
			}
			if (head.IsSymbolic) {
				return head.Target.Name;
			}
			ObjectId objectId = head.ObjectId;
			if (objectId != null) {
				return objectId.Name();
			}
			return null;
		}
	}

	/// <summary>Get the short name of the current branch that <c>HEAD</c> points to.</summary>
	/// <value>
	/// name of current branch (for example <c>master</c>), an ObjectId
	///         in hex format if the current branch is detached, or <c>null</c>
	///         if the repository is corrupt and has no HEAD reference.
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// This is essentially the same as <see cref="Repository.FullBranch"/>, except the
	/// leading prefix <c>refs/heads/</c> is removed from the reference before
	/// it is returned to the caller.
	/// </remarks>
	public virtual string Branch {
		get {
			string name = FullBranch;
			if (name != null) {
				return ShortenRefName(name);
			}
			return null;
		}
	}

	/// <summary>Get the initial branch name of a new repository</summary>
	/// <value>the initial branch name of a new repository</value>
	protected internal virtual string InitialBranch => initialBranch;

	/// <summary>Objects known to exist but not expressed by <see cref="Repository.AllRefs"/>.</summary>
	/// <returns>unmodifiable collection of other known objects.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// When a repository borrows objects from another repository, it can
	/// advertise that it safely has that other repository's references, without
	/// exposing any other details about the other repository. This may help a
	/// client trying to push changes avoid pushing more than it needs to.
	/// </remarks>
	public virtual Set<ObjectId> GetAdditionalHaves() {
		return Collections.EmptySet<ObjectId>();
	}

	/// <summary>Get a ref by name.</summary>
	/// <param name="name">
	/// the name of the ref to lookup. Must not be a short-hand form;
	///            e.g., "master" is not automatically expanded to
	///            "refs/heads/master".
	/// </param>
	/// <returns>the Ref with the given name, or <c>null</c> if it does not exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public IRef ExactRef(string name) {
		return RefDatabase.ExactRef(name);
	}

	/// <summary>Search for a ref by (possibly abbreviated) name.</summary>
	/// <param name="name">
	/// the name of the ref to lookup. May be a short-hand form, e.g.
	///            "master" which is automatically expanded to
	///            "refs/heads/master" if "refs/heads/master" already exists.
	/// </param>
	/// <returns>the Ref with the given name, or <c>null</c> if it does not exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public IRef FindRef(string name) {
		return RefDatabase.FindRef(name);
	}

	/// <summary>
	/// Get mutable map of all known refs, including symrefs like HEAD that may
	/// not point to any object yet.
	/// </summary>
	/// <value>mutable map of all known refs (heads, tags, remotes).</value>
	/// <remarks>Deprecated. use <c>getRefDatabase().getRefs()</c> instead.</remarks>
	public virtual Map<string, IRef> AllRefs {
		get {
			try {
				return RefDatabase.GetRefs(global::NGit.RefDatabase.All);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	/// <summary>Get mutable map of all tags</summary>
	/// <value>
	/// mutable map of all tags; key is short tag name ("v1.0") and value
	///         of the entry contains the ref with the full tag name
	///         ("refs/tags/v1.0").
	/// </value>
	/// <remarks>Deprecated. use <c>getRefDatabase().getRefsByPrefix(R_TAGS)</c> instead</remarks>
	public virtual Map<string, IRef> Tags {
		get {
			try {
				return RefDatabase.GetRefs(Constants.RTags);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	/// <summary>Peel a possibly unpeeled reference to an annotated tag.</summary>
	/// <param name="ref">The ref to peel</param>
	/// <returns>
	/// <c>ref</c> if <c>ref.isPeeled()</c> is true; else a
	///         new Ref object representing the same data as Ref, but isPeeled()
	///         will be true and getPeeledObjectId will contain the peeled object
	///         (or null).
	/// </returns>
	/// <remarks>
	/// If the ref cannot be peeled (as it does not refer to an annotated tag)
	/// the peeled id stays null, but <see cref="IRef.IsPeeled"/>
	/// will be true.
	/// </remarks>
	private IRef Peel(IRef @ref) {
		try {
			return RefDatabase.Peel(@ref);
		}
		catch (System.IO.IOException e) {
			// Historical accident; if the reference cannot be peeled due
			// to some sort of repository access problem we claim that the
			// same as if the reference was not an annotated tag.
			return @ref;
		}
	}

	/// <summary>Get a map with all objects referenced by a peeled ref.</summary>
	/// <value>a map with all objects referenced by a peeled ref.</value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual Map<AnyObjectId, Set<IRef>> AllRefsByPeeledObjectId {
		get {
			List<IRef> allRefs = RefDatabase.GetRefs();
			Map<AnyObjectId, Set<IRef>> ret = new HashMap<AnyObjectId, Set<IRef>>(allRefs.Size());
			foreach (IRef @ref_each in allRefs) {
				IRef @ref = @ref_each;
				@ref = Peel(@ref);
				AnyObjectId target = @ref.PeeledObjectId;
				if (target == null) {
					target = @ref.ObjectId;
				}
				// We assume most Sets here are singletons
				Set<IRef> oset = ret.Put(target, Collections.Singleton<IRef>(@ref));
				if (oset != null) {
					// that was not the case (rare)
					if (oset.Size() == 1) {
						// Was a read-only singleton, we must copy to a new Set
						oset = new HashSet<IRef>(oset);
					}
					ret.Put(target, oset);
					oset.Add(@ref);
				}
			}
			return ret;
		}
	}

	/// <summary>Get the index file location or <c>null</c> if repository isn't local.</summary>
	/// <value>
	/// the index file location or <c>null</c> if repository isn't
	///         local.
	/// </value>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual File IndexFile {
		get {
			if (IsBare) {
				throw new NoWorkTreeException();
			}
			return indexFile;
		}
	}

	/// <summary>Locate a reference to a commit and immediately parse its content.</summary>
	/// <param name="id">name of the commit object.</param>
	/// <returns>reference to the commit object. Never null.</returns>
	/// <exception cref="MissingObjectException">the supplied commit does not exist.</exception>
	/// <exception cref="IncorrectObjectTypeException">the supplied id is not a commit or an annotated tag.</exception>
	/// <exception cref="System.IO.IOException">a pack file or loose object could not be read.</exception>
	/// <remarks>
	/// This method only returns successfully if the commit object exists,
	/// is verified to be a commit, and was parsed without error.
	/// </remarks>
	public virtual RevCommit ParseCommit(AnyObjectId id) {
		if (id is RevCommit && ((RevCommit)id).RawBuffer != null) {
			return (RevCommit)id;
		}
		using (RevWalk walk = new RevWalk(this))
		{
			return walk.ParseCommit(id);
		}
	}

	/// <summary>Create a new in-core index representation and read an index from disk.</summary>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	/// <exception cref="System.IO.IOException">the index file is present but could not be read.</exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be read before it is returned to the caller. Read
	/// failures are reported as exceptions and therefore prevent the method from
	/// returning a partially populated index.
	/// </remarks>
	public virtual DirCache ReadDirCache() {
		return DirCache.Read(this);
	}

	/// <summary>Create a new in-core index representation, lock it, and read from disk.</summary>
	/// <returns>
	/// a cache representing the contents of the specified index file (if
	///         it exists) or an empty cache if the file does not exist.
	/// </returns>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	/// <exception cref="System.IO.IOException">
	/// the index file is present but could not be read, or the lock
	///             could not be obtained.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the index file is using a format or extension that this
	///             library does not support.
	/// </exception>
	/// <remarks>
	/// The new index will be locked and then read before it is returned to the
	/// caller. Read failures are reported as exceptions and therefore prevent
	/// the method from returning a partially populated index.
	/// </remarks>
	public virtual DirCache LockDirCache() {
		// we want DirCache to inform us so that we can inform registered
		// listeners about index changes
		IIndexChangedListener l = new IndexChangedListenerLambda((@event) => {
			NotifyIndexChanged(true);
		});
		return DirCache.Lock(this, l);
	}

	/// <summary>Get the repository state</summary>
	/// <value>the repository state</value>
	public virtual global::NGit.RepositoryState RepositoryState {
		get {
			if (IsBare || Directory == null) {
				return global::NGit.RepositoryState.Bare;
			}
			// Pre Git-1.6 logic
			if ((new File(WorkTree, ".dotest")).Exists()) {
				return global::NGit.RepositoryState.Rebasing;
			}
			if ((new File(Directory, ".dotest-merge")).Exists()) {
				return global::NGit.RepositoryState.RebasingInteractive;
			}
			// From 1.6 onwards
			if ((new File(Directory, "rebase-apply/rebasing")).Exists()) {
				return global::NGit.RepositoryState.RebasingRebasing;
			}
			if ((new File(Directory, "rebase-apply/applying")).Exists()) {
				return global::NGit.RepositoryState.Apply;
			}
			if ((new File(Directory, "rebase-apply")).Exists()) {
				return global::NGit.RepositoryState.Rebasing;
			}
			if ((new File(Directory, "rebase-merge/interactive")).Exists()) {
				return global::NGit.RepositoryState.RebasingInteractive;
			}
			if ((new File(Directory, "rebase-merge")).Exists()) {
				return global::NGit.RepositoryState.RebasingMerge;
			}
			// Both versions
			if ((new File(Directory, Constants.MergeHead)).Exists()) {
				// we are merging - now check whether we have unmerged paths
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths -> return the MERGING_RESOLVED state
						return global::NGit.RepositoryState.MergingResolved;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.Merging;
			}
			if ((new File(Directory, "BISECT_LOG")).Exists()) {
				return global::NGit.RepositoryState.Bisecting;
			}
			if ((new File(Directory, Constants.CherryPickHead)).Exists()) {
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths
						return global::NGit.RepositoryState.CherryPickingResolved;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.CherryPicking;
			}
			if ((new File(Directory, Constants.RevertHead)).Exists()) {
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths
						return global::NGit.RepositoryState.RevertingResolved;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.Reverting;
			}
			return global::NGit.RepositoryState.Safe;
		}
	}

	/// <summary>
	/// Check validity of a ref name. It must not contain character that has
	/// a special meaning in a Git object reference expression. Some other
	/// dangerous characters are also excluded.
	///
	/// For portability reasons '\' is excluded
	/// </summary>
	/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-check-ref-format.html"/>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>true if refName is a valid ref name</returns>
	public static bool IsValidRefName(string refName) {
		int len = refName.Length;
		if (len == 0) {
			return false;
		}
		if (refName.EndsWithOrdinal(Constants.LockSuffix)) {
			return false;
		}
		// Refs may be stored as loose files so invalid paths
		// on the local system must also be invalid refs.
		try {
			SystemReader.GetInstance().CheckPath(refName);
		}
		catch (CorruptObjectException e) {
			return false;
		}
		int components = 1;
		char p = '\u0000';
		for (int i = 0; i < len; i++) {
			char c = refName[i];
			if (c <= ' ') {
				return false;
			}
			switch (c) {
			case '.':
				switch (p) {
				case '\u0000':
				case '/':
				case '.':
					return false;
				}
				if (i == len - 1) {
					return false;
				}
				break;
			case '/':
				if (i == 0 || i == len - 1) {
					return false;
				}
				if (p == '/') {
					return false;
				}
				components++;
				break;
			case '{':
				if (p == '@') {
					return false;
				}
				break;
			case '~':
			case '^':
			case ':':
			case '?':
			case '[':
			case '*':
			case '\\':
			case '\u007f':
				return false;
			}
			p = c;
		}
		return components > 1;
	}

	/// <summary>
	/// Normalizes the passed branch name into a possible valid branch name. The
	/// validity of the returned name should be checked by a subsequent call to
	/// <see cref="Repository.IsValidRefName"/>.
	/// </summary>
	/// <param name="name">to normalize</param>
	/// <returns>
	/// The normalized name or an empty String if it is <c>null</c> or
	///         empty.
	/// </returns>
	/// <seealso cref="Repository.IsValidRefName"/>
	/// <remarks>
	/// <para>
	/// Future implementations of this method could be more restrictive or more
	/// lenient about the validity of specific characters in the returned name.
	/// </para><para>
	/// The current implementation returns the trimmed input string if this is
	/// already a valid branch name. Otherwise it returns a trimmed string with
	/// special characters not allowed by <see cref="Repository.IsValidRefName"/>
	/// replaced by hyphens ('-') and blanks replaced by underscores ('_').
	/// Leading and trailing slashes, dots, hyphens, and underscores are removed.</para>
	/// </remarks>
	public static string NormalizeBranchName(string name) {
		if (name == null || name.IsEmpty()) {
			return "";
			//$NON-NLS-1$
		}
		string result = name.TrimAscii();
		string fullName = result.StartsWithOrdinal(Constants.RHeads) ? result : Constants.RHeads + result;
		if (IsValidRefName(fullName)) {
			return result;
		}
		// All Unicode blanks to underscore
		result = result.ReplaceAll("(?:\\h|\\v)+", "_");
		//$NON-NLS-1$ //$NON-NLS-2$
		StringBuilder b = new StringBuilder();
		char p = '/';
		for (int i = 0, len = result.Length; i < len; i++) {
			char c = result[i];
			if (c < ' ' || c == 127) {
				continue;
			}
			// Substitute a dash for problematic characters
			switch (c) {
			case '\\':
			case '^':
			case '~':
			case ':':
			case '?':
			case '*':
			case '[':
			case '@':
			case '<':
			case '>':
			case '|':
			case '"':
				c = '-';
				break;
			default:
				break;
			}
			// Collapse multiple slashes, dashes, dots, underscores, and omit
			// dashes, dots, and underscores following a slash.
			switch (c) {
			case '/':
				if (p == '/') {
					continue;
				}
				p = '/';
				break;
			case '.':
			case '_':
			case '-':
				if (p == '/' || p == '-') {
					continue;
				}
				p = '-';
				break;
			default:
				p = c;
				break;
			}
			b.Append(c);
		}
		// Strip trailing special characters, and avoid the .lock extension
		result = b.ToString().ReplaceFirst("[/_.-]+$", "").ReplaceAll("\\.lock($|/)", "_lock$1");
		//$NON-NLS-1$ //$NON-NLS-2$
		return ForbiddenBranchNameComponents.Matcher(Strings.Chars(result)).ReplaceAll("$1+$2$3");
		//$NON-NLS-1$
	}

	/// <summary>Strip work dir and return normalized repository path.</summary>
	/// <param name="workDir">Work dir</param>
	/// <param name="file">File whose path shall be stripped of its workdir</param>
	/// <returns>
	/// normalized repository relative path or the empty string if the
	///         file is not relative to the work directory.
	/// </returns>
	public static string StripWorkDir(File workDir, File file) {
		string filePath = file.GetPath();
		string workDirPath = workDir.GetPath();
		if (filePath.Length <= workDirPath.Length || filePath[workDirPath.Length] != File.separatorChar || !filePath.StartsWithOrdinal(workDirPath)) {
			File absWd = workDir.IsAbsolute() ? workDir : workDir.GetAbsoluteFile();
			File absFile = file.IsAbsolute() ? file : file.GetAbsoluteFile();
			if (absWd.Equals(workDir) && absFile.Equals(file)) {
				return "";
				//$NON-NLS-1$
			}
			return StripWorkDir(absWd, absFile);
		}
		string relName = filePath.Substring(workDirPath.Length + 1);
		if (File.separatorChar != '/') {
			relName = relName.Replace(File.separatorChar, '/');
		}
		return relName;
	}

	/// <summary>Whether this repository is bare</summary>
	/// <value>true if this is bare, which implies it has no working directory.</value>
	public virtual bool IsBare => workTree == null;

	/// <summary>
	/// Get the root directory of the working tree, where files are checked out
	/// for viewing and editing.
	/// </summary>
	/// <value>
	/// the root directory of the working tree, where files are checked
	///         out for viewing and editing.
	/// </value>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual File WorkTree {
		get {
			if (IsBare) {
				throw new NoWorkTreeException();
			}
			return workTree;
		}
	}

	/// <summary>Returns per-operation checkout write limits for this repository.</summary>
	/// <value>
	/// configured <see cref="global::NGit.Dircache.CheckoutLimits"/>; defaults to
	///         <see cref="global::NGit.Dircache.CheckoutLimits.Unlimited"/>
	/// </value>
	public virtual global::NGit.Dircache.CheckoutLimits CheckoutLimits => global::NGit.Dircache.CheckoutLimits.Unlimited;

	/// <summary>Tells whether the work tree is on a case-insensitive file system.</summary>
	/// <value>
	/// <c>true</c> if the work tree is case-insensitive; <c>false</c>
	///         otherwise
	/// </value>
	/// <exception cref="NoWorkTreeException">if the repository is bare</exception>
	public virtual bool IsWorkTreeCaseInsensitive {
		get {
			bool? flag = caseInsensitiveWorktree.Get();
			if (flag == null) {
				File directory = WorkTree;
				// See if we can find ".git" also as ".GIT".
				File dotGit = new File(directory, Constants.DotGit);
				if (Files.Exists(dotGit.ToPath(), LinkOption.NOFOLLOW_LINKS)) {
					dotGit = new File(directory, Constants.DotGit.ToUpperCase(Locale.ROOT));
					flag = Boolean.ValueOf(Files.Exists(dotGit.ToPath(), LinkOption.NOFOLLOW_LINKS));
				}
				else {
					// Fall back to a mostly sane default. On Mac, HFS+ and APFS
					// partitions are case-insensitive by default but can be
					// configured to be case-sensitive.
					SystemReader system = SystemReader.GetInstance();
					flag = Boolean.ValueOf(system.IsWindows || system.IsMacOS);
				}
				if (!caseInsensitiveWorktree.CompareAndSet(null, flag)) {
					flag = caseInsensitiveWorktree.Get();
				}
			}
			return flag.BooleanValue();
		}
	}

	/// <summary>
	/// Force a scan for changed refs. Fires an IndexChangedEvent(false) if
	/// changes are detected.
	/// </summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public abstract void ScanForRepoChanges();

	/// <summary>Notify that the index changed by firing an IndexChangedEvent.</summary>
	/// <param name="internal">
	/// <c>true</c> if the index was changed by the same
	///                     JGit process
	/// </param>
	public abstract void NotifyIndexChanged(bool @internal);

	/// <summary>Get a shortened more user friendly ref name</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>a more user friendly ref name</returns>
	public static string ShortenRefName(string refName) {
		if (refName.StartsWithOrdinal(Constants.RHeads)) {
			return refName.Substring(Constants.RHeads.Length);
		}
		if (refName.StartsWithOrdinal(Constants.RTags)) {
			return refName.Substring(Constants.RTags.Length);
		}
		if (refName.StartsWithOrdinal(Constants.RRemotes)) {
			return refName.Substring(Constants.RRemotes.Length);
		}
		return refName;
	}

	/// <summary>Get a shortened more user friendly remote tracking branch name</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// the remote branch name part of <c>refName</c>, i.e. without
	///         the <c>refs/remotes/&lt;remote&gt;</c> prefix, if
	///         <c>refName</c> represents a remote tracking branch;
	///         otherwise <c>null</c>.
	/// </returns>
	public virtual string ShortenRemoteBranchName(string refName) {
		foreach (string remote in GetRemoteNames()) {
			string remotePrefix = Constants.RRemotes + remote + "/";
			//$NON-NLS-1$
			if (refName.StartsWithOrdinal(remotePrefix)) {
				return refName.Substring(remotePrefix.Length);
			}
		}
		return null;
	}

	/// <summary>Get remote name</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// the remote name part of <c>refName</c>, i.e. without the
	///         <c>refs/remotes/&lt;remote&gt;</c> prefix, if
	///         <c>refName</c> represents a remote tracking branch;
	///         otherwise <c>null</c>.
	/// </returns>
	public virtual string GetRemoteName(string refName) {
		foreach (string remote in GetRemoteNames()) {
			string remotePrefix = Constants.RRemotes + remote + "/";
			//$NON-NLS-1$
			if (refName.StartsWithOrdinal(remotePrefix)) {
				return remote;
			}
		}
		return null;
	}

	/// <summary>Read the <c>GIT_DIR/description</c> file for gitweb.</summary>
	/// <value>description text; null if no description has been configured.</value>
	/// <exception cref="System.IO.IOException">description cannot be accessed.</exception>
	public virtual string GitwebDescription {
		get {
			return null;
		}
		set {
			throw new System.IO.IOException(JGitText.Get().unsupportedRepositoryDescription);
		}
	}

	/// <summary>Get the reflog reader</summary>
	/// <param name="refName">a <c>java.lang.String</c> object.</param>
	/// <returns>
	/// a <see cref="IReflogReader"/> for the supplied
	///         refname, or <c>null</c> if the named ref does not exist.
	/// </returns>
	/// <exception cref="System.IO.IOException">the ref could not be accessed.</exception>
	/// <remarks>Deprecated. use <c>#getRefDatabase().getReflogReader(String)</c> instead</remarks>
	public virtual IReflogReader GetReflogReader(string refName) {
		return RefDatabase.GetReflogReader(refName);
	}

	/// <summary>
	/// Get the reflog reader. Subclasses should override this method and provide
	/// a more efficient implementation.
	/// </summary>
	/// <param name="ref">a Ref</param>
	/// <returns>a <see cref="IReflogReader"/> for the supplied ref.</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>Deprecated. use <c>#getRefDatabase().getReflogReader(Ref)</c> instead</remarks>
	public virtual IReflogReader GetReflogReader(IRef @ref) {
		return RefDatabase.GetReflogReader(@ref);
	}

	/// <summary>
	/// Return the information stored in the file $GIT_DIR/MERGE_MSG. In this
	/// file operations triggering a merge will store a template for the commit
	/// message of the merge commit.
	/// </summary>
	/// <returns>
	/// a String containing the content of the MERGE_MSG file or
	///         <c>null</c> if this file doesn't exist
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual string ReadMergeCommitMsg() {
		return ReadCommitMsgFile(Constants.MergeMsg);
	}

	/// <summary>
	/// Write new content to the file $GIT_DIR/MERGE_MSG. In this file operations
	/// triggering a merge will store a template for the commit message of the
	/// merge commit. If <c>null</c> is specified as message the file will
	/// be deleted.
	/// </summary>
	/// <param name="msg">
	/// the message which should be written or <c>null</c> to
	///            delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteMergeCommitMsg(string msg) {
		File mergeMsgFile = new File(gitDir, Constants.MergeMsg);
		WriteCommitMsg(mergeMsgFile, msg);
	}

	/// <summary>
	/// Return the information stored in the file $GIT_DIR/COMMIT_EDITMSG. In
	/// this file hooks triggered by an operation may read or modify the current
	/// commit message.
	/// </summary>
	/// <returns>
	/// a String containing the content of the COMMIT_EDITMSG file or
	///         <c>null</c> if this file doesn't exist
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual string ReadCommitEditMsg() {
		return ReadCommitMsgFile(Constants.CommitEditmsg);
	}

	/// <summary>
	/// Write new content to the file $GIT_DIR/COMMIT_EDITMSG. In this file hooks
	/// triggered by an operation may read or modify the current commit message.
	/// If <c>null</c> is specified as message the file will be deleted.
	/// </summary>
	/// <param name="msg">
	/// the message which should be written or <c>null</c> to delete
	///            the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteCommitEditMsg(string msg) {
		File commiEditMsgFile = new File(gitDir, Constants.CommitEditmsg);
		WriteCommitMsg(commiEditMsgFile, msg);
	}

	/// <summary>
	/// Return the information stored in the file $GIT_DIR/MERGE_HEAD. In this
	/// file operations triggering a merge will store the IDs of all heads which
	/// should be merged together with HEAD.
	/// </summary>
	/// <returns>
	/// a list of commits which IDs are listed in the MERGE_HEAD file or
	///         <c>null</c> if this file doesn't exist. Also if the file exists
	///         but is empty <c>null</c> will be returned
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual List<ObjectId> ReadMergeHeads() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.MergeHead);
		if (raw == null) {
			return null;
		}
		List<ObjectId> heads = new ArrayList<ObjectId>();
		for (int p = 0; p < raw.Length; ) {
			heads.Add(ObjectId.FromString(raw, p));
			p = RawParseUtils.NextLF(raw, p + Constants.ObjectIdStringLength);
		}
		return heads;
	}

	/// <summary>
	/// Write new merge-heads into $GIT_DIR/MERGE_HEAD. In this file operations
	/// triggering a merge will store the IDs of all heads which should be merged
	/// together with HEAD. If <c>null</c> is specified as list of commits
	/// the file will be deleted
	/// </summary>
	/// <param name="heads">
	/// a list of commits which IDs should be written to
	///            $GIT_DIR/MERGE_HEAD or <c>null</c> to delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteMergeHeads<T0_>(List<T0_> heads) where T0_ : ObjectId {
		WriteHeadsFile(heads, Constants.MergeHead);
	}

	/// <summary>Return the information stored in the file $GIT_DIR/CHERRY_PICK_HEAD.</summary>
	/// <returns>
	/// object id from CHERRY_PICK_HEAD file or <c>null</c> if this file
	///         doesn't exist. Also if the file exists but is empty <c>null</c>
	///         will be returned
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual ObjectId ReadCherryPickHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.CherryPickHead);
		if (raw == null) {
			return null;
		}
		return ObjectId.FromString(raw, 0);
	}

	/// <summary>Return the information stored in the file $GIT_DIR/REVERT_HEAD.</summary>
	/// <returns>
	/// object id from REVERT_HEAD file or <c>null</c> if this file
	///         doesn't exist. Also if the file exists but is empty <c>null</c>
	///         will be returned
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual ObjectId ReadRevertHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.RevertHead);
		if (raw == null) {
			return null;
		}
		return ObjectId.FromString(raw, 0);
	}

	/// <summary>
	/// Write cherry pick commit into $GIT_DIR/CHERRY_PICK_HEAD. This is used in
	/// case of conflicts to store the cherry which was tried to be picked.
	/// </summary>
	/// <param name="head">
	/// an object id of the cherry commit or <c>null</c> to
	///            delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteCherryPickHead(ObjectId head) {
		List<ObjectId> heads = (head != null) ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.CherryPickHead);
	}

	/// <summary>
	/// Write revert commit into $GIT_DIR/REVERT_HEAD. This is used in case of
	/// conflicts to store the revert which was tried to be picked.
	/// </summary>
	/// <param name="head">
	/// an object id of the revert commit or <c>null</c> to
	///            delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteRevertHead(ObjectId head) {
		List<ObjectId> heads = (head != null) ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.RevertHead);
	}

	/// <summary>Write original HEAD commit into $GIT_DIR/ORIG_HEAD.</summary>
	/// <param name="head">
	/// an object id of the original HEAD commit or <c>null</c>
	///            to delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteOrigHead(ObjectId head) {
		List<ObjectId> heads = head != null ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.OrigHead);
	}

	/// <summary>Return the information stored in the file $GIT_DIR/ORIG_HEAD.</summary>
	/// <returns>
	/// object id from ORIG_HEAD file or <c>null</c> if this file
	///         doesn't exist. Also if the file exists but is empty <c>null</c>
	///         will be returned
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual ObjectId ReadOrigHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.OrigHead);
		return raw != null ? ObjectId.FromString(raw, 0) : null;
	}

	/// <summary>
	/// Return the information stored in the file $GIT_DIR/SQUASH_MSG. In this
	/// file operations triggering a squashed merge will store a template for the
	/// commit message of the squash commit.
	/// </summary>
	/// <returns>
	/// a String containing the content of the SQUASH_MSG file or
	///         <c>null</c> if this file doesn't exist
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <exception cref="NoWorkTreeException">
	/// if this is bare, which implies it has no working directory.
	///             See <see cref="Repository.IsBare"/>.
	/// </exception>
	public virtual string ReadSquashCommitMsg() {
		return ReadCommitMsgFile(Constants.SquashMsg);
	}

	/// <summary>
	/// Write new content to the file $GIT_DIR/SQUASH_MSG. In this file
	/// operations triggering a squashed merge will store a template for the
	/// commit message of the squash commit. If <c>null</c> is specified as
	/// message the file will be deleted.
	/// </summary>
	/// <param name="msg">
	/// the message which should be written or <c>null</c> to
	///            delete the file
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteSquashCommitMsg(string msg) {
		File squashMsgFile = new File(gitDir, Constants.SquashMsg);
		WriteCommitMsg(squashMsgFile, msg);
	}

	private string ReadCommitMsgFile(string msgFilename) {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		File mergeMsgFile = new File(Directory, msgFilename);
		try {
			return RawParseUtils.Decode(IO.ReadFully(mergeMsgFile));
		}
		catch (System.IO.FileNotFoundException e) {
			if (mergeMsgFile.Exists()) {
				throw e;
			}
			// the file has disappeared in the meantime ignore it
			return null;
		}
	}

	private void WriteCommitMsg(File msgFile, string msg) {
		if (msg != null) {
			using (FileOutputStream fos = new FileOutputStream(msgFile))
			{
				fos.Write(msg.GetBytes(StandardCharsets.UTF_8));
			}
		}
		else {
			FileUtils.Delete(msgFile, FileUtils.SkipMissing);
		}
	}

	/// <summary>Read a file from the git directory.</summary>
	/// <param name="filename">the file to read</param>
	/// <returns>
	/// the raw contents or <c>null</c> if the file doesn't exist or is
	///         empty
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private byte[] ReadGitDirectoryFile(string filename) {
		File file = new File(Directory, filename);
		try {
			byte[] raw = IO.ReadFully(file);
			return raw.Length > 0 ? raw : null;
		}
		catch (System.IO.FileNotFoundException notFound) {
			if (file.Exists()) {
				throw notFound;
			}
			return null;
		}
	}

	/// <summary>Write the given heads to a file in the git directory.</summary>
	/// <param name="heads">
	/// a list of object ids to write or null if the file should be
	///            deleted.
	/// </param>
	/// <param name="filename">name of the file to write heads to</param>
	/// <exception cref="System.IO.FileNotFoundException">if the heads file couldn't be found</exception>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private void WriteHeadsFile<T0_>(List<T0_> heads, string filename) where T0_ : ObjectId {
		File headsFile = new File(Directory, filename);
		if (heads != null) {
			using (OutputStream bos = new BufferedOutputStream(new FileOutputStream(headsFile)))
			{
				foreach (ObjectId id in heads) {
					id.CopyTo(bos);
					bos.Write('\n');
				}
			}
		}
		else {
			FileUtils.Delete(headsFile, FileUtils.SkipMissing);
		}
	}

	/// <summary>
	/// Read a file formatted like the git-rebase-todo file. The "done" file is
	/// also formatted like the git-rebase-todo file. These files can be found in
	/// .git/rebase-merge/ or .git/rebase-append/ folders.
	/// </summary>
	/// <param name="path">
	/// path to the file relative to the repository's git-dir. E.g.
	///            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	/// </param>
	/// <param name="includeComments"><c>true</c> if also comments should be reported</param>
	/// <returns>the list of steps</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual List<RebaseTodoLine> ReadRebaseTodo(string path, bool includeComments) {
		return (new RebaseTodoFile(this)).ReadRebaseTodo(path, includeComments);
	}

	/// <summary>Write a file formatted like a git-rebase-todo file.</summary>
	/// <param name="path">
	/// path to the file relative to the repository's git-dir. E.g.
	///            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	/// </param>
	/// <param name="steps">the steps to be written</param>
	/// <param name="append">whether to append to an existing file or to write a new file</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void WriteRebaseTodoFile(string path, List<RebaseTodoLine> steps, bool append) {
		(new RebaseTodoFile(this)).WriteRebaseTodoFile(path, steps, append);
	}

	/// <summary>Get the names of all known remotes</summary>
	/// <returns>the names of all known remotes</returns>
	public virtual Set<string> GetRemoteNames() {
		return GetConfig().GetSubsections(ConfigConstants.ConfigRemoteSection);
	}

	/// <summary>
	/// Check whether any housekeeping is required; if yes, run garbage
	/// collection; if not, exit without performing any work. Some JGit commands
	/// run autoGC after performing operations that could create many loose
	/// objects.
	/// </summary>
	/// <param name="monitor">to report progress</param>
	/// <remarks>
	/// Currently this option is supported for repositories of type
	/// <c>FileRepository</c> only. See
	/// <see cref="GC.SetAuto"/> for
	/// configuration details.
	/// </remarks>
	public virtual void AutoGC(IProgressMonitor monitor) {
		// default does nothing
	}
}
