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
using GitAPIException = NGit.Api.Errors.GitAPIException;
using JGitText = NGit.Internal.JGitText;
using RepoText = NGit.Gitrepo.Internal.RepoText;
using Repository = NGit.Repository;

/// <summary>Repo XML manifest parser.</summary>
/// <seealso href="https://gerrit.googlesource.com/git-repo/"/>
public class ManifestParser : DefaultHandler {
	private readonly string filename;

	private readonly URI baseUrl;

	private readonly string defaultBranch;

	private readonly Repository rootRepo;

	private readonly Map<string, ManifestParser.Remote> remotes;

	private readonly Set<string> plusGroups;

	private readonly Set<string> minusGroups;

	private readonly List<RepoProject> projects;

	private readonly List<RepoProject> filteredProjects;

	private readonly ManifestParser.IIncludedFileReader includedReader;

	private string defaultRemote;

	private string defaultRevision;

	private string defaultReview;

	private int xmlInRead;

	private RepoProject currentProject;

	/// <summary>A callback to read included xml files.</summary>
	[Sharpen.JavaName("IncludedFileReader")]
	public interface IIncludedFileReader {
		/// <summary>Read a file from the same base dir of the manifest xml file.</summary>
		/// <param name="path">The relative path to the file to read</param>
		/// <returns>the <c>InputStream</c> of the file.</returns>
		/// <exception cref="GitAPIException">a JGit API exception</exception>
		/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
		InputStream ReadIncludeFile(string path);
	}

	public sealed class IncludedFileReaderLambda(System.Func<string, InputStream> body) : IIncludedFileReader {
		public InputStream ReadIncludeFile(string a0) {
			return body(a0);
		}
	}

	/// <summary>Constructor for ManifestParser</summary>
	/// <param name="includedReader">
	/// a
	///            <see cref="ManifestParser.IIncludedFileReader"/>
	///            object.
	/// </param>
	/// <param name="filename">a <c>java.lang.String</c> object.</param>
	/// <param name="defaultBranch">a <c>java.lang.String</c> object.</param>
	/// <param name="baseUrl">a <c>java.lang.String</c> object.</param>
	/// <param name="groups">a <c>java.lang.String</c> object.</param>
	/// <param name="rootRepo">a <see cref="Repository"/> object.</param>
	public ManifestParser(ManifestParser.IIncludedFileReader includedReader, string filename, string defaultBranch, string baseUrl, string groups, Repository rootRepo) {
		this.includedReader = includedReader;
		this.filename = filename;
		this.defaultBranch = defaultBranch;
		this.rootRepo = rootRepo;
		this.baseUrl = NormalizeEmptyPath(URI.Create(baseUrl));
		plusGroups = new HashSet<string>();
		minusGroups = new HashSet<string>();
		if (groups == null || groups.Length == 0 || groups.Equals("default")) {
			//$NON-NLS-1$
			// default means "all,-notdefault"
			minusGroups.Add("notdefault");
			//$NON-NLS-1$
		}
		else {
			foreach (string group in groups.SplitRegex(",", -1)) {
				//$NON-NLS-1$
				if (group.IsEmpty()) {
					continue;
				}
				if (group.StartsWithOrdinal("-")) {
					//$NON-NLS-1$
					minusGroups.Add(group.Substring(1));
				}
				else {
					plusGroups.Add(group);
				}
			}
		}
		remotes = new HashMap<string, ManifestParser.Remote>();
		projects = new ArrayList<RepoProject>();
		filteredProjects = new ArrayList<RepoProject>();
	}

