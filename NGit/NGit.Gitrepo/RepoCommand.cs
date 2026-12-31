/*
 * Copyright (C) 2014, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Gitrepo;

using Sharpen;
using Constants = NGit.Constants;
using FileUtils = NGit.Util.FileUtils;
using Git = NGit.Api.Git;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IProgressMonitor = NGit.IProgressMonitor;
using IRef = NGit.IRef;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using RefDatabase = NGit.RefDatabase;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using RevCommit = NGit.Revwalk.RevCommit;
using TreeWalk = NGit.Treewalk.TreeWalk;

/// <summary>
/// A class used to execute a repo command.
///
/// This will parse a repo XML manifest, convert it into .gitmodules file and the
/// repository config file.
///
/// If called against a bare repository, it will replace all the existing content
/// of the repository with the contents populated from the manifest.
///
/// repo manifest allows projects overlapping, e.g. one project's manifestPath is
/// &quot;foo&quot; and another project's manifestPath is &quot;foo/bar&quot;. This won't
/// work in git submodule, so we'll skip all the sub projects
/// (&quot;foo/bar&quot; in the example) while converting.
/// </summary>
/// <seealso href="https://gerrit.googlesource.com/git-repo/"/>
public class RepoCommand : global::NGit.Api.GitCommand<RevCommit> {
	private string manifestPath;

	private string baseUri;

	private URI targetUri;

	private string groupsParam;

	private string branch;

	private string targetBranch = Constants.Head;

	private PersonIdent author;

	private RepoCommand.IRemoteReader callback;

	private InputStream inputStream;

	private ManifestParser.IIncludedFileReader includedReader;

	private BareSuperprojectWriter.BareWriterConfig bareWriterConfig = BareSuperprojectWriter.BareWriterConfig.GetDefault();

	private IProgressMonitor monitor;

	private readonly List<BareSuperprojectWriter.ExtraContent> extraContents = new ArrayList<BareSuperprojectWriter.ExtraContent>();

	/// <summary>
	/// A callback to get ref sha1 of a repository from its uri.
	///
	/// We provided a default implementation <see cref="RepoCommand.DefaultRemoteReader"/> to
	/// use ls-remote command to read the sha1 from the repository and clone the
	/// repository to read the file. Callers may have their own quicker
	/// implementation.
	/// </summary>
	[Sharpen.JavaName("RemoteReader")]
	public interface IRemoteReader {
		/// <summary>Read a remote ref sha1.</summary>
		/// <param name="uri">The URI of the remote repository</param>
		/// <param name="ref">
		/// Name of the ref to lookup. May be a short-hand form, e.g.
		///            "master" which is automatically expanded to
		///            "refs/heads/master" if "refs/heads/master" already exists.
		/// </param>
		/// <returns>
		/// the sha1 of the remote repository, or null if the ref does
		///         not exist.
		/// </returns>
		/// <exception cref="GitAPIException">a JGit API exception</exception>
		ObjectId Sha1(string uri, string @ref);

		/// <summary>
		/// Read contents and mode (i.e. permissions) of the file from a remote
		/// repository.
		/// </summary>
		/// <param name="uri">The URI of the remote repository</param>
		/// <param name="ref">
		/// Name of the ref to lookup. May be a short-hand form, e.g.
		///            "master" which is automatically expanded to
		///            "refs/heads/master" if "refs/heads/master" already exists.
		/// </param>
		/// <param name="path">The relative path (inside the repo) to the file to read</param>
		/// <returns>
		/// The contents and file mode of the file in the given
		///         repository and branch. Never null.
		/// </returns>
		/// <exception cref="GitAPIException">
		/// If the ref have an invalid or ambiguous name, or it does
		///             not exist in the repository,
		/// </exception>
		/// <exception cref="System.IO.IOException">If the object does not exist or is too large</exception>
		RepoCommand.RemoteFile ReadFileWithMode(string uri, string @ref, string path);
	}

	/// <summary>
	/// Read-only view of contents and file mode (i.e. permissions) for a file in
	/// a remote repository.
	/// </summary>
	public sealed class RemoteFile {
		internal readonly byte[] contents;

		internal readonly global::NGit.FileMode fileMode;

		/// <param name="contents">Raw contents of the file.</param>
		/// <param name="fileMode">Git file mode for this file (e.g. executable or regular)</param>
		public RemoteFile(byte[] contents, global::NGit.FileMode fileMode) {
			this.contents = Objects.RequireNonNull<byte[]>(contents);
			this.fileMode = Objects.RequireNonNull<global::NGit.FileMode>(fileMode);
		}

		/// <summary>Contents of the file.</summary>
		/// <value>Raw contents of the file. Do not modify it.</value>
		/// <remarks>
		/// Callers who receive this reference must not modify its contents (as
		/// it can point to internal cached data).
		/// </remarks>
		public byte[] Contents => contents;

		/// <summary>Get file mode</summary>
		/// <value>Git file mode for this file (e.g. executable or regular)</value>
		public global::NGit.FileMode FileMode => fileMode;
	}

	/// <summary>A default implementation of <see cref="RepoCommand.IRemoteReader"/> callback.</summary>
	public class DefaultRemoteReader : RepoCommand.IRemoteReader {
		public virtual ObjectId Sha1(string uri, string @ref) {
			Map<string, IRef> map = Git.LsRemoteRepository().SetRemote(uri).CallAsMap();
			IRef r = RefDatabase.FindRef(map, @ref);
			return r != null ? r.ObjectId : null;
		}

		public virtual RepoCommand.RemoteFile ReadFileWithMode(string uri, string @ref, string path) {
			File dir = FileUtils.CreateTempDir("jgit_", ".git", null);
			//$NON-NLS-1$ //$NON-NLS-2$
			try {
				using (Git git = Git.CloneRepository().SetBare(true).SetDirectory(dir).SetURI(uri).Call())
				{
					global::NGit.Repository repo = git.Repository;
					ObjectId refCommitId = Sha1(uri, @ref);
					if (refCommitId == null) {
						throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().refNotResolved, @ref));
					}
					RevCommit commit = repo.ParseCommit(refCommitId);
					TreeWalk tw = TreeWalk.ForPath(repo, path, commit.Tree);
					// TODO(ifrade): Cope better with big files (e.g. using
					// InputStream instead of byte[])
					return new RepoCommand.RemoteFile(tw.ObjectReader.Open(tw.GetObjectId(0)).GetCachedBytes(Integer.MAX_VALUE), tw.GetFileMode(0));
				}
			}
			finally {
				FileUtils.Delete(dir, FileUtils.Recursive);
			}
		}
	}

	internal class ManifestErrorException : GitAPIException {
		internal ManifestErrorException(System.Exception cause) : base(RepoText.Get().invalidManifest + " " + cause.Message, cause) {
			//$NON-NLS-1$
		}
	}

	internal class RemoteUnavailableException : GitAPIException {
		internal RemoteUnavailableException(string uri) : base(MessageFormat.Format(RepoText.Get().errorRemoteUnavailable, uri)) {
		}
	}

	/// <summary>Constructor for RepoCommand</summary>
	/// <param name="repo">the <see cref="global::NGit.Repository"/></param>
	public RepoCommand(global::NGit.Repository repo) : base(repo) {
	}

	/// <summary>Set path to the manifest XML file.</summary>
	/// <param name="path">(with <c>/</c> as separator)</param>
	/// <returns>this command</returns>
	/// <remarks>Calling <see cref="RepoCommand.SetInputStream"/> will ignore the path set here.</remarks>
	public virtual RepoCommand SetPath(string path) {
		this.manifestPath = path;
		return this;
	}

	/// <summary>Set the input stream to the manifest XML.</summary>
	/// <param name="inputStream">a <c>java.io.InputStream</c> object.</param>
	/// <returns>this command</returns>
	/// <remarks>
	/// Setting inputStream will ignore the path set. It will be closed in
	/// <c>call</c>.
	/// </remarks>
	public virtual RepoCommand SetInputStream(InputStream inputStream) {
		this.inputStream = inputStream;
		return this;
	}

	/// <summary>
	/// Set base URI of the paths inside the XML. This is typically the name of
	/// the directory holding the manifest repository, eg. for
	/// https://android.googlesource.com/platform/manifest, this should be
	/// /platform (if you would run this on android.googlesource.com) or
	/// https://android.googlesource.com/platform elsewhere.
	/// </summary>
	/// <param name="uri">the base URI</param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetURI(string uri) {
		this.baseUri = uri;
		return this;
	}

	/// <summary>
	/// Set the URI of the superproject (this repository), so the .gitmodules
	/// file can specify the submodule URLs relative to the superproject.
	/// </summary>
	/// <param name="uri">the URI of the repository holding the superproject.</param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetTargetURI(string uri) {
		// The repo name is interpreted as a directory, for example
		// Gerrit (http://gerrit.googlesource.com/gerrit) has a
		// .gitmodules referencing ../plugins/hooks, which is
		// on http://gerrit.googlesource.com/plugins/hooks,
		this.targetUri = URI.Create(uri + "/");
		//$NON-NLS-1$
		return this;
	}

	/// <summary>Set groups to sync</summary>
	/// <param name="groups">groups separated by comma, examples: default|all|G1,-G2,-G3</param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetGroups(string groups) {
		this.groupsParam = groups;
		return this;
	}

	/// <summary>Set default branch.</summary>
	/// <param name="branch">a branch name</param>
	/// <returns>this command</returns>
	/// <remarks>
	/// This is generally the name of the branch the manifest file was in. If
	/// there's no default revision (branch) specified in manifest and no
	/// revision specified in project, this branch will be used.
	/// </remarks>
	public virtual RepoCommand SetBranch(string branch) {
		this.branch = branch;
		return this;
	}

	/// <summary>Set target branch.</summary>
	/// <param name="branch">branch name</param>
	/// <returns>this command</returns>
	/// <remarks>
	/// <para>
	/// This is the target branch of the super project to be updated. If not set,
	/// default is HEAD.
	/// </para><para>
	/// For non-bare repositories, HEAD will always be used and this will be
	/// ignored.</para>
	/// </remarks>
	public virtual RepoCommand SetTargetBranch(string branch) {
		this.targetBranch = Constants.RHeads + branch;
		return this;
	}

	/// <summary>Set whether the branch name should be recorded in .gitmodules.</summary>
	/// <param name="enable">Whether to record the branch name</param>
	/// <returns>this command</returns>
	/// <remarks>
	/// <para>
	/// Submodule entries in .gitmodules can include a "branch" field
	/// to indicate what remote branch each submodule tracks.
	/// </para><para>
	/// That field is used by "git submodule update --remote" to update
	/// to the tip of the tracked branch when asked and by Gerrit to
	/// update the superproject when a change on that branch is merged.
	/// </para><para>
	/// Subprojects that request a specific commit or tag will not have
	/// a branch name recorded.
	/// </para><para>
	/// Not implemented for non-bare repositories.</para>
	/// </remarks>
	public virtual RepoCommand SetRecordRemoteBranch(bool enable) {
		this.bareWriterConfig.recordRemoteBranch = enable;
		return this;
	}

	/// <summary>
	/// Set whether the labels field should be recorded as a label in
	/// .gitattributes.
	/// </summary>
	/// <param name="enable">Whether to record the labels in the .gitattributes</param>
	/// <returns>this command</returns>
	/// <remarks>Not implemented for non-bare repositories.</remarks>
	public virtual RepoCommand SetRecordSubmoduleLabels(bool enable) {
		this.bareWriterConfig.recordSubmoduleLabels = enable;
		return this;
	}

	/// <summary>
	/// Set whether the clone-depth field should be recorded as a shallow
	/// recommendation in .gitmodules.
	/// </summary>
	/// <param name="enable">Whether to record the shallow recommendation.</param>
	/// <returns>this command</returns>
	/// <remarks>Not implemented for non-bare repositories.</remarks>
	public virtual RepoCommand SetRecommendShallow(bool enable) {
		this.bareWriterConfig.recordShallowSubmodules = enable;
		return this;
	}

	/// <summary>
	/// The progress monitor associated with the clone operation. By default,
	/// this is set to <c>NullProgressMonitor</c>
	/// </summary>
	/// <seealso cref="NullProgressMonitor"/>
	/// <param name="monitor">a <see cref="IProgressMonitor"/></param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetProgressMonitor(IProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/// <summary>Set whether to skip projects whose commits don't exist remotely.</summary>
	/// <param name="ignore">Whether to ignore the remote failures.</param>
	/// <returns>this command</returns>
	/// <remarks>
	/// <para>
	/// When set to true, we'll just skip the manifest entry and continue
	/// on to the next one.
	/// </para><para>
	/// When set to false (default), we'll throw an error when remote
	/// failures occur.
	/// </para><para>
	/// Not implemented for non-bare repositories.</para>
	/// </remarks>
	public virtual RepoCommand SetIgnoreRemoteFailures(bool ignore) {
		this.bareWriterConfig.ignoreRemoteFailures = ignore;
		return this;
	}

	/// <summary>Set the author/committer for the bare repository commit.</summary>
	/// <param name="author">the author's <see cref="PersonIdent"/></param>
	/// <returns>this command</returns>
	/// <remarks>
	/// For non-bare repositories, the current user will be used and this will be
	/// ignored.
	/// </remarks>
	public virtual RepoCommand SetAuthor(PersonIdent author) {
		this.author = author;
		return this;
	}

	/// <summary>
	/// Set the GetHeadFromUri callback.
	///
	/// This is only used in bare repositories.
	/// </summary>
	/// <param name="callback">
	/// a <see cref="RepoCommand.IRemoteReader"/>
	///            object.
	/// </param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetRemoteReader(RepoCommand.IRemoteReader callback) {
		this.callback = callback;
		return this;
	}

	/// <summary>Set the IncludedFileReader callback.</summary>
	/// <param name="reader">
	/// a
	///            <see cref="ManifestParser.IIncludedFileReader"/>
	///            object.
	/// </param>
	/// <returns>this command</returns>
	public virtual RepoCommand SetIncludedFileReader(ManifestParser.IIncludedFileReader reader) {
		this.includedReader = reader;
		return this;
	}

	/// <summary>Create a file with the given content in the destination repository</summary>
	/// <param name="path">where to create the file in the destination repository</param>
	/// <param name="contents">content for the create file</param>
	/// <returns>this command</returns>
	public virtual RepoCommand AddToDestination(string path, string contents) {
		this.extraContents.Add(new BareSuperprojectWriter.ExtraContent(path, contents));
		return this;
	}

	public override RevCommit Call() {
		CheckCallable();
		if (baseUri == null) {
			baseUri = "";
			//$NON-NLS-1$
		}
		if (inputStream == null) {
			if (manifestPath == null || manifestPath.Length == 0) {
				throw new System.ArgumentException(JGitText.Get().pathNotConfigured);
			}
			try {
				inputStream = new FileInputStream(manifestPath);
			}
			catch (System.IO.IOException e) {
				throw new System.ArgumentException(JGitText.Get().pathNotConfigured, e);
			}
		}
		List<RepoProject> filteredProjects;
		try {
			ManifestParser parser = new ManifestParser(includedReader, manifestPath, branch, baseUri, groupsParam, repo);
			parser.Read(inputStream);
			filteredProjects = parser.FilteredProjects;
		}
		catch (System.IO.IOException e) {
			throw new RepoCommand.ManifestErrorException(e);
		}
		finally {
			try {
				inputStream.Close();
			}
			catch (System.IO.IOException e) {
				// Just ignore it, it's not important.
			}
		}
		if (repo.IsBare) {
			List<RepoProject> renamedProjects = RenameProjects(filteredProjects);
			BareSuperprojectWriter writer = new BareSuperprojectWriter(repo, targetUri, targetBranch, author == null ? new PersonIdent(repo) : author, callback == null ? new RepoCommand.DefaultRemoteReader() : callback, bareWriterConfig, extraContents);
			return writer.Write(renamedProjects);
		}
		RegularSuperprojectWriter writer_1 = new RegularSuperprojectWriter(repo, monitor);
		return writer_1.Write(filteredProjects);
	}

	/// <summary>Rename the projects if there's a conflict when converted to submodules.</summary>
	/// <param name="projects">parsed projects</param>
	/// <returns>projects that are renamed if necessary</returns>
	private List<RepoProject> RenameProjects(List<RepoProject> projects) {
		Map<string, List<RepoProject>> m = new TreeMap<string, List<RepoProject>>();
		foreach (RepoProject proj in projects) {
			List<RepoProject> l = m.Get(proj.Name);
			if (l == null) {
				l = new ArrayList<RepoProject>();
				m.Put(proj.Name, l);
			}
			l.Add(proj);
		}
		List<RepoProject> ret = new ArrayList<RepoProject>();
		foreach (List<RepoProject> ps in m.Values()) {
			bool nameConflict = ps.Size() != 1;
			foreach (RepoProject proj in ps) {
				string name = proj.Name;
				if (nameConflict) {
					name += Slash + proj.Path;
				}
				RepoProject p = new RepoProject(name, proj.Path, proj.Revision, null, proj.Groups, proj.RecommendShallow);
				p.SetUrl(proj.Url);
				p.AddCopyFiles(proj.CopyFiles);
				p.AddLinkFiles(proj.LinkFiles);
				p.Upstream = proj.Upstream;
				p.Review = proj.Review;
				ret.Add(p);
			}
		}
		return ret;
	}

	/*
	 * Assume we are document "a/b/index.html", what should we put in a href to get to "a/" ?
	 * Returns the child if either base or child is not a bare path. This provides a missing feature in
	 * java.net.URI (see http://bugs.java.com/view_bug.do?bug_id=6226081).
	 */
	[Sharpen.JavaName("SLASH")] private const string Slash = "/";

	//$NON-NLS-1$
	internal static URI Relativize(URI current, URI target) {
		if (!Objects.Equals(current.GetHost(), target.GetHost())) {
			return target;
		}
		string cur = current.Normalize().GetPath();
		string dest = target.Normalize().GetPath();
		// TODO(hanwen): maybe (absolute, relative) should throw an exception.
		if (cur.StartsWithOrdinal(Slash) != dest.StartsWithOrdinal(Slash)) {
			return target;
		}
		while (cur.StartsWithOrdinal(Slash)) {
			cur = cur.Substring(1);
		}
		while (dest.StartsWithOrdinal(Slash)) {
			dest = dest.Substring(1);
		}
		if (cur.IndexOfOrdinal('/') == -1 || dest.IndexOfOrdinal('/') == -1) {
			// Avoid having to special-casing in the next two ifs.
			string prefix = "prefix/";
			//$NON-NLS-1$
			cur = prefix + cur;
			dest = prefix + dest;
		}
		if (!cur.EndsWithOrdinal(Slash)) {
			// The current file doesn't matter.
			int lastSlash = cur.LastIndexOfOrdinal('/');
			cur = cur.SubstringTo(0, lastSlash);
		}
		string destFile = "";
		//$NON-NLS-1$
		if (!dest.EndsWithOrdinal(Slash)) {
			// We always have to provide the destination file.
			int lastSlash = dest.LastIndexOfOrdinal('/');
			destFile = dest.SubstringTo(lastSlash + 1, dest.Length);
			dest = dest.SubstringTo(0, dest.LastIndexOfOrdinal('/'));
		}
		string[] cs = cur.SplitRegex(Slash);
		string[] ds = dest.SplitRegex(Slash);
		int common = 0;
		while (common < cs.Length && common < ds.Length && cs[common].Equals(ds[common])) {
			common++;
		}
		StringJoiner j = new StringJoiner(Strings.Chars(Slash));
		for (int i = common; i < cs.Length; i++) {
			j.Add(Strings.Chars(".."));
			//$NON-NLS-1$
		}
		for (int i = common; i < ds.Length; i++) {
			j.Add(Strings.Chars(ds[i]));
		}
		j.Add(Strings.Chars(destFile));
		return URI.Create(j.ToString());
	}
}
