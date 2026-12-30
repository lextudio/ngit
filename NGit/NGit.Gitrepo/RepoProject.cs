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

/*
 * The representation of a repo sub project.
 *
 * @see <a href="https://gerrit.googlesource.com/git-repo/">git-repo project page</a>
 * @since 4.0
 */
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

	/*
	 * The representation of a reference file configuration.
	 *
	 * @since 4.8
	 */
	public class ReferenceFile {
		internal readonly Repository repo;

		internal readonly string path;

		internal readonly string src;

		internal readonly string dest;

		/*
		 * @param repo
		 *            the super project.
		 * @param path
		 *            the path of the project containing this copyfile config.
		 * @param src
		 *            the source path relative to the sub repo.
		 * @param dest
		 *            the destination path relative to the super project.
		 */
		public ReferenceFile(Repository repo, string path, string src, string dest) {
			this.repo = repo;
			this.path = path;
			this.src = src;
			this.dest = dest;
		}
	}

	/*
	 * The representation of a copy file configuration.
	 */
	public class CopyFile : RepoProject.ReferenceFile {
		/*
		 * @param repo
		 *            the super project.
		 * @param path
		 *            the path of the project containing this copyfile config.
		 * @param src
		 *            the source path relative to the sub repo.
		 * @param dest
		 *            the destination path relative to the super project.
		 */
		public CopyFile(Repository repo, string path, string src, string dest) : base(repo, path, src, dest) {
		}

		/*
		 * Do the copy file action.
		 *
		 * @throws IOException
		 *             if an IO error occurred
		 */
		public virtual void Copy() {
			File srcFile = new File(repo.GetWorkTree(), path + "/" + src);
			//$NON-NLS-1$
			File destFile = new File(repo.GetWorkTree(), dest);
			using (FileInputStream input = new FileInputStream(srcFile))
			using (FileOutputStream output = new FileOutputStream(destFile))
			{
				FileChannel channel = input.GetChannel();
				output.GetChannel().TransferFrom(channel, 0, channel.Size());
			}
			destFile.SetExecutable(srcFile.CanExecute());
		}
	}

	/*
	 * The representation of a link file configuration.
	 *
	 * @since 4.8
	 */
	public class LinkFile : RepoProject.ReferenceFile {
		/*
		 * @param repo
		 *            the super project.
		 * @param path
		 *            the path of the project containing this linkfile config.
		 * @param src
		 *            the source path relative to the sub repo.
		 * @param dest
		 *            the destination path relative to the super project.
		 */
		public LinkFile(Repository repo, string path, string src, string dest) : base(repo, path, src, dest) {
		}
	}

	/*
	 * Constructor for RepoProject
	 *
	 * @param name
	 *            the relative path to the {@code remote}
	 * @param path
	 *            the relative path to the super project
	 * @param revision
	 *            a SHA-1 or branch name or tag name
	 * @param remote
	 *            name of the remote definition
	 * @param groups
	 *            set of groups
	 * @param recommendShallow
	 *            recommendation for shallowness
	 * @since 4.4
	 */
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

	/*
	 * Constructor for RepoProject
	 *
	 * @param name
	 *            the relative path to the {@code remote}
	 * @param path
	 *            the relative path to the super project
	 * @param revision
	 *            a SHA-1 or branch name or tag name
	 * @param remote
	 *            name of the remote definition
	 * @param groupsParam
	 *            comma separated group list
	 */
	public RepoProject(string name, string path, string revision, string remote, string groupsParam) : this(name, path, revision, remote, new HashSet<string>(), null) {
		if (groupsParam != null && groupsParam.Length > 0) {
			this.SetGroups(groupsParam);
		}
	}

	/*
	 * Set the url of the sub repo.
	 *
	 * @param url
	 *            project url
	 * @return this for chaining.
	 */
	public virtual RepoProject SetUrl(string url) {
		this.url = url;
		return this;
	}

	/*
	 * Set the url of the sub repo.
	 *
	 * @param groupsParam
	 *            comma separated group list
	 * @return this for chaining.
	 * @since 4.4
	 */
	public virtual RepoProject SetGroups(string groupsParam) {
		this.groups.Clear();
		this.groups.AddAll(Arrays.AsList<string>(groupsParam.SplitRegex(",")));
		//$NON-NLS-1$
		return this;
	}

	/*
	 * Set the default revision for the sub repo.
	 *
	 * @param defaultRevision
	 *            the name of the default revision
	 * @return this for chaining.
	 */
	public virtual RepoProject SetDefaultRevision(string defaultRevision) {
		this.defaultRevision = defaultRevision;
		return this;
	}

	/*
	 * Get the name (relative path to the {@code remote}) of this sub repo.
	 *
	 * @return {@code name}
	 */
	public virtual string GetName() {
		return name;
	}

	/*
	 * Get the path (relative path to the super project) of this sub repo.
	 *
	 * @return {@code path}
	 */
	public virtual string GetPath() {
		return path;
	}

	/*
	 * Get the revision of the sub repo.
	 *
	 * @return {@code revision} if set, or {@code defaultRevision}.
	 */
	public virtual string GetRevision() {
		return revision == null ? defaultRevision : revision;
	}

	/*
	 * Getter for the copyfile configurations.
	 *
	 * @return Immutable copy of {@code copyfiles}
	 */
	public virtual List<RepoProject.CopyFile> GetCopyFiles() {
		return Collections.UnmodifiableList<RepoProject.CopyFile>(copyfiles);
	}

	/*
	 * Getter for the linkfile configurations.
	 *
	 * @return Immutable copy of {@code linkfiles}
	 * @since 4.8
	 */
	public virtual List<RepoProject.LinkFile> GetLinkFiles() {
		return Collections.UnmodifiableList<RepoProject.LinkFile>(linkfiles);
	}

	/*
	 * Get the url of the sub repo.
	 *
	 * @return {@code url}
	 */
	public virtual string GetUrl() {
		return url;
	}

	/*
	 * Get the name of the remote definition of the sub repo.
	 *
	 * @return {@code remote}
	 */
	public virtual string GetRemote() {
		return remote;
	}

	/*
	 * Test whether this sub repo belongs to a specified group.
	 *
	 * @param group
	 *            a group
	 * @return true if {@code group} is present.
	 */
	public virtual bool InGroup(string group) {
		return groups.Contains(group);
	}

	/*
	 * Return the set of groups.
	 *
	 * @return a Set of groups.
	 * @since 4.4
	 */
	public virtual Set<string> GetGroups() {
		return groups;
	}

	/*
	 * Return the recommendation for shallowness.
	 *
	 * @return the String of "clone-depth"
	 * @since 4.4
	 */
	public virtual string GetRecommendShallow() {
		return recommendShallow;
	}

	/*
	 * Sets the recommendation for shallowness.
	 *
	 * @param recommendShallow
	 *            recommendation for shallowness
	 * @since 4.4
	 */
	public virtual void SetRecommendShallow(string recommendShallow) {
		this.recommendShallow = recommendShallow;
	}

	/*
	 * Return the Gerrit review server URL defined by the project's remote.
	 *
	 * @return the review server URL
	 * @since 7.8
	 */
	public virtual string GetReview() {
		return review;
	}

	/*
	 * Sets the Gerrit review server URL.
	 *
	 * @param review the review server URL
	 * @since 7.8
	 */
	public virtual void SetReview(string review) {
		this.review = review;
	}

	/*
	 * Add a copy file configuration.
	 *
	 * @param copyfile a {@link org.eclipse.jgit.gitrepo.RepoProject.CopyFile} object.
	 */
	public virtual void AddCopyFile(RepoProject.CopyFile copyfile) {
		copyfiles.Add(copyfile);
	}

	/*
	 * Add a bunch of copyfile configurations.
	 *
	 * @param copyFiles
	 *            a collection of
	 *            {@link org.eclipse.jgit.gitrepo.RepoProject.CopyFile} objects
	 */
	public virtual void AddCopyFiles(Collection<RepoProject.CopyFile> copyFiles) {
		this.copyfiles.AddAll(copyFiles);
	}

	/*
	 * Clear all the copyfiles.
	 *
	 * @since 4.2
	 */
	public virtual void ClearCopyFiles() {
		this.copyfiles.Clear();
	}

	/*
	 * Add a link file configuration.
	 *
	 * @param linkfile a {@link org.eclipse.jgit.gitrepo.RepoProject.LinkFile} object.
	 * @since 4.8
	 */
	public virtual void AddLinkFile(RepoProject.LinkFile linkfile) {
		linkfiles.Add(linkfile);
	}

	/*
	 * Add a bunch of linkfile configurations.
	 *
	 * @param linkFiles
	 *            a collection of {@link LinkFile}s
	 * @since 4.8
	 */
	public virtual void AddLinkFiles(Collection<RepoProject.LinkFile> linkFiles) {
		this.linkfiles.AddAll(linkFiles);
	}

	/*
	 * Clear all the linkfiles.
	 *
	 * @since 4.8
	 */
	public virtual void ClearLinkFiles() {
		this.linkfiles.Clear();
	}

	/*
	 * Return the upstream attribute of the project
	 *
	 * @return the upstream value if present, null otherwise.
	 *
	 * @since 6.10
	 */
	public virtual string GetUpstream() {
		return this.upstream;
	}

	/*
	 * Return the dest-branch attribute of the project
	 *
	 * @return the dest-branch value if present, null otherwise.
	 *
	 * @since 6.10
	 */
	public virtual string GetDestBranch() {
		return this.destBranch;
	}

	/*
	 * Set the upstream attribute of the project
	 *
	 * Name of the git ref in which a sha1 can be found, when the revision is a
	 * sha1.
	 *
	 * @param upstream
	 *            value of the attribute in the manifest
	 *
	 * @since 6.10
	 */
	public virtual void SetUpstream(string upstream) {
		this.upstream = upstream;
	}

	/*
	 * Set the dest-branch attribute of the project
	 *
	 * Name of a Git branch.
	 *
	 * @param destBranch
	 *            value of the attribute in the manifest
	 *
	 * @since 6.10
	 */
	public virtual void SetDestBranch(string destBranch) {
		this.destBranch = destBranch;
	}

	private string GetPathWithSlash() {
		if (path.EndsWithOrdinal("/")) {
			//$NON-NLS-1$
			return path;
		}
		return path + "/";
		//$NON-NLS-1$
	}

	/*
	 * Check if this sub repo is the ancestor of given sub repo.
	 *
	 * @param that
	 *            non null
	 * @return true if this sub repo is the ancestor of given sub repo.
	 */
	public virtual bool IsAncestorOf(RepoProject that) {
		return IsAncestorOf(that.GetPathWithSlash());
	}

	/*
	 * Check if this sub repo is an ancestor of the given path.
	 *
	 * @param thatPath
	 *            path to be checked to see if it is within this repository
	 * @return true if this sub repo is an ancestor of the given path.
	 * @since 4.2
	 */
	public virtual bool IsAncestorOf(string thatPath) {
		return thatPath.StartsWithOrdinal(GetPathWithSlash());
	}

	public override bool Equals(object o) {
		if (o is RepoProject) {
			RepoProject that = (RepoProject)o;
			return this.GetPathWithSlash().Equals(that.GetPathWithSlash());
		}
		return false;
	}

	public override int GetHashCode() {
		return this.GetPathWithSlash().GetHashCode();
	}

	public virtual int CompareTo(RepoProject that) {
		return this.GetPathWithSlash().CompareToOrdinal(that.GetPathWithSlash());
	}
}
