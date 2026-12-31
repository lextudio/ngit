/*
 * Copyright (C) 2015, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Gitrepo;

using Sharpen;
using Repository = NGit.Repository;

/// <summary>The representation of a repo sub project.</summary>
/// <seealso href="https://gerrit.googlesource.com/git-repo/"/>
public class RepoProject : Comparable<RepoProject> {
	private readonly string name;

	private readonly string path;

	private readonly string revision;

	private readonly string remote;

	private readonly Set<string> groups;

	private readonly List<RepoProject.CopyFile> copyfiles;

	private readonly List<RepoProject.LinkFile> linkfiles;

	private string upstream;

	private string destBranch;

	private string recommendShallow;

	private string review;

	private string url;

	private string defaultRevision;

	/// <summary>The representation of a reference file configuration.</summary>
	public class ReferenceFile {
		internal readonly Repository repo;

		internal readonly string path;

		internal readonly string src;

		internal readonly string dest;

		/// <param name="repo">the super project.</param>
		/// <param name="path">the path of the project containing this copyfile config.</param>
		/// <param name="src">the source path relative to the sub repo.</param>
		/// <param name="dest">the destination path relative to the super project.</param>
		public ReferenceFile(Repository repo, string path, string src, string dest) {
			this.repo = repo;
			this.path = path;
			this.src = src;
			this.dest = dest;
		}
	}

	/// <summary>The representation of a copy file configuration.</summary>
	public class CopyFile : RepoProject.ReferenceFile {
		/// <param name="repo">the super project.</param>
		/// <param name="path">the path of the project containing this copyfile config.</param>
		/// <param name="src">the source path relative to the sub repo.</param>
		/// <param name="dest">the destination path relative to the super project.</param>
		public CopyFile(Repository repo, string path, string src, string dest) : base(repo, path, src, dest) {
		}

		/// <summary>Do the copy file action.</summary>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		public virtual void Copy() {
			File srcFile = new File(repo.WorkTree, path + "/" + src);
			//$NON-NLS-1$
			File destFile = new File(repo.WorkTree, dest);
			using (FileInputStream input = new FileInputStream(srcFile))
			using (FileOutputStream output = new FileOutputStream(destFile))
			{
				FileChannel channel = input.GetChannel();
				output.GetChannel().TransferFrom(channel, 0, channel.Size());
			}
			destFile.SetExecutable(srcFile.CanExecute());
		}
	}

	/// <summary>The representation of a link file configuration.</summary>
	public class LinkFile : RepoProject.ReferenceFile {
		/// <param name="repo">the super project.</param>
		/// <param name="path">the path of the project containing this linkfile config.</param>
		/// <param name="src">the source path relative to the sub repo.</param>
		/// <param name="dest">the destination path relative to the super project.</param>
		public LinkFile(Repository repo, string path, string src, string dest) : base(repo, path, src, dest) {
		}
	}

	/// <summary>Constructor for RepoProject</summary>
	/// <param name="name">the relative path to the <c>remote</c></param>
	/// <param name="path">the relative path to the super project</param>
	/// <param name="revision">a SHA-1 or branch name or tag name</param>
	/// <param name="remote">name of the remote definition</param>
	/// <param name="groups">set of groups</param>
	/// <param name="recommendShallow">recommendation for shallowness</param>
	public RepoProject(string name, string path, string revision, string remote, Set<string> groups, string recommendShallow) {
		if (name == null) {
			throw new System.NullReferenceException();
		}
		this.name = name;
		if (path != null) {
			this.path = path;
		}
		else {
			this.path = name;
		}
		this.revision = revision;
		this.remote = remote;
		this.groups = groups;
		this.recommendShallow = recommendShallow;
		copyfiles = new ArrayList<RepoProject.CopyFile>();
		linkfiles = new ArrayList<RepoProject.LinkFile>();
	}

	/// <summary>Constructor for RepoProject</summary>
	/// <param name="name">the relative path to the <c>remote</c></param>
	/// <param name="path">the relative path to the super project</param>
	/// <param name="revision">a SHA-1 or branch name or tag name</param>
	/// <param name="remote">name of the remote definition</param>
	/// <param name="groupsParam">comma separated group list</param>
	public RepoProject(string name, string path, string revision, string remote, string groupsParam) : this(name, path, revision, remote, new HashSet<string>(), null) {
		if (groupsParam != null && groupsParam.Length > 0) {
			this.SetGroups(groupsParam);
		}
	}

	/// <summary>Set the url of the sub repo.</summary>
	/// <param name="url">project url</param>
	/// <returns>this for chaining.</returns>
	public virtual RepoProject SetUrl(string url) {
		this.url = url;
		return this;
	}

	/// <summary>Set the url of the sub repo.</summary>
	/// <param name="groupsParam">comma separated group list</param>
	/// <returns>this for chaining.</returns>
	public virtual RepoProject SetGroups(string groupsParam) {
		this.groups.Clear();
		this.groups.AddAll(Arrays.AsList<string>(groupsParam.SplitRegex(",")));
		//$NON-NLS-1$
		return this;
	}

	/// <summary>Set the default revision for the sub repo.</summary>
	/// <param name="defaultRevision">the name of the default revision</param>
	/// <returns>this for chaining.</returns>
	public virtual RepoProject SetDefaultRevision(string defaultRevision) {
		this.defaultRevision = defaultRevision;
		return this;
	}

	/// <summary>Get the name (relative path to the <c>remote</c>) of this sub repo.</summary>
	/// <value><c>name</c></value>
	public virtual string Name => name;

	/// <summary>Get the path (relative path to the super project) of this sub repo.</summary>
	/// <value><c>path</c></value>
	public virtual string Path => path;

	/// <summary>Get the revision of the sub repo.</summary>
	/// <value><c>revision</c> if set, or <c>defaultRevision</c>.</value>
	public virtual string Revision => revision == null ? defaultRevision : revision;

	/// <summary>Getter for the copyfile configurations.</summary>
	/// <value>Immutable copy of <c>copyfiles</c></value>
	public virtual List<RepoProject.CopyFile> CopyFiles => Collections.UnmodifiableList<RepoProject.CopyFile>(copyfiles);

	/// <summary>Getter for the linkfile configurations.</summary>
	/// <value>Immutable copy of <c>linkfiles</c></value>
	public virtual List<RepoProject.LinkFile> LinkFiles => Collections.UnmodifiableList<RepoProject.LinkFile>(linkfiles);

	/// <summary>Get the url of the sub repo.</summary>
	/// <value><c>url</c></value>
	public virtual string Url => url;

	/// <summary>Get the name of the remote definition of the sub repo.</summary>
	/// <value><c>remote</c></value>
	public virtual string Remote => remote;

	/// <summary>Test whether this sub repo belongs to a specified group.</summary>
	/// <param name="group">a group</param>
	/// <returns>true if <c>group</c> is present.</returns>
	public virtual bool InGroup(string group) {
		return groups.Contains(group);
	}

	/// <summary>Return the set of groups.</summary>
	/// <value>a Set of groups.</value>
	public virtual Set<string> Groups => groups;

	/// <summary>Return the recommendation for shallowness.</summary>
	/// <value>the String of "clone-depth"</value>
	public virtual string RecommendShallow {
		get {
			return recommendShallow;
		}
		set {
			this.recommendShallow = value;
		}
	}

	/// <summary>Return the Gerrit review server URL defined by the project's remote.</summary>
	/// <value>the review server URL</value>
	public virtual string Review {
		get {
			return review;
		}
		set {
			this.review = value;
		}
	}

	/// <summary>Add a copy file configuration.</summary>
	/// <param name="copyfile">a <see cref="RepoProject.CopyFile"/> object.</param>
	public virtual void AddCopyFile(RepoProject.CopyFile copyfile) {
		copyfiles.Add(copyfile);
	}

	/// <summary>Add a bunch of copyfile configurations.</summary>
	/// <param name="copyFiles">
	/// a collection of
	///            <see cref="RepoProject.CopyFile"/> objects
	/// </param>
	public virtual void AddCopyFiles(Collection<RepoProject.CopyFile> copyFiles) {
		this.copyfiles.AddAll(copyFiles);
	}

	/// <summary>Clear all the copyfiles.</summary>
	public virtual void ClearCopyFiles() {
		this.copyfiles.Clear();
	}

	/// <summary>Add a link file configuration.</summary>
	/// <param name="linkfile">a <see cref="RepoProject.LinkFile"/> object.</param>
	public virtual void AddLinkFile(RepoProject.LinkFile linkfile) {
		linkfiles.Add(linkfile);
	}

	/// <summary>Add a bunch of linkfile configurations.</summary>
	/// <param name="linkFiles">a collection of <see cref="RepoProject.LinkFile"/>s</param>
	public virtual void AddLinkFiles(Collection<RepoProject.LinkFile> linkFiles) {
		this.linkfiles.AddAll(linkFiles);
	}

	/// <summary>Clear all the linkfiles.</summary>
	public virtual void ClearLinkFiles() {
		this.linkfiles.Clear();
	}

	/// <summary>Return the upstream attribute of the project</summary>
	/// <value>the upstream value if present, null otherwise.</value>
	public virtual string Upstream {
		get {
			return this.upstream;
		}
		set {
			this.upstream = value;
		}
	}

	/// <summary>Return the dest-branch attribute of the project</summary>
	/// <value>the dest-branch value if present, null otherwise.</value>
	public virtual string DestBranch {
		get {
			return this.destBranch;
		}
		set {
			this.destBranch = value;
		}
	}

	private string PathWithSlash {
		get {
			if (path.EndsWithOrdinal("/")) {
				//$NON-NLS-1$
				return path;
			}
			return path + "/";
			//$NON-NLS-1$
		}
	}

	/// <summary>Check if this sub repo is the ancestor of given sub repo.</summary>
	/// <param name="that">non null</param>
	/// <returns>true if this sub repo is the ancestor of given sub repo.</returns>
	public virtual bool IsAncestorOf(RepoProject that) {
		return IsAncestorOf(that.PathWithSlash);
	}

	/// <summary>Check if this sub repo is an ancestor of the given path.</summary>
	/// <param name="thatPath">path to be checked to see if it is within this repository</param>
	/// <returns>true if this sub repo is an ancestor of the given path.</returns>
	public virtual bool IsAncestorOf(string thatPath) {
		return thatPath.StartsWithOrdinal(PathWithSlash);
	}

	public override bool Equals(object o) {
		if (o is RepoProject) {
			RepoProject that = (RepoProject)o;
			return this.PathWithSlash.Equals(that.PathWithSlash);
		}
		return false;
	}

	public override int GetHashCode() {
		return this.PathWithSlash.GetHashCode();
	}

	public virtual int CompareTo(RepoProject that) {
		return this.PathWithSlash.CompareToOrdinal(that.PathWithSlash);
	}
}
