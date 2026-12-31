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
using AttributesNodeProvider = NGit.Attributes.AttributesNodeProvider;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCache = NGit.Dircache.DirCache;
using FileUtils = NGit.Util.FileUtils;
using IO = NGit.Util.IO;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using IndexChangedListener = NGit.Events.IndexChangedListener;
using IndexChangedListenerLambda = NGit.Events.IndexChangedListenerLambda;
using JGitText = NGit.Internal.JGitText;
using NoWorkTreeException = NGit.Errors.NoWorkTreeException;
using RawParseUtils = NGit.Util.RawParseUtils;
using RefSpec = NGit.Transport.RefSpec;
using RemoteConfig = NGit.Transport.RemoteConfig;
using RepositoryListener = NGit.Events.RepositoryListener;
using RevBlob = NGit.Revwalk.RevBlob;
using RevCommit = NGit.Revwalk.RevCommit;
using RevObject = NGit.Revwalk.RevObject;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using RevisionSyntaxException = NGit.Errors.RevisionSyntaxException;
using SystemReader = NGit.Util.SystemReader;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Represents a Git repository.
 * <p>
 * A repository holds all objects and refs used for managing source code (could
 * be any type of file, but source code is what SCM's are typically used for).
 * <p>
 * The thread-safety of a {@link org.eclipse.jgit.lib.Repository} very much
 * depends on the concrete implementation. Applications working with a generic
 * {@code Repository} type must not assume the instance is thread-safe.
 * <ul>
 * <li>{@code FileRepository} is thread-safe.
 * <li>{@code DfsRepository} thread-safety is determined by its subclass.
 * </ul>
 */
public abstract class Repository : AutoCloseable {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(Repository));

	private static readonly global::NGit.Events.ListenerList globalListeners = new global::NGit.Events.ListenerList();

	/*
	 * Branch names containing slashes should not have a name component that is
	 * one of the reserved device names on Windows.
	 *
	 * @see #normalizeBranchName(String)
	 */
	private static readonly Pattern FORBIDDEN_BRANCH_NAME_COMPONENTS = Pattern.Compile("(^|/)(aux|com[1-9]|con|lpt[1-9]|nul|prn)(\\.[^/]*)?", Pattern.CASE_INSENSITIVE);

	/*
	 * Get the global listener list observing all events in this JVM.
	 *
	 * @return the global listener list observing all events in this JVM.
	 */
	public static global::NGit.Events.ListenerList GetGlobalListenerList() {
		return globalListeners;
	}

	/* Use counter */
	internal readonly AtomicInteger useCnt = new AtomicInteger(1);

	internal readonly AtomicLong closedAt = new AtomicLong();

	/* $GIT_DIR: metadata directory holding the repository's critical files. */
	private readonly File gitDir;

	/* $GIT_COMMON_DIR: metadata directory holding the common repository's critical files.  */
	private readonly File gitCommonDir;

	/* File abstraction used to resolve paths. */
	private readonly global::NGit.Util.FS fs;

	private readonly global::NGit.Events.ListenerList myListeners = new global::NGit.Events.ListenerList();

	/* If not bare, the top level directory of the working files. */
	private readonly File workTree;

	/* If not bare, the index file caching the working file states. */
	private readonly File indexFile;

	private readonly string initialBranch;

	private readonly AtomicReference<bool?> caseInsensitiveWorktree = new AtomicReference<bool?>();

	/*
	 * Initialize a new repository instance.
	 *
	 * @param options
	 *            options to configure the repository.
	 */
	protected internal Repository(BaseRepositoryBuilder options) {
		gitDir = options.GitDir;
		gitCommonDir = options.GitCommonDir;
		fs = options.FS;
		workTree = options.WorkTree;
		indexFile = options.IndexFile;
		initialBranch = options.InitialBranch;
	}

	/*
	 * Get listeners observing only events on this repository.
	 *
	 * @return listeners observing only events on this repository.
	 */
	public virtual global::NGit.Events.ListenerList ListenerList => myListeners;

	/*
	 * Fire an event to all registered listeners.
	 * <p>
	 * The source repository of the event is automatically set to this
	 * repository, before the event is delivered to any listeners.
	 *
	 * @param event
	 *            the event to deliver.
	 */
	public virtual void FireEvent<T>(global::NGit.Events.RepositoryEvent<T> @event) where T : RepositoryListener {
		@event.Repository = this;
		myListeners.Dispatch<T>(@event);
		globalListeners.Dispatch<T>(@event);
	}

	/*
	 * Create a new Git repository.
	 * <p>
	 * Repository with working tree is created using this method. This method is
	 * the same as {@code create(false)}.
	 *
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @see #create(boolean)
	 */
	public virtual void Create() {
		Create(false);
	}

	/*
	 * Create a new Git repository initializing the necessary files and
	 * directories.
	 *
	 * @param bare
	 *            if true, a bare repository (a repository without a working
	 *            directory) is created.
	 * @throws java.io.IOException
	 *             in case of IO problem
	 */
	public abstract void Create(bool bare);

	/*
	 * Get local metadata directory
	 *
	 * @return local metadata directory; {@code null} if repository isn't local.
	 */
	/*
	 * TODO This method should be annotated as Nullable, because in some
	 * specific configurations metadata is not located in the local file system
	 * (for example in memory databases). In "usual" repositories this
	 * annotation would only cause compiler errors at places where the actual
	 * directory can never be null.
	 */
	public virtual File Directory => gitDir;

	/*
	 * Get repository identifier.
	 *
	 * @return repository identifier. The returned identifier has to be unique
	 *         within a given Git server.
	 * @since 5.4
	 */
	public abstract string Identifier { get; }

	/*
	 * Get common dir.
	 *
	 * @return $GIT_COMMON_DIR: local common metadata directory;
	 * @since 7.0
	 */
	public virtual File CommonDirectory => gitCommonDir;

	/*
	 * Get the object database which stores this repository's data.
	 *
	 * @return the object database which stores this repository's data.
	 */
	public abstract global::NGit.ObjectDatabase ObjectDatabase { get; }

	/*
	 * Create a new inserter to create objects in {@link #getObjectDatabase()}.
	 *
	 * @return a new inserter to create objects in {@link #getObjectDatabase()}.
	 */
	public virtual ObjectInserter NewObjectInserter() {
		return ObjectDatabase.NewInserter();
	}

	/*
	 * Create a new reader to read objects from {@link #getObjectDatabase()}.
	 *
	 * @return a new reader to read objects from {@link #getObjectDatabase()}.
	 */
	public virtual ObjectReader NewObjectReader() {
		return ObjectDatabase.NewReader();
	}

	/*
	 * Get the reference database which stores the reference namespace.
	 *
	 * @return the reference database which stores the reference namespace.
	 */
	public abstract global::NGit.RefDatabase RefDatabase { get; }

	/*
	 * Get the configuration of this repository.
	 *
	 * @return the configuration of this repository.
	 */
	public abstract StoredConfig GetConfig();

	/*
	 * Create a new {@link org.eclipse.jgit.attributes.AttributesNodeProvider}.
	 *
	 * @return a new {@link org.eclipse.jgit.attributes.AttributesNodeProvider}.
	 *         This {@link org.eclipse.jgit.attributes.AttributesNodeProvider}
	 *         is lazy loaded only once. It means that it will not be updated
	 *         after loading. Prefer creating new instance for each use.
	 * @since 4.2
	 */
	public abstract AttributesNodeProvider CreateAttributesNodeProvider();

	/*
	 * Get the used file system abstraction.
	 *
	 * @return the used file system abstraction, or {@code null} if
	 *         repository isn't local.
	 */
	/*
	 * TODO This method should be annotated as Nullable, because in some
	 * specific configurations metadata is not located in the local file system
	 * (for example in memory databases). In "usual" repositories this
	 * annotation would only cause compiler errors at places where the actual
	 * directory can never be null.
	 */
	public virtual global::NGit.Util.FS FS => fs;

	/*
	 * Open an object from this repository.
	 * <p>
	 * This is a one-shot call interface which may be faster than allocating a
	 * {@link #newObjectReader()} to perform the lookup.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @return a {@link org.eclipse.jgit.lib.ObjectLoader} for accessing the
	 *         object.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual ObjectLoader Open(AnyObjectId objectId) {
		return ObjectDatabase.Open(objectId);
	}

	/*
	 * Open an object from this repository.
	 * <p>
	 * This is a one-shot call interface which may be faster than allocating a
	 * {@link #newObjectReader()} to perform the lookup.
	 *
	 * @param objectId
	 *            identity of the object to open.
	 * @param typeHint
	 *            hint about the type of object being requested, e.g.
	 *            {@link org.eclipse.jgit.lib.Constants#OBJ_BLOB};
	 *            {@link org.eclipse.jgit.lib.ObjectReader#OBJ_ANY} if the
	 *            object type is not known, or does not matter to the caller.
	 * @return a {@link org.eclipse.jgit.lib.ObjectLoader} for accessing the
	 *         object.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the object does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             typeHint was not OBJ_ANY, and the object's actual type does
	 *             not match typeHint.
	 * @throws java.io.IOException
	 *             the object store cannot be accessed.
	 */
	public virtual ObjectLoader Open(AnyObjectId objectId, int typeHint) {
		return ObjectDatabase.Open(objectId, typeHint);
	}

	/*
	 * Create a command to update, create or delete a ref in this repository.
	 *
	 * @param ref
	 *            name of the ref the caller wants to modify.
	 * @return an update command. The caller must finish populating this command
	 *         and then invoke one of the update methods to actually make a
	 *         change.
	 * @throws java.io.IOException
	 *             a symbolic ref was passed in and could not be resolved back
	 *             to the base ref, as the symbolic ref could not be read.
	 */
	public virtual RefUpdate UpdateRef(string @ref) {
		return UpdateRef(@ref, false);
	}

	/*
	 * Create a command to update, create or delete a ref in this repository.
	 *
	 * @param ref
	 *            name of the ref the caller wants to modify.
	 * @param detach
	 *            true to create a detached head
	 * @return an update command. The caller must finish populating this command
	 *         and then invoke one of the update methods to actually make a
	 *         change.
	 * @throws java.io.IOException
	 *             a symbolic ref was passed in and could not be resolved back
	 *             to the base ref, as the symbolic ref could not be read.
	 */
	public virtual RefUpdate UpdateRef(string @ref, bool detach) {
		return RefDatabase.NewUpdate(@ref, detach);
	}

	/*
	 * Create a command to rename a ref in this repository
	 *
	 * @param fromRef
	 *            name of ref to rename from
	 * @param toRef
	 *            name of ref to rename to
	 * @return an update command that knows how to rename a branch to another.
	 * @throws java.io.IOException
	 *             the rename could not be performed.
	 */
	public virtual RefRename RenameRef(string fromRef, string toRef) {
		return RefDatabase.NewRename(fromRef, toRef);
	}

	/*
	 * Parse a git revision string and return an object id.
	 *
	 * Combinations of these operators are supported:
	 * <ul>
	 * <li><b>HEAD</b>, <b>MERGE_HEAD</b>, <b>FETCH_HEAD</b></li>
	 * <li><b>SHA-1</b>: a complete or abbreviated SHA-1</li>
	 * <li><b>refs/...</b>: a complete reference name</li>
	 * <li><b>short-name</b>: a short reference name under {@code refs/heads},
	 * {@code refs/tags}, or {@code refs/remotes} namespace</li>
	 * <li><b>tag-NN-gABBREV</b>: output from describe, parsed by treating
	 * {@code ABBREV} as an abbreviated SHA-1.</li>
	 * <li><i>id</i><b>^</b>: first parent of commit <i>id</i>, this is the same
	 * as {@code id^1}</li>
	 * <li><i>id</i><b>^0</b>: ensure <i>id</i> is a commit</li>
	 * <li><i>id</i><b>^n</b>: n-th parent of commit <i>id</i></li>
	 * <li><i>id</i><b>~n</b>: n-th historical ancestor of <i>id</i>, by first
	 * parent. {@code id~3} is equivalent to {@code id^1^1^1} or {@code id^^^}.</li>
	 * <li><i>id</i><b>:path</b>: Lookup path under tree named by <i>id</i></li>
	 * <li><i>id</i><b>^{commit}</b>: ensure <i>id</i> is a commit</li>
	 * <li><i>id</i><b>^{tree}</b>: ensure <i>id</i> is a tree</li>
	 * <li><i>id</i><b>^{tag}</b>: ensure <i>id</i> is a tag</li>
	 * <li><i>id</i><b>^{blob}</b>: ensure <i>id</i> is a blob</li>
	 * </ul>
	 *
	 * <p>
	 * The following operators are specified by Git conventions, but are not
	 * supported by this method:
	 * <ul>
	 * <li><b>ref@{n}</b>: n-th version of ref as given by its reflog</li>
	 * <li><b>ref@{time}</b>: value of ref at the designated time</li>
	 * </ul>
	 *
	 * @param revstr
	 *            A git object references expression
	 * @return an ObjectId or {@code null} if revstr can't be resolved to any
	 *         ObjectId
	 * @throws org.eclipse.jgit.errors.AmbiguousObjectException
	 *             {@code revstr} contains an abbreviated ObjectId and this
	 *             repository contains more than one object which match to the
	 *             input abbreviation.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the id parsed does not meet the type required to finish
	 *             applying the operators in the expression.
	 * @throws org.eclipse.jgit.errors.RevisionSyntaxException
	 *             the expression is not supported by this implementation, or
	 *             does not meet the standard syntax.
	 * @throws java.io.IOException
	 *             on serious errors
	 */
	public virtual ObjectId Resolve(string revstr) {
		using (RevWalk rw = new RevWalk(this))
		{
			rw.RetainBody = false;
			object resolved = Resolve(rw, revstr);
			if (resolved is string) {
				Ref @ref = FindRef((string)resolved);
				return @ref != null ? @ref.Leaf.ObjectId : null;
			}
			return (ObjectId)resolved;
		}
	}

	/*
	 * Simplify an expression, but unlike {@link #resolve(String)} it will not
	 * resolve a branch passed or resulting from the expression, such as @{-}.
	 * Thus this method can be used to process an expression to a method that
	 * expects a branch or revision id.
	 *
	 * @param revstr
	 *            a {@link java.lang.String} object.
	 * @return object id or ref name from resolved expression or {@code null} if
	 *         given expression cannot be resolved
	 * @throws org.eclipse.jgit.errors.AmbiguousObjectException
	 *             if a shortened ObjectId was ambiguous
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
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
									throw new IncorrectObjectTypeException(rev, Constants.TYPE_BLOB);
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
							throw new IncorrectObjectTypeException(rev, Constants.TYPE_COMMIT);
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
						throw new IncorrectObjectTypeException(rev, Constants.TYPE_COMMIT);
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
					throw new IncorrectObjectTypeException(rev, Constants.TYPE_COMMIT);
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
							name = Constants.HEAD;
						}
						if (!IsValidRefName("x/" + name)) {
							throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidRefName, name), revstr);
						}
						Ref @ref = FindRef(name);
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
						string remoteBranchName = GetConfig().GetString(ConfigConstants.CONFIG_BRANCH_SECTION, ShortenRefName(@ref.Name), ConfigConstants.CONFIG_KEY_MERGE);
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
							name = Constants.HEAD;
						}
						if (!IsValidRefName("x/" + name)) {
							throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().invalidRefName, name), revstr);
						}
						Ref @ref = FindRef(name);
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
							name = Constants.HEAD;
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
			Ref r = RefDatabase.FindRef(revstr);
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
		ReflogReader reader = GetReflogReader(Constants.HEAD);
		if (reader == null) {
			return null;
		}
		List<ReflogEntry> reflogEntries = reader.GetReverseEntries();
		foreach (ReflogEntry entry in reflogEntries) {
			CheckoutEntry checkout = entry.ParseCheckout();
			if (checkout != null) {
				if (checkoutNo-- == 1) {
					return checkout.FromBranch;
				}
			}
		}
		return null;
	}

	private RevCommit ResolveReflog(RevWalk rw, Ref @ref, string time) {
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
		ReflogReader reader = GetReflogReader(@ref.Name);
		if (reader == null) {
			throw new RevisionSyntaxException(MessageFormat.Format(JGitText.Get().reflogEntryNotFound, Integer.ValueOf(number), @ref.Name));
		}
		ReflogEntry entry = reader.GetReverseEntry(number);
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

	/*
	 * Increment the use counter by one, requiring a matched {@link #close()}.
	 */
	public virtual void IncrementOpen() {
		useCnt.IncrementAndGet();
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Decrement the use count, and maybe close resources.
	 */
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
			if (LOG.IsDebugEnabled()) {
				LOG.Debug(message, new System.InvalidOperationException());
			}
			else {
				LOG.Warn(message);
			}
			if (RepositoryCache.IsCached(this)) {
				closedAt.Set(JavaSystem.CurrentTimeMillis());
			}
		}
	}

	/*
	 * Invoked when the use count drops to zero during {@link #close()}.
	 * <p>
	 * The default implementation closes the object and ref databases.
	 */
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

	/*
	 * Get the name of the reference that {@code HEAD} points to.
	 * <p>
	 * This is essentially the same as doing:
	 *
	 * <pre>
	 * return exactRef(Constants.HEAD).getTarget().getName()
	 * </pre>
	 *
	 * Except when HEAD is detached, in which case this method returns the
	 * current ObjectId in hexadecimal string format.
	 *
	 * @return name of current branch (for example {@code refs/heads/master}),
	 *         an ObjectId in hex format if the current branch is detached, or
	 *         {@code null} if the repository is corrupt and has no HEAD
	 *         reference.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string FullBranch {
		get {
			Ref head = ExactRef(Constants.HEAD);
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

	/*
	 * Get the short name of the current branch that {@code HEAD} points to.
	 * <p>
	 * This is essentially the same as {@link #getFullBranch()}, except the
	 * leading prefix {@code refs/heads/} is removed from the reference before
	 * it is returned to the caller.
	 *
	 * @return name of current branch (for example {@code master}), an ObjectId
	 *         in hex format if the current branch is detached, or {@code null}
	 *         if the repository is corrupt and has no HEAD reference.
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual string Branch {
		get {
			string name = FullBranch;
			if (name != null) {
				return ShortenRefName(name);
			}
			return null;
		}
	}

	/*
	 * Get the initial branch name of a new repository
	 *
	 * @return the initial branch name of a new repository
	 * @since 5.11
	 */
	protected internal virtual string InitialBranch => initialBranch;

	/*
	 * Objects known to exist but not expressed by {@link #getAllRefs()}.
	 * <p>
	 * When a repository borrows objects from another repository, it can
	 * advertise that it safely has that other repository's references, without
	 * exposing any other details about the other repository. This may help a
	 * client trying to push changes avoid pushing more than it needs to.
	 *
	 * @return unmodifiable collection of other known objects.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual Set<ObjectId> GetAdditionalHaves() {
		return Collections.EmptySet<ObjectId>();
	}

	/*
	 * Get a ref by name.
	 *
	 * @param name
	 *            the name of the ref to lookup. Must not be a short-hand form;
	 *            e.g., "master" is not automatically expanded to
	 *            "refs/heads/master".
	 * @return the Ref with the given name, or {@code null} if it does not exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.2
	 */
	public Ref ExactRef(string name) {
		return RefDatabase.ExactRef(name);
	}

	/*
	 * Search for a ref by (possibly abbreviated) name.
	 *
	 * @param name
	 *            the name of the ref to lookup. May be a short-hand form, e.g.
	 *            "master" which is automatically expanded to
	 *            "refs/heads/master" if "refs/heads/master" already exists.
	 * @return the Ref with the given name, or {@code null} if it does not exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.2
	 */
	public Ref FindRef(string name) {
		return RefDatabase.FindRef(name);
	}

	/*
	 * Get mutable map of all known refs, including symrefs like HEAD that may
	 * not point to any object yet.
	 *
	 * @return mutable map of all known refs (heads, tags, remotes).
	 * @deprecated use {@code getRefDatabase().getRefs()} instead.
	 */
	public virtual Map<string, Ref> AllRefs {
		get {
			try {
				return RefDatabase.GetRefs(global::NGit.RefDatabase.ALL);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	/*
	 * Get mutable map of all tags
	 *
	 * @return mutable map of all tags; key is short tag name ("v1.0") and value
	 *         of the entry contains the ref with the full tag name
	 *         ("refs/tags/v1.0").
	 * @deprecated use {@code getRefDatabase().getRefsByPrefix(R_TAGS)} instead
	 */
	public virtual Map<string, Ref> Tags {
		get {
			try {
				return RefDatabase.GetRefs(Constants.R_TAGS);
			}
			catch (System.IO.IOException e) {
				throw new UncheckedIOException(e);
			}
		}
	}

	/*
	 * Peel a possibly unpeeled reference to an annotated tag.
	 * <p>
	 * If the ref cannot be peeled (as it does not refer to an annotated tag)
	 * the peeled id stays null, but {@link org.eclipse.jgit.lib.Ref#isPeeled()}
	 * will be true.
	 *
	 * @param ref
	 *            The ref to peel
	 * @return <code>ref</code> if <code>ref.isPeeled()</code> is true; else a
	 *         new Ref object representing the same data as Ref, but isPeeled()
	 *         will be true and getPeeledObjectId will contain the peeled object
	 *         (or null).
	 */
	private Ref Peel(Ref @ref) {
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

	/*
	 * Get a map with all objects referenced by a peeled ref.
	 *
	 * @return a map with all objects referenced by a peeled ref.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual Map<AnyObjectId, Set<Ref>> AllRefsByPeeledObjectId {
		get {
			List<Ref> allRefs = RefDatabase.GetRefs();
			Map<AnyObjectId, Set<Ref>> ret = new HashMap<AnyObjectId, Set<Ref>>(allRefs.Size());
			foreach (Ref @ref_each in allRefs) {
				Ref @ref = @ref_each;
				@ref = Peel(@ref);
				AnyObjectId target = @ref.PeeledObjectId;
				if (target == null) {
					target = @ref.ObjectId;
				}
				// We assume most Sets here are singletons
				Set<Ref> oset = ret.Put(target, Collections.Singleton<Ref>(@ref));
				if (oset != null) {
					// that was not the case (rare)
					if (oset.Size() == 1) {
						// Was a read-only singleton, we must copy to a new Set
						oset = new HashSet<Ref>(oset);
					}
					ret.Put(target, oset);
					oset.Add(@ref);
				}
			}
			return ret;
		}
	}

	/*
	 * Get the index file location or {@code null} if repository isn't local.
	 *
	 * @return the index file location or {@code null} if repository isn't
	 *         local.
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual File IndexFile {
		get {
			if (IsBare) {
				throw new NoWorkTreeException();
			}
			return indexFile;
		}
	}

	/*
	 * Locate a reference to a commit and immediately parse its content.
	 * <p>
	 * This method only returns successfully if the commit object exists,
	 * is verified to be a commit, and was parsed without error.
	 *
	 * @param id
	 *            name of the commit object.
	 * @return reference to the commit object. Never null.
	 * @throws org.eclipse.jgit.errors.MissingObjectException
	 *             the supplied commit does not exist.
	 * @throws org.eclipse.jgit.errors.IncorrectObjectTypeException
	 *             the supplied id is not a commit or an annotated tag.
	 * @throws java.io.IOException
	 *             a pack file or loose object could not be read.
	 * @since 4.8
	 */
	public virtual RevCommit ParseCommit(AnyObjectId id) {
		if (id is RevCommit && ((RevCommit)id).RawBuffer != null) {
			return (RevCommit)id;
		}
		using (RevWalk walk = new RevWalk(this))
		{
			return walk.ParseCommit(id);
		}
	}

	/*
	 * Create a new in-core index representation and read an index from disk.
	 * <p>
	 * The new index will be read before it is returned to the caller. Read
	 * failures are reported as exceptions and therefore prevent the method from
	 * returning a partially populated index.
	 *
	 * @return a cache representing the contents of the specified index file (if
	 *         it exists) or an empty cache if the file does not exist.
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 * @throws java.io.IOException
	 *             the index file is present but could not be read.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             the index file is using a format or extension that this
	 *             library does not support.
	 */
	public virtual DirCache ReadDirCache() {
		return DirCache.Read(this);
	}

	/*
	 * Create a new in-core index representation, lock it, and read from disk.
	 * <p>
	 * The new index will be locked and then read before it is returned to the
	 * caller. Read failures are reported as exceptions and therefore prevent
	 * the method from returning a partially populated index.
	 *
	 * @return a cache representing the contents of the specified index file (if
	 *         it exists) or an empty cache if the file does not exist.
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 * @throws java.io.IOException
	 *             the index file is present but could not be read, or the lock
	 *             could not be obtained.
	 * @throws org.eclipse.jgit.errors.CorruptObjectException
	 *             the index file is using a format or extension that this
	 *             library does not support.
	 */
	public virtual DirCache LockDirCache() {
		// we want DirCache to inform us so that we can inform registered
		// listeners about index changes
		IndexChangedListener l = new IndexChangedListenerLambda((@event) => {
			NotifyIndexChanged(true);
		});
		return DirCache.Lock(this, l);
	}

	/*
	 * Get the repository state
	 *
	 * @return the repository state
	 */
	public virtual global::NGit.RepositoryState RepositoryState {
		get {
			if (IsBare || Directory == null) {
				return global::NGit.RepositoryState.BARE;
			}
			// Pre Git-1.6 logic
			if ((new File(WorkTree, ".dotest")).Exists()) {
				return global::NGit.RepositoryState.REBASING;
			}
			if ((new File(Directory, ".dotest-merge")).Exists()) {
				return global::NGit.RepositoryState.REBASING_INTERACTIVE;
			}
			// From 1.6 onwards
			if ((new File(Directory, "rebase-apply/rebasing")).Exists()) {
				return global::NGit.RepositoryState.REBASING_REBASING;
			}
			if ((new File(Directory, "rebase-apply/applying")).Exists()) {
				return global::NGit.RepositoryState.APPLY;
			}
			if ((new File(Directory, "rebase-apply")).Exists()) {
				return global::NGit.RepositoryState.REBASING;
			}
			if ((new File(Directory, "rebase-merge/interactive")).Exists()) {
				return global::NGit.RepositoryState.REBASING_INTERACTIVE;
			}
			if ((new File(Directory, "rebase-merge")).Exists()) {
				return global::NGit.RepositoryState.REBASING_MERGE;
			}
			// Both versions
			if ((new File(Directory, Constants.MERGE_HEAD)).Exists()) {
				// we are merging - now check whether we have unmerged paths
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths -> return the MERGING_RESOLVED state
						return global::NGit.RepositoryState.MERGING_RESOLVED;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.MERGING;
			}
			if ((new File(Directory, "BISECT_LOG")).Exists()) {
				return global::NGit.RepositoryState.BISECTING;
			}
			if ((new File(Directory, Constants.CHERRY_PICK_HEAD)).Exists()) {
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths
						return global::NGit.RepositoryState.CHERRY_PICKING_RESOLVED;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.CHERRY_PICKING;
			}
			if ((new File(Directory, Constants.REVERT_HEAD)).Exists()) {
				try {
					if (!ReadDirCache().HasUnmergedPaths()) {
						// no unmerged paths
						return global::NGit.RepositoryState.REVERTING_RESOLVED;
					}
				}
				catch (System.IO.IOException e) {
					throw new UncheckedIOException(e);
				}
				return global::NGit.RepositoryState.REVERTING;
			}
			return global::NGit.RepositoryState.SAFE;
		}
	}

	/*
	 * Check validity of a ref name. It must not contain character that has
	 * a special meaning in a Git object reference expression. Some other
	 * dangerous characters are also excluded.
	 *
	 * For portability reasons '\' is excluded
	 *
	 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-check-ref-format.html"
	 *      >git-check-ref-format(1) manual page</a>
	 * @param refName a {@link java.lang.String} object.
	 * @return true if refName is a valid ref name
	 */
	public static bool IsValidRefName(string refName) {
		int len = refName.Length;
		if (len == 0) {
			return false;
		}
		if (refName.EndsWithOrdinal(Constants.LOCK_SUFFIX)) {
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

	/*
	 * Normalizes the passed branch name into a possible valid branch name. The
	 * validity of the returned name should be checked by a subsequent call to
	 * {@link #isValidRefName(String)}.
	 * <p>
	 * Future implementations of this method could be more restrictive or more
	 * lenient about the validity of specific characters in the returned name.
	 * <p>
	 * The current implementation returns the trimmed input string if this is
	 * already a valid branch name. Otherwise it returns a trimmed string with
	 * special characters not allowed by {@link #isValidRefName(String)}
	 * replaced by hyphens ('-') and blanks replaced by underscores ('_').
	 * Leading and trailing slashes, dots, hyphens, and underscores are removed.
	 *
	 * @param name
	 *            to normalize
	 * @return The normalized name or an empty String if it is {@code null} or
	 *         empty.
	 * @since 4.7
	 * @see #isValidRefName(String)
	 */
	public static string NormalizeBranchName(string name) {
		if (name == null || name.IsEmpty()) {
			return "";
			//$NON-NLS-1$
		}
		string result = name.TrimAscii();
		string fullName = result.StartsWithOrdinal(Constants.R_HEADS) ? result : Constants.R_HEADS + result;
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
		return FORBIDDEN_BRANCH_NAME_COMPONENTS.Matcher(Strings.Chars(result)).ReplaceAll("$1+$2$3");
		//$NON-NLS-1$
	}

	/*
	 * Strip work dir and return normalized repository path.
	 *
	 * @param workDir
	 *            Work dir
	 * @param file
	 *            File whose path shall be stripped of its workdir
	 * @return normalized repository relative path or the empty string if the
	 *         file is not relative to the work directory.
	 */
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

	/*
	 * Whether this repository is bare
	 *
	 * @return true if this is bare, which implies it has no working directory.
	 */
	public virtual bool IsBare => workTree == null;

	/*
	 * Get the root directory of the working tree, where files are checked out
	 * for viewing and editing.
	 *
	 * @return the root directory of the working tree, where files are checked
	 *         out for viewing and editing.
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual File WorkTree {
		get {
			if (IsBare) {
				throw new NoWorkTreeException();
			}
			return workTree;
		}
	}

	/*
	 * Returns per-operation checkout write limits for this repository.
	 *
	 * @return configured {@link CheckoutLimits}; defaults to
	 *         {@link CheckoutLimits#UNLIMITED}
	 * @since 8.1
	 */
	public virtual global::NGit.Dircache.CheckoutLimits CheckoutLimits => global::NGit.Dircache.CheckoutLimits.UNLIMITED;

	/*
	 * Tells whether the work tree is on a case-insensitive file system.
	 *
	 * @return {@code true} if the work tree is case-insensitive; {@code false}
	 *         otherwise
	 * @throws NoWorkTreeException
	 *             if the repository is bare
	 * @since 7.2
	 */
	public virtual bool IsWorkTreeCaseInsensitive {
		get {
			bool? flag = caseInsensitiveWorktree.Get();
			if (flag == null) {
				File directory = WorkTree;
				// See if we can find ".git" also as ".GIT".
				File dotGit = new File(directory, Constants.DOT_GIT);
				if (Files.Exists(dotGit.ToPath(), LinkOption.NOFOLLOW_LINKS)) {
					dotGit = new File(directory, Constants.DOT_GIT.ToUpperCase(Locale.ROOT));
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

	/*
	 * Force a scan for changed refs. Fires an IndexChangedEvent(false) if
	 * changes are detected.
	 *
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public abstract void ScanForRepoChanges();

	/*
	 * Notify that the index changed by firing an IndexChangedEvent.
	 *
	 * @param internal
	 *                     {@code true} if the index was changed by the same
	 *                     JGit process
	 * @since 5.0
	 */
	public abstract void NotifyIndexChanged(bool @internal);

	/*
	 * Get a shortened more user friendly ref name
	 *
	 * @param refName
	 *            a {@link java.lang.String} object.
	 * @return a more user friendly ref name
	 */
	public static string ShortenRefName(string refName) {
		if (refName.StartsWithOrdinal(Constants.R_HEADS)) {
			return refName.Substring(Constants.R_HEADS.Length);
		}
		if (refName.StartsWithOrdinal(Constants.R_TAGS)) {
			return refName.Substring(Constants.R_TAGS.Length);
		}
		if (refName.StartsWithOrdinal(Constants.R_REMOTES)) {
			return refName.Substring(Constants.R_REMOTES.Length);
		}
		return refName;
	}

	/*
	 * Get a shortened more user friendly remote tracking branch name
	 *
	 * @param refName
	 *            a {@link java.lang.String} object.
	 * @return the remote branch name part of <code>refName</code>, i.e. without
	 *         the <code>refs/remotes/&lt;remote&gt;</code> prefix, if
	 *         <code>refName</code> represents a remote tracking branch;
	 *         otherwise {@code null}.
	 * @since 3.4
	 */
	public virtual string ShortenRemoteBranchName(string refName) {
		foreach (string remote in GetRemoteNames()) {
			string remotePrefix = Constants.R_REMOTES + remote + "/";
			//$NON-NLS-1$
			if (refName.StartsWithOrdinal(remotePrefix)) {
				return refName.Substring(remotePrefix.Length);
			}
		}
		return null;
	}

	/*
	 * Get remote name
	 *
	 * @param refName
	 *            a {@link java.lang.String} object.
	 * @return the remote name part of <code>refName</code>, i.e. without the
	 *         <code>refs/remotes/&lt;remote&gt;</code> prefix, if
	 *         <code>refName</code> represents a remote tracking branch;
	 *         otherwise {@code null}.
	 * @since 3.4
	 */
	public virtual string GetRemoteName(string refName) {
		foreach (string remote in GetRemoteNames()) {
			string remotePrefix = Constants.R_REMOTES + remote + "/";
			//$NON-NLS-1$
			if (refName.StartsWithOrdinal(remotePrefix)) {
				return remote;
			}
		}
		return null;
	}

	/*
	 * Read the {@code GIT_DIR/description} file for gitweb.
	 *
	 * @return description text; null if no description has been configured.
	 * @throws java.io.IOException
	 *             description cannot be accessed.
	 * @since 4.6
	 */
	public virtual string GitwebDescription {
		get {
			return null;
		}
		/*
		 * Set the {@code GIT_DIR/description} file for gitweb.
		 *
		 * @param description
		 *            new description; null to clear the description.
		 * @throws java.io.IOException
		 *             description cannot be persisted.
		 * @since 4.6
		 */
		set {
			throw new System.IO.IOException(JGitText.Get().unsupportedRepositoryDescription);
		}
	}

	/*
	 * Get the reflog reader
	 *
	 * @param refName
	 *            a {@link java.lang.String} object.
	 * @return a {@link org.eclipse.jgit.lib.ReflogReader} for the supplied
	 *         refname, or {@code null} if the named ref does not exist.
	 * @throws java.io.IOException
	 *             the ref could not be accessed.
	 * @since 3.0
	 * @deprecated use {@code #getRefDatabase().getReflogReader(String)} instead
	 */
	public virtual ReflogReader GetReflogReader(string refName) {
		return RefDatabase.GetReflogReader(refName);
	}

	/*
	 * Get the reflog reader. Subclasses should override this method and provide
	 * a more efficient implementation.
	 *
	 * @param ref
	 *            a Ref
	 * @return a {@link org.eclipse.jgit.lib.ReflogReader} for the supplied ref.
	 * @throws IOException
	 *             if an IO error occurred
	 * @since 5.13.2
	 * @deprecated use {@code #getRefDatabase().getReflogReader(Ref)} instead
	 */
	public virtual ReflogReader GetReflogReader(Ref @ref) {
		return RefDatabase.GetReflogReader(@ref);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/MERGE_MSG. In this
	 * file operations triggering a merge will store a template for the commit
	 * message of the merge commit.
	 *
	 * @return a String containing the content of the MERGE_MSG file or
	 *         {@code null} if this file doesn't exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual string ReadMergeCommitMsg() {
		return ReadCommitMsgFile(Constants.MERGE_MSG);
	}

	/*
	 * Write new content to the file $GIT_DIR/MERGE_MSG. In this file operations
	 * triggering a merge will store a template for the commit message of the
	 * merge commit. If <code>null</code> is specified as message the file will
	 * be deleted.
	 *
	 * @param msg
	 *            the message which should be written or <code>null</code> to
	 *            delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteMergeCommitMsg(string msg) {
		File mergeMsgFile = new File(gitDir, Constants.MERGE_MSG);
		WriteCommitMsg(mergeMsgFile, msg);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/COMMIT_EDITMSG. In
	 * this file hooks triggered by an operation may read or modify the current
	 * commit message.
	 *
	 * @return a String containing the content of the COMMIT_EDITMSG file or
	 *         {@code null} if this file doesn't exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 * @since 4.0
	 */
	public virtual string ReadCommitEditMsg() {
		return ReadCommitMsgFile(Constants.COMMIT_EDITMSG);
	}

	/*
	 * Write new content to the file $GIT_DIR/COMMIT_EDITMSG. In this file hooks
	 * triggered by an operation may read or modify the current commit message.
	 * If {@code null} is specified as message the file will be deleted.
	 *
	 * @param msg
	 *            the message which should be written or {@code null} to delete
	 *            the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 4.0
	 */
	public virtual void WriteCommitEditMsg(string msg) {
		File commiEditMsgFile = new File(gitDir, Constants.COMMIT_EDITMSG);
		WriteCommitMsg(commiEditMsgFile, msg);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/MERGE_HEAD. In this
	 * file operations triggering a merge will store the IDs of all heads which
	 * should be merged together with HEAD.
	 *
	 * @return a list of commits which IDs are listed in the MERGE_HEAD file or
	 *         {@code null} if this file doesn't exist. Also if the file exists
	 *         but is empty {@code null} will be returned
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual List<ObjectId> ReadMergeHeads() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.MERGE_HEAD);
		if (raw == null) {
			return null;
		}
		List<ObjectId> heads = new ArrayList<ObjectId>();
		for (int p = 0; p < raw.Length; ) {
			heads.Add(ObjectId.FromString(raw, p));
			p = RawParseUtils.NextLF(raw, p + Constants.OBJECT_ID_STRING_LENGTH);
		}
		return heads;
	}

	/*
	 * Write new merge-heads into $GIT_DIR/MERGE_HEAD. In this file operations
	 * triggering a merge will store the IDs of all heads which should be merged
	 * together with HEAD. If <code>null</code> is specified as list of commits
	 * the file will be deleted
	 *
	 * @param heads
	 *            a list of commits which IDs should be written to
	 *            $GIT_DIR/MERGE_HEAD or <code>null</code> to delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteMergeHeads<T0_>(List<T0_> heads) where T0_ : ObjectId {
		WriteHeadsFile(heads, Constants.MERGE_HEAD);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/CHERRY_PICK_HEAD.
	 *
	 * @return object id from CHERRY_PICK_HEAD file or {@code null} if this file
	 *         doesn't exist. Also if the file exists but is empty {@code null}
	 *         will be returned
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual ObjectId ReadCherryPickHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.CHERRY_PICK_HEAD);
		if (raw == null) {
			return null;
		}
		return ObjectId.FromString(raw, 0);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/REVERT_HEAD.
	 *
	 * @return object id from REVERT_HEAD file or {@code null} if this file
	 *         doesn't exist. Also if the file exists but is empty {@code null}
	 *         will be returned
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual ObjectId ReadRevertHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.REVERT_HEAD);
		if (raw == null) {
			return null;
		}
		return ObjectId.FromString(raw, 0);
	}

	/*
	 * Write cherry pick commit into $GIT_DIR/CHERRY_PICK_HEAD. This is used in
	 * case of conflicts to store the cherry which was tried to be picked.
	 *
	 * @param head
	 *            an object id of the cherry commit or <code>null</code> to
	 *            delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteCherryPickHead(ObjectId head) {
		List<ObjectId> heads = (head != null) ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.CHERRY_PICK_HEAD);
	}

	/*
	 * Write revert commit into $GIT_DIR/REVERT_HEAD. This is used in case of
	 * conflicts to store the revert which was tried to be picked.
	 *
	 * @param head
	 *            an object id of the revert commit or <code>null</code> to
	 *            delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteRevertHead(ObjectId head) {
		List<ObjectId> heads = (head != null) ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.REVERT_HEAD);
	}

	/*
	 * Write original HEAD commit into $GIT_DIR/ORIG_HEAD.
	 *
	 * @param head
	 *            an object id of the original HEAD commit or <code>null</code>
	 *            to delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteOrigHead(ObjectId head) {
		List<ObjectId> heads = head != null ? Collections.SingletonList<ObjectId>(head) : null;
		WriteHeadsFile(heads, Constants.ORIG_HEAD);
	}

	/*
	 * Return the information stored in the file $GIT_DIR/ORIG_HEAD.
	 *
	 * @return object id from ORIG_HEAD file or {@code null} if this file
	 *         doesn't exist. Also if the file exists but is empty {@code null}
	 *         will be returned
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws org.eclipse.jgit.errors.NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual ObjectId ReadOrigHead() {
		if (IsBare || Directory == null) {
			throw new NoWorkTreeException();
		}
		byte[] raw = ReadGitDirectoryFile(Constants.ORIG_HEAD);
		return raw != null ? ObjectId.FromString(raw, 0) : null;
	}

	/*
	 * Return the information stored in the file $GIT_DIR/SQUASH_MSG. In this
	 * file operations triggering a squashed merge will store a template for the
	 * commit message of the squash commit.
	 *
	 * @return a String containing the content of the SQUASH_MSG file or
	 *         {@code null} if this file doesn't exist
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @throws NoWorkTreeException
	 *             if this is bare, which implies it has no working directory.
	 *             See {@link #isBare()}.
	 */
	public virtual string ReadSquashCommitMsg() {
		return ReadCommitMsgFile(Constants.SQUASH_MSG);
	}

	/*
	 * Write new content to the file $GIT_DIR/SQUASH_MSG. In this file
	 * operations triggering a squashed merge will store a template for the
	 * commit message of the squash commit. If <code>null</code> is specified as
	 * message the file will be deleted.
	 *
	 * @param msg
	 *            the message which should be written or <code>null</code> to
	 *            delete the file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteSquashCommitMsg(string msg) {
		File squashMsgFile = new File(gitDir, Constants.SQUASH_MSG);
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
			FileUtils.Delete(msgFile, FileUtils.SKIP_MISSING);
		}
	}

	/*
	 * Read a file from the git directory.
	 *
	 * @param filename
	 *            the file to read
	 * @return the raw contents or {@code null} if the file doesn't exist or is
	 *         empty
	 * @throws IOException
	 *             if an IO error occurred
	 */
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

	/*
	 * Write the given heads to a file in the git directory.
	 *
	 * @param heads
	 *            a list of object ids to write or null if the file should be
	 *            deleted.
	 * @param filename
	 *            name of the file to write heads to
	 * @throws FileNotFoundException
	 *             if the heads file couldn't be found
	 * @throws IOException
	 *             if an IO error occurred
	 */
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
			FileUtils.Delete(headsFile, FileUtils.SKIP_MISSING);
		}
	}

	/*
	 * Read a file formatted like the git-rebase-todo file. The "done" file is
	 * also formatted like the git-rebase-todo file. These files can be found in
	 * .git/rebase-merge/ or .git/rebase-append/ folders.
	 *
	 * @param path
	 *            path to the file relative to the repository's git-dir. E.g.
	 *            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	 * @param includeComments
	 *            <code>true</code> if also comments should be reported
	 * @return the list of steps
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.2
	 */
	public virtual List<RebaseTodoLine> ReadRebaseTodo(string path, bool includeComments) {
		return (new RebaseTodoFile(this)).ReadRebaseTodo(path, includeComments);
	}

	/*
	 * Write a file formatted like a git-rebase-todo file.
	 *
	 * @param path
	 *            path to the file relative to the repository's git-dir. E.g.
	 *            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	 * @param steps
	 *            the steps to be written
	 * @param append
	 *            whether to append to an existing file or to write a new file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 3.2
	 */
	public virtual void WriteRebaseTodoFile(string path, List<RebaseTodoLine> steps, bool append) {
		(new RebaseTodoFile(this)).WriteRebaseTodoFile(path, steps, append);
	}

	/*
	 * Get the names of all known remotes
	 *
	 * @return the names of all known remotes
	 * @since 3.4
	 */
	public virtual Set<string> GetRemoteNames() {
		return GetConfig().GetSubsections(ConfigConstants.CONFIG_REMOTE_SECTION);
	}

	/*
	 * Check whether any housekeeping is required; if yes, run garbage
	 * collection; if not, exit without performing any work. Some JGit commands
	 * run autoGC after performing operations that could create many loose
	 * objects.
	 * <p>
	 * Currently this option is supported for repositories of type
	 * {@code FileRepository} only. See
	 * {@link org.eclipse.jgit.internal.storage.file.GC#setAuto(boolean)} for
	 * configuration details.
	 *
	 * @param monitor
	 *            to report progress
	 * @since 4.6
	 */
	public virtual void AutoGC(ProgressMonitor monitor) {
		// default does nothing
	}
}
