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
using FileMode = NGit.FileMode;
using FileUtils = NGit.Util.FileUtils;
using Git = NGit.Api.Git;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using InvalidRefNameException = NGit.Api.Errors.InvalidRefNameException;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using PersonIdent = NGit.PersonIdent;
using ProgressMonitor = NGit.ProgressMonitor;
using Ref = NGit.Ref;
using RefDatabase = NGit.RefDatabase;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * A class used to execute a repo command.
 *
 * This will parse a repo XML manifest, convert it into .gitmodules file and the
 * repository config file.
 *
 * If called against a bare repository, it will replace all the existing content
 * of the repository with the contents populated from the manifest.
 *
 * repo manifest allows projects overlapping, e.g. one project's manifestPath is
 * &quot;foo&quot; and another project's manifestPath is &quot;foo/bar&quot;. This won't
 * work in git submodule, so we'll skip all the sub projects
 * (&quot;foo/bar&quot; in the example) while converting.
 *
 * @see <a href="https://gerrit.googlesource.com/git-repo/">git-repo project page</a>
 * @since 3.4
 */
public class RepoCommand : global::NGit.Api.GitCommand<RevCommit> {
	private string manifestPath;

	private string baseUri;

	private URI targetUri;

	private string groupsParam;

	private string branch;

	private string targetBranch = Constants.HEAD;

	private PersonIdent author;

	private RepoCommand.RemoteReader callback;

	private InputStream inputStream;

	private ManifestParser.IncludedFileReader includedReader;

	private BareSuperprojectWriter.BareWriterConfig bareWriterConfig = BareSuperprojectWriter.BareWriterConfig.GetDefault();

	private ProgressMonitor monitor;

	private readonly List<BareSuperprojectWriter.ExtraContent> extraContents = new ArrayList<BareSuperprojectWriter.ExtraContent>();

	/*
	 * A callback to get ref sha1 of a repository from its uri.
	 *
	 * We provided a default implementation {@link DefaultRemoteReader} to
	 * use ls-remote command to read the sha1 from the repository and clone the
	 * repository to read the file. Callers may have their own quicker
	 * implementation.
	 *
	 * @since 3.4
	 */
	public interface RemoteReader {
		/*
		 * Read a remote ref sha1.
		 *
		 * @param uri
		 *            The URI of the remote repository
		 * @param ref
		 *            Name of the ref to lookup. May be a short-hand form, e.g.
		 *            "master" which is automatically expanded to
		 *            "refs/heads/master" if "refs/heads/master" already exists.
		 * @return the sha1 of the remote repository, or null if the ref does
		 *         not exist.
		 * @throws GitAPIException
		 *             a JGit API exception
		 */
		ObjectId Sha1(string uri, string @ref);

		/*
		 * Read contents and mode (i.e. permissions) of the file from a remote
		 * repository.
		 *
		 * @param uri
		 *            The URI of the remote repository
		 * @param ref
		 *            Name of the ref to lookup. May be a short-hand form, e.g.
		 *            "master" which is automatically expanded to
		 *            "refs/heads/master" if "refs/heads/master" already exists.
		 * @param path
		 *            The relative path (inside the repo) to the file to read
		 * @return The contents and file mode of the file in the given
		 *         repository and branch. Never null.
		 * @throws GitAPIException
		 *             If the ref have an invalid or ambiguous name, or it does
		 *             not exist in the repository,
		 * @throws IOException
		 *             If the object does not exist or is too large
		 * @since 5.2
		 */
		RepoCommand.RemoteFile ReadFileWithMode(string uri, string @ref, string path);
	}

	/*
	 * Read-only view of contents and file mode (i.e. permissions) for a file in
	 * a remote repository.
	 *
	 * @since 5.2
	 */
	public sealed class RemoteFile {
		internal readonly byte[] contents;

		internal readonly FileMode fileMode;

		/*
		 * @param contents
		 *            Raw contents of the file.
		 * @param fileMode
		 *            Git file mode for this file (e.g. executable or regular)
		 */
		public RemoteFile(byte[] contents, FileMode fileMode) {
			this.contents = Objects.RequireNonNull<byte[]>(contents);
			this.fileMode = Objects.RequireNonNull<FileMode>(fileMode);
		}

		/*
		 * Contents of the file.
		 * <p>
		 * Callers who receive this reference must not modify its contents (as
		 * it can point to internal cached data).
		 *
		 * @return Raw contents of the file. Do not modify it.
		 */
		public byte[] GetContents() {
			return contents;
		}