	/// <summary>Read the xml file.</summary>
	/// <param name="inputStream">a <c>java.io.InputStream</c> object.</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual void Read(InputStream inputStream) {
		xmlInRead++;
		XMLReader xr;
		try {
			SAXParserFactory spf = SAXParserFactory.NewInstance();
			spf.SetFeature("http://xml.org/sax/features/external-general-entities", false);
			spf.SetFeature("http://xml.org/sax/features/external-parameter-entities", false);
			spf.SetFeature("http://apache.org/xml/features/disallow-doctype-decl", true);
			xr = spf.NewSAXParser().GetXMLReader();
		}
		catch (SAXException e) {
			throw new System.IO.IOException(JGitText.Get().noXMLParserAvailable, e);
		}
		catch (ParserConfigurationException e) {
			throw new System.IO.IOException(JGitText.Get().noXMLParserAvailable, e);
		}
		xr.SetContentHandler(this);
		try {
			xr.Parse(new InputSource(inputStream));
		}
		catch (SAXException e) {
			throw new System.IO.IOException(RepoText.Get().errorParsingManifestFile, e);
		}
	}

	public override void StartElement(string uri, string localName, string qName, Attributes attributes) {
		if (qName == null) {
			return;
		}
		switch (qName) {
		case "project":
			if (attributes.GetValue("name") == null) {
				throw new SAXException(RepoText.Get().invalidManifest);
			}
			currentProject = new RepoProject(attributes.GetValue("name"), attributes.GetValue("path"), attributes.GetValue("revision"), attributes.GetValue("remote"), attributes.GetValue("groups"));
			currentProject.RecommendShallow = attributes.GetValue("clone-depth");
			currentProject.Upstream = attributes.GetValue("upstream");
			currentProject.DestBranch = attributes.GetValue("dest-branch");
			break;
		case "remote":
			string alias = attributes.GetValue("alias");
			string fetch = attributes.GetValue("fetch");
			string revision = attributes.GetValue("revision");
			string review = attributes.GetValue("review");
			ManifestParser.Remote remote = new ManifestParser.Remote(fetch, revision, review);
			remotes.Put(attributes.GetValue("name"), remote);
			if (alias != null) {
				remotes.Put(alias, remote);
			}
			break;
		case "default":
			defaultRemote = attributes.GetValue("remote");
			defaultRevision = attributes.GetValue("revision");
			defaultReview = attributes.GetValue("review");
			break;
		case "copyfile":
			if (currentProject == null) {
				throw new SAXException(RepoText.Get().invalidManifest);
			}
			currentProject.AddCopyFile(new RepoProject.CopyFile(rootRepo, currentProject.Path, attributes.GetValue("src"), attributes.GetValue("dest")));
			break;
		case "linkfile":
			if (currentProject == null) {
				throw new SAXException(RepoText.Get().invalidManifest);
			}
			currentProject.AddLinkFile(new RepoProject.LinkFile(rootRepo, currentProject.Path, attributes.GetValue("src"), attributes.GetValue("dest")));
			break;
		case "include":
			string name = attributes.GetValue("name");
			AssertIncludeWithinManifestDir(name);
			if (includedReader != null) {
				try {
					using (InputStream @is = includedReader.ReadIncludeFile(name))
					{
						if (@is == null) {
							throw new SAXException(RepoText.Get().errorIncludeNotImplemented);
						}
						Read(@is);
					}
				}
				catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
					throw new SAXException(MessageFormat.Format(RepoText.Get().errorIncludeFile, name), e);
				}
			}
			else if (filename != null) {
				int index = filename.LastIndexOfOrdinal('/');
				string path = filename.SubstringTo(0, index + 1) + name;
				try {
					using (InputStream @is = new FileInputStream(path))
					{
						Read(@is);
					}
				}
				catch (System.IO.IOException e) {
					throw new SAXException(MessageFormat.Format(RepoText.Get().errorIncludeFile, path), e);
				}
			}
			break;
		case "remove-project":
			{
				string name2 = attributes.GetValue("name");
				projects.RemoveIf(new PredicateLambda<RepoProject>((p) => p.Name.Equals(name2)));
				break;
			}
		default:
			break;
		}
	}

	private static void AssertIncludeWithinManifestDir(string name) {
		if (name == null || name.IsEmpty() || name.StartsWithOrdinal("/") || Path.Of(name).IsAbsolute()) {
			throw new SAXException(MessageFormat.Format(RepoText.Get().invalidManifestInclude, name));
		}
		foreach (string segment in name.Replace('\\', '/').SplitRegex("/")) {
			//$NON-NLS-1$
			if (segment.Equals("..")) {
				//$NON-NLS-1$
				throw new SAXException(MessageFormat.Format(RepoText.Get().invalidManifestInclude, name));
			}
		}
	}

	public override void EndElement(string uri, string localName, string qName) {
		if ("project".Equals(qName)) {
			//$NON-NLS-1$
			projects.Add(currentProject);
			currentProject = null;
		}
	}

	public override void EndDocument() {
		xmlInRead--;
		if (xmlInRead != 0) {
			return;
		}
		// Only do the following after we finished reading everything.
		Map<string, URI> remoteUrls = new HashMap<string, URI>();
		if (defaultRevision == null && defaultRemote != null) {
			ManifestParser.Remote remote = remotes.Get(defaultRemote);
			if (remote != null) {
				defaultRevision = remote.revision;
			}
			if (defaultRevision == null) {
				defaultRevision = defaultBranch;
			}
		}
		foreach (RepoProject proj in projects) {
			string remote = proj.Remote;
			string revision = defaultRevision;
			if (remote == null) {
				if (defaultRemote == null) {
					if (filename != null) {
						throw new SAXException(MessageFormat.Format(RepoText.Get().errorNoDefaultFilename, filename));
					}
					throw new SAXException(RepoText.Get().errorNoDefault);
				}
				remote = defaultRemote;
			}
			else {
				ManifestParser.Remote r = remotes.Get(remote);
				if (r != null && r.revision != null) {
					revision = r.revision;
				}
			}
			URI remoteUrl = remoteUrls.Get(remote);
			if (remoteUrl == null) {
				string fetch = remotes.Get(remote).fetch;
				if (fetch == null) {
					throw new SAXException(MessageFormat.Format(RepoText.Get().errorNoFetch, remote));
				}
				remoteUrl = NormalizeEmptyPath(baseUrl.Resolve(fetch));
				remoteUrls.Put(remote, remoteUrl);
			}
			proj.SetUrl(remoteUrl.Resolve(proj.Name).ToString()).SetDefaultRevision(revision);
			ManifestParser.Remote r_1 = remotes.Get(remote);
			if (r_1 != null && r_1.review != null) {
				proj.Review = r_1.review;
			}
			else if (defaultReview != null) {
				proj.Review = defaultReview;
			}
		}
		filteredProjects.AddAll(projects);
		RemoveNotInGroup();
		RemoveOverlaps();
	}

	internal static URI NormalizeEmptyPath(URI u) {
		// URI.create("scheme://host").resolve("a/b") => "scheme://hosta/b"
		// That seems like bug https://bugs.openjdk.java.net/browse/JDK-4666701.
		// We workaround this by special casing the empty path case.
		if (u.GetHost() != null && !u.GetHost().IsEmpty() && (u.GetPath() == null || u.GetPath().IsEmpty())) {
			try {
				return new URI(u.GetScheme(), u.GetUserInfo(), u.GetHost(), u.GetPort(), "/", u.GetQuery(), u.GetFragment());
				//$NON-NLS-1$
			}
			catch (URISyntaxException x) {
				throw new System.ArgumentException(x.Message, x);
			}
		}
		return u;
	}

	/// <summary>Getter for projects.</summary>
	/// <value>projects list reference, never null</value>
	public virtual List<RepoProject> Projects => projects;

	/// <summary>Getter for filterdProjects.</summary>
	/// <value>filtered projects list reference, never null</value>
	public virtual List<RepoProject> FilteredProjects => filteredProjects;

	/// <summary>Remove projects that are not in our desired groups.</summary>
	internal virtual void RemoveNotInGroup() {
		Iterator<RepoProject> iter = filteredProjects.Iterator();
		while (iter.HasNext()) {
			if (!InGroups(iter.Next())) {
				iter.Remove();
			}
		}
	}

	/// <summary>Remove projects that sits in a subdirectory of any other project.</summary>
	internal virtual void RemoveOverlaps() {
		Collections.Sort<RepoProject>(filteredProjects);
		Iterator<RepoProject> iter = filteredProjects.Iterator();
		if (!iter.HasNext()) {
			return;
		}
		RepoProject last = iter.Next();
		while (iter.HasNext()) {
			RepoProject p = iter.Next();
			if (last.IsAncestorOf(p)) {
				iter.Remove();
			}
			else {
				last = p;
			}
		}
		RemoveNestedCopyAndLinkfiles();
	}

	private void RemoveNestedCopyAndLinkfiles() {
		foreach (RepoProject proj in filteredProjects) {
			List<RepoProject.CopyFile> copyfiles = new ArrayList<RepoProject.CopyFile>(proj.CopyFiles);
			proj.ClearCopyFiles();
			foreach (RepoProject.CopyFile copyfile in copyfiles) {
				if (!IsNestedReferencefile(copyfile)) {
					proj.AddCopyFile(copyfile);
				}
			}
			List<RepoProject.LinkFile> linkfiles = new ArrayList<RepoProject.LinkFile>(proj.LinkFiles);
			proj.ClearLinkFiles();
			foreach (RepoProject.LinkFile linkfile in linkfiles) {
				if (!IsNestedReferencefile(linkfile)) {
					proj.AddLinkFile(linkfile);
				}
			}
		}
	}

	internal virtual bool InGroups(RepoProject proj) {
		foreach (string group in minusGroups) {
			if (proj.InGroup(group)) {
				// minus groups have highest priority.
				return false;
			}
		}
		if (plusGroups.IsEmpty() || plusGroups.Contains("all")) {
			//$NON-NLS-1$
			// empty plus groups means "all"
			return true;
		}
		foreach (string group in plusGroups) {
			if (proj.InGroup(group)) {
				return true;
			}
		}
		return false;
	}

	private bool IsNestedReferencefile(RepoProject.ReferenceFile referencefile) {
		if (referencefile.dest.IndexOfOrdinal('/') == -1) {
			// If the referencefile is at root level then it won't be nested.
			return false;
		}
		foreach (RepoProject proj in filteredProjects) {
			if (proj.Path.CompareToOrdinal(referencefile.dest) > 0) {
				// Early return as remaining projects can't be ancestor of this
				// referencefile config (filteredProjects is sorted).
				return false;
			}
			if (proj.IsAncestorOf(referencefile.dest)) {
				return true;
			}
		}
		return false;
	}

	internal class Remote {
		internal readonly string fetch;

		internal readonly string revision;

		internal readonly string review;

		internal Remote(string fetch, string revision, string review) {
			this.fetch = fetch;
			this.revision = revision;
			this.review = review;
		}
	}
}