		/*
		 * Get file mode
		 *
		 * @return Git file mode for this file (e.g. executable or regular)
		 */
		public FileMode GetFileMode() {
			return fileMode;
		}
	}

	/* A default implementation of {@link RemoteReader} callback. */
	public class DefaultRemoteReader : RepoCommand.RemoteReader {
		public virtual ObjectId Sha1(string uri, string @ref) {
			Map<string, Ref> map = Git.LsRemoteRepository().SetRemote(uri).CallAsMap();
			Ref r = RefDatabase.FindRef(map, @ref);
			return r != null ? r.GetObjectId() : null;
		}

		public virtual RepoCommand.RemoteFile ReadFileWithMode(string uri, string @ref, string path) {
			File dir = FileUtils.CreateTempDir("jgit_", ".git", null);
			//$NON-NLS-1$ //$NON-NLS-2$
			try {
				using (Git git = Git.CloneRepository().SetBare(true).SetDirectory(dir).SetURI(uri).Call())
				{
					Repository repo = git.GetRepository();
					ObjectId refCommitId = Sha1(uri, @ref);
					if (refCommitId == null) {
						throw new InvalidRefNameException(MessageFormat.Format(JGitText.Get().refNotResolved, @ref));
					}
					RevCommit commit = repo.ParseCommit(refCommitId);
					TreeWalk tw = TreeWalk.ForPath(repo, path, commit.GetTree());
					// TODO(ifrade): Cope better with big files (e.g. using
					// InputStream instead of byte[])
					return new RepoCommand.RemoteFile(tw.GetObjectReader().Open(tw.GetObjectId(0)).GetCachedBytes(Integer.MAX_VALUE), tw.GetFileMode(0));
				}
			}
			finally {
				FileUtils.Delete(dir, FileUtils.RECURSIVE);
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

	/*
	 * Constructor for RepoCommand
	 *
	 * @param repo
	 *            the {@link org.eclipse.jgit.lib.Repository}
	 */
	public RepoCommand(Repository repo) : base(repo) {
	}

	/*
	 * Set path to the manifest XML file.
	 * <p>
	 * Calling {@link #setInputStream} will ignore the path set here.
	 *
	 * @param path
	 *            (with <code>/</code> as separator)
	 * @return this command
	 */
	public virtual RepoCommand SetPath(string path) {
		this.manifestPath = path;
		return this;
	}

	/*
	 * Set the input stream to the manifest XML.
	 * <p>
	 * Setting inputStream will ignore the path set. It will be closed in
	 * {@link #call}.
	 *
	 * @param inputStream a {@link java.io.InputStream} object.
	 * @return this command
	 * @since 3.5
	 */
	public virtual RepoCommand SetInputStream(InputStream inputStream) {
		this.inputStream = inputStream;
		return this;
	}

	/*
	 * Set base URI of the paths inside the XML. This is typically the name of
	 * the directory holding the manifest repository, eg. for
	 * https://android.googlesource.com/platform/manifest, this should be
	 * /platform (if you would run this on android.googlesource.com) or
	 * https://android.googlesource.com/platform elsewhere.
	 *
	 * @param uri
	 *            the base URI
	 * @return this command
	 */
	public virtual RepoCommand SetURI(string uri) {
		this.baseUri = uri;
		return this;
	}

	/*
	 * Set the URI of the superproject (this repository), so the .gitmodules
	 * file can specify the submodule URLs relative to the superproject.
	 *
	 * @param uri
	 *            the URI of the repository holding the superproject.
	 * @return this command
	 * @since 4.8
	 */
	public virtual RepoCommand SetTargetURI(string uri) {
		// The repo name is interpreted as a directory, for example
		// Gerrit (http://gerrit.googlesource.com/gerrit) has a
		// .gitmodules referencing ../plugins/hooks, which is
		// on http://gerrit.googlesource.com/plugins/hooks,
		this.targetUri = URI.Create(uri + "/");
		//$NON-NLS-1$
		return this;
	}

	/*
	 * Set groups to sync
	 *
	 * @param groups groups separated by comma, examples: default|all|G1,-G2,-G3
	 * @return this command
	 */
	public virtual RepoCommand SetGroups(string groups) {
		this.groupsParam = groups;
		return this;
	}

	/*
	 * Set default branch.
	 * <p>
	 * This is generally the name of the branch the manifest file was in. If
	 * there's no default revision (branch) specified in manifest and no
	 * revision specified in project, this branch will be used.
	 *
	 * @param branch
	 *            a branch name
	 * @return this command
	 */
	public virtual RepoCommand SetBranch(string branch) {
		this.branch = branch;
		return this;
	}

	/*
	 * Set target branch.
	 * <p>
	 * This is the target branch of the super project to be updated. If not set,
	 * default is HEAD.
	 * <p>
	 * For non-bare repositories, HEAD will always be used and this will be
	 * ignored.
	 *
	 * @param branch
	 *            branch name
	 * @return this command
	 * @since 4.1
	 */
	public virtual RepoCommand SetTargetBranch(string branch) {
		this.targetBranch = Constants.R_HEADS + branch;
		return this;
	}

	/*
	 * Set whether the branch name should be recorded in .gitmodules.
	 * <p>
	 * Submodule entries in .gitmodules can include a "branch" field
	 * to indicate what remote branch each submodule tracks.
	 * <p>
	 * That field is used by "git submodule update --remote" to update
	 * to the tip of the tracked branch when asked and by Gerrit to
	 * update the superproject when a change on that branch is merged.
	 * <p>
	 * Subprojects that request a specific commit or tag will not have
	 * a branch name recorded.
	 * <p>
	 * Not implemented for non-bare repositories.
	 *
	 * @param enable Whether to record the branch name
	 * @return this command
	 * @since 4.2
	 */
	public virtual RepoCommand SetRecordRemoteBranch(bool enable) {
		this.bareWriterConfig.recordRemoteBranch = enable;
		return this;
	}

	/*
	 * Set whether the labels field should be recorded as a label in
	 * .gitattributes.
	 * <p>
	 * Not implemented for non-bare repositories.
	 *
	 * @param enable Whether to record the labels in the .gitattributes
	 * @return this command
	 * @since 4.4
	 */
	public virtual RepoCommand SetRecordSubmoduleLabels(bool enable) {
		this.bareWriterConfig.recordSubmoduleLabels = enable;
		return this;
	}

	/*
	 * Set whether the clone-depth field should be recorded as a shallow
	 * recommendation in .gitmodules.
	 * <p>
	 * Not implemented for non-bare repositories.
	 *
	 * @param enable Whether to record the shallow recommendation.
	 * @return this command
	 * @since 4.4
	 */
	public virtual RepoCommand SetRecommendShallow(bool enable) {
		this.bareWriterConfig.recordShallowSubmodules = enable;
		return this;
	}

	/*
	 * The progress monitor associated with the clone operation. By default,
	 * this is set to <code>NullProgressMonitor</code>
	 *
	 * @see org.eclipse.jgit.lib.NullProgressMonitor
	 * @param monitor
	 *            a {@link org.eclipse.jgit.lib.ProgressMonitor}
	 * @return this command
	 */
	public virtual RepoCommand SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/*
	 * Set whether to skip projects whose commits don't exist remotely.
	 * <p>
	 * When set to true, we'll just skip the manifest entry and continue
	 * on to the next one.
	 * <p>
	 * When set to false (default), we'll throw an error when remote
	 * failures occur.
	 * <p>
	 * Not implemented for non-bare repositories.
	 *
	 * @param ignore Whether to ignore the remote failures.
	 * @return this command
	 * @since 4.3
	 */
	public virtual RepoCommand SetIgnoreRemoteFailures(bool ignore) {
		this.bareWriterConfig.ignoreRemoteFailures = ignore;
		return this;
	}

	/*
	 * Set the author/committer for the bare repository commit.
	 * <p>
	 * For non-bare repositories, the current user will be used and this will be
	 * ignored.
	 *
	 * @param author
	 *            the author's {@link org.eclipse.jgit.lib.PersonIdent}
	 * @return this command
	 */
	public virtual RepoCommand SetAuthor(PersonIdent author) {
		this.author = author;
		return this;
	}

	/*
	 * Set the GetHeadFromUri callback.
	 *
	 * This is only used in bare repositories.
	 *
	 * @param callback
	 *            a {@link org.eclipse.jgit.gitrepo.RepoCommand.RemoteReader}
	 *            object.
	 * @return this command
	 */
	public virtual RepoCommand SetRemoteReader(RepoCommand.RemoteReader callback) {
		this.callback = callback;
		return this;
	}

	/*
	 * Set the IncludedFileReader callback.
	 *
	 * @param reader
	 *            a
	 *            {@link org.eclipse.jgit.gitrepo.ManifestParser.IncludedFileReader}
	 *            object.
	 * @return this command
	 * @since 4.0
	 */
	public virtual RepoCommand SetIncludedFileReader(ManifestParser.IncludedFileReader reader) {
		this.includedReader = reader;
		return this;
	}

	/*
	 * Create a file with the given content in the destination repository
	 *
	 * @param path
	 *            where to create the file in the destination repository
	 * @param contents
	 *            content for the create file
	 * @return this command
	 *
	 * @since 6.1
	 */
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
			filteredProjects = parser.GetFilteredProjects();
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
		if (repo.IsBare()) {
			List<RepoProject> renamedProjects = RenameProjects(filteredProjects);
			BareSuperprojectWriter writer = new BareSuperprojectWriter(repo, targetUri, targetBranch, author == null ? new PersonIdent(repo) : author, callback == null ? new RepoCommand.DefaultRemoteReader() : callback, bareWriterConfig, extraContents);
			return writer.Write(renamedProjects);
		}
		RegularSuperprojectWriter writer_1 = new RegularSuperprojectWriter(repo, monitor);
		return writer_1.Write(filteredProjects);
	}

	/*
	 * Rename the projects if there's a conflict when converted to submodules.
	 *
	 * @param projects
	 *            parsed projects
	 * @return projects that are renamed if necessary
	 */
	private List<RepoProject> RenameProjects(List<RepoProject> projects) {
		Map<string, List<RepoProject>> m = new TreeMap<string, List<RepoProject>>();
		foreach (RepoProject proj in projects) {
			List<RepoProject> l = m.Get(proj.GetName());
			if (l == null) {
				l = new ArrayList<RepoProject>();
				m.Put(proj.GetName(), l);
			}
			l.Add(proj);
		}
		List<RepoProject> ret = new ArrayList<RepoProject>();
		foreach (List<RepoProject> ps in m.Values()) {
			bool nameConflict = ps.Size() != 1;
			foreach (RepoProject proj in ps) {
				string name = proj.GetName();
				if (nameConflict) {
					name += SLASH + proj.GetPath();
				}
				RepoProject p = new RepoProject(name, proj.GetPath(), proj.GetRevision(), null, proj.GetGroups(), proj.GetRecommendShallow());
				p.SetUrl(proj.GetUrl());
				p.AddCopyFiles(proj.GetCopyFiles());
				p.AddLinkFiles(proj.GetLinkFiles());
				p.SetUpstream(proj.GetUpstream());
				p.SetReview(proj.GetReview());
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
	private const string SLASH = "/";

	//$NON-NLS-1$
	internal static URI Relativize(URI current, URI target) {
		if (!Objects.Equals(current.GetHost(), target.GetHost())) {
			return target;
		}
		string cur = current.Normalize().GetPath();
		string dest = target.Normalize().GetPath();
		// TODO(hanwen): maybe (absolute, relative) should throw an exception.
		if (cur.StartsWithOrdinal(SLASH) != dest.StartsWithOrdinal(SLASH)) {
			return target;
		}
		while (cur.StartsWithOrdinal(SLASH)) {
			cur = cur.Substring(1);
		}
		while (dest.StartsWithOrdinal(SLASH)) {
			dest = dest.Substring(1);
		}
		if (cur.IndexOfOrdinal('/') == -1 || dest.IndexOfOrdinal('/') == -1) {
			// Avoid having to special-casing in the next two ifs.
			string prefix = "prefix/";
			//$NON-NLS-1$
			cur = prefix + cur;
			dest = prefix + dest;
		}
		if (!cur.EndsWithOrdinal(SLASH)) {
			// The current file doesn't matter.
			int lastSlash = cur.LastIndexOfOrdinal('/');
			cur = cur.SubstringTo(0, lastSlash);
		}
		string destFile = "";
		//$NON-NLS-1$
		if (!dest.EndsWithOrdinal(SLASH)) {
			// We always have to provide the destination file.
			int lastSlash = dest.LastIndexOfOrdinal('/');
			destFile = dest.SubstringTo(lastSlash + 1, dest.Length);
			dest = dest.SubstringTo(0, dest.LastIndexOfOrdinal('/'));
		}
		string[] cs = cur.SplitRegex(SLASH);
		string[] ds = dest.SplitRegex(SLASH);
		int common = 0;
		while (common < cs.Length && common < ds.Length && cs[common].Equals(ds[common])) {
			common++;
		}
		StringJoiner j = new StringJoiner(Strings.Chars(SLASH));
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
