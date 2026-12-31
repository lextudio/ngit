/*
 * Copyright (C) 2007, Dave Watson <dwatson@mimvista.com>
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2006-2010, Robin Rosenberg <robin.rosenberg@dewire.com>
 * Copyright (C) 2006-2024, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AttributesNode = NGit.Attributes.AttributesNode;
using AttributesNodeProvider = NGit.Attributes.AttributesNodeProvider;
using BaseRepositoryBuilder = NGit.BaseRepositoryBuilder;
using BatchRefUpdate = NGit.BatchRefUpdate;
using ConfigChangedListener = NGit.Events.ConfigChangedListener;
using ConfigChangedListenerLambda = NGit.Events.ConfigChangedListenerLambda;
using ConfigConstants = NGit.ConfigConstants;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using FileRepositoryBuilder = NGit.Storage.File.FileRepositoryBuilder;
using FileUtils = NGit.Util.FileUtils;
using GitAPIException = NGit.Api.Errors.GitAPIException;
using IO = NGit.Util.IO;
using IndexChangedEvent = NGit.Events.IndexChangedEvent;
using IndexChangedListener = NGit.Events.IndexChangedListener;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using NullProgressMonitor = NGit.NullProgressMonitor;
using ObjectId = NGit.ObjectId;
using ProgressMonitor = NGit.ProgressMonitor;
using RawParseUtils = NGit.Util.RawParseUtils;
using ReceiveCommand = NGit.Transport.ReceiveCommand;
using Ref = NGit.Ref;
using RefStorageFormat = NGit.RefStorageFormat;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/// <summary>
/// Represents a Git repository. A repository holds all objects and refs used for
/// managing source code (could by any type of file, but source code is what
/// SCM's are typically used for).
///
/// In Git terms all data is stored in GIT_DIR, typically a directory called
/// .git. A work tree is maintained unless the repository is a bare repository.
/// Typically the .git directory is located at the root of the work dir.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>GIT_DIR
/// 	<list type="bullet">
/// 		<item><description>objects/ - objects</description></item>
/// 		<item><description>refs/ - tags and heads</description></item>
/// 		<item><description>config - configuration</description></item>
/// 		<item><description>info/ - more configurations</description></item>
/// 	</list>
/// </description></item>
/// </list>
/// <para>
/// This class is thread-safe.
/// </para><para>
/// This implementation only handles a subtly undocumented subset of git features.</para>
/// </remarks>
public class FileRepository : Repository {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FileRepository));

	private const string UNNAMED = "Unnamed repository; edit this file to name it for gitweb.";

	//$NON-NLS-1$
	private readonly FileBasedConfig repoConfig;

	private global::NGit.RefDatabase refs;

	private readonly ObjectDirectory objectDatabase;

	private readonly object snapshotLock = new object();

	// protected by snapshotLock
	private FileSnapshot snapshot;

	/// <summary>Construct a representation of a Git repository.</summary>
	/// <param name="gitDir">GIT_DIR (the location of the repository metadata).</param>
	/// <exception cref="System.IO.IOException">
	/// the repository appears to already exist but cannot be
	///             accessed.
	/// </exception>
	/// <seealso cref="FileRepositoryBuilder"/>
	/// <remarks>
	/// The work tree, object directory, alternate object directories and index
	/// file locations are deduced from the given git directory and the default
	/// rules by running
	/// <see cref="FileRepositoryBuilder"/>. This
	/// constructor is the same as saying:
	///
	/// <code>
	/// new FileRepositoryBuilder().setGitDir(gitDir).build()
	/// </code>
	/// </remarks>
	public FileRepository(File gitDir) : this((new FileRepositoryBuilder()).SetGitDir(gitDir).Setup()) {
	}

	/// <summary>A convenience API for <see cref="FileRepository"/>.</summary>
	/// <param name="gitDir">GIT_DIR (the location of the repository metadata).</param>
	/// <exception cref="System.IO.IOException">
	/// the repository appears to already exist but cannot be
	///             accessed.
	/// </exception>
	/// <seealso cref="FileRepositoryBuilder"/>
	public FileRepository(string gitDir) : this(new File(gitDir)) {
	}

	/// <summary>Create a repository using the local file system.</summary>
	/// <param name="options">description of the repository's important paths.</param>
	/// <exception cref="System.IO.IOException">
	/// the user configuration file or repository configuration file
	///             cannot be accessed.
	/// </exception>
	public FileRepository(BaseRepositoryBuilder options) : base(options) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().UserConfig;
		}
		catch (ConfigInvalidException e) {
			LOG.Error(e.Message, e);
			throw new System.IO.IOException(e.Message, e);
		}
		repoConfig = new FileBasedConfig(userConfig, FS.Resolve(CommonDirectory, Constants.CONFIG), FS);
		LoadRepoConfig();
		repoConfig.AddChangeListener(new ConfigChangedListenerLambda((a0_) => this.FireEvent<ConfigChangedListener>(a0_)));
		long repositoryFormatVersion = GetConfig().GetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_REPO_FORMAT_VERSION, 0);
		string reftype = repoConfig.GetString(ConfigConstants.CONFIG_EXTENSIONS_SECTION, null, ConfigConstants.CONFIG_KEY_REF_STORAGE);
		bool creating = !repoConfig.File.Exists();
		string requestedFormat = options.RefStorageFormat;
		if (creating && requestedFormat == null) {
			requestedFormat = DefaultRefStorageFormat(userConfig);
		}
		bool reftableRequested = requestedFormat != null && IsReftableFormat(requestedFormat);
		bool reftable;
		if (creating && requestedFormat != null) {
			reftable = reftableRequested;
		}
		else if (!creating && repositoryFormatVersion >= 1 && reftype != null) {
			if (StringUtils.EqualsIgnoreCase(reftype, ConfigConstants.CONFIG_REF_STORAGE_REFTABLE)) {
				reftable = true;
			}
			else {
				throw new System.IO.IOException(JGitText.Get().unknownRepositoryFormat);
			}
		}
		else {
			reftable = false;
		}
		if (!creating && requestedFormat != null && reftableRequested != reftable) {
			throw new System.IO.IOException(JGitText.Get().cannotChangeRefStorageFormat);
		}
		if (reftable) {
			refs = new FileReftableDatabase(this);
		}
		else {
			refs = new RefDirectory(this);
		}
		objectDatabase = new ObjectDirectory(repoConfig, options.ObjectDirectory, options.AlternateObjectDirectories, FS, new File(CommonDirectory, Constants.SHALLOW));
		if (objectDatabase.Exists()) {
			if (repositoryFormatVersion > 1) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownRepositoryFormat2, Long.ValueOf(repositoryFormatVersion)));
			}
		}
		if (!IsBare) {
			snapshot = FileSnapshot.Save(IndexFile);
		}
	}

	private static string DefaultRefStorageFormat(StoredConfig config) {
		string format = SystemReader.GetInstance().Getenv(Constants.GIT_DEFAULT_REF_FORMAT_KEY);
		if (format != null) {
			return format;
		}
		format = config.GetString(ConfigConstants.CONFIG_INIT_SECTION, null, ConfigConstants.CONFIG_KEY_DEFAULT_REF_FORMAT);
		if (format != null && RefStorageFormat.FromConfigValue(format) == null) {
			// Like git init, warn and fall back for an unknown config default.
			LOG.Warn(MessageFormat.Format(JGitText.Get().unknownRefStorageFormat, format));
			return null;
		}
		return format;
	}

	private static bool IsReftableFormat(string format) {
		if (ConfigConstants.CONFIG_REF_STORAGE_REFTABLE.Equals(format)) {
			return true;
		}
		if (ConfigConstants.CONFIG_REF_STORAGE_FILES.Equals(format)) {
			return false;
		}
		throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownRefStorageFormat, format));
	}

	private void LoadRepoConfig() {
		try {
			repoConfig.Load();
		}
		catch (ConfigInvalidException e) {
			throw new System.IO.IOException(JGitText.Get().unknownRepositoryFormat, e);
		}
	}

	private string GetRelativeDir(File @base, File other) {
		File relPath;
		try {
			relPath = @base.ToPath().Relativize(other.ToPath()).ToFile();
		}
		catch (System.ArgumentException e) {
			relPath = other;
		}
		return FileUtils.PathToString(relPath);
	}

	/// <summary>
	/// Create a new Git repository initializing the necessary files and
	/// directories.
	/// </summary>
	public override void Create(bool bare) {
		Create(bare, false);
	}

	/// <summary>
	/// Create a new Git repository initializing the necessary files and
	/// directories.
	/// </summary>
	/// <param name="bare">
	/// if true, a bare repository (a repository without a working
	///            directory) is created.
	/// </param>
	/// <param name="relativePaths">if true, relative paths are used for GIT_DIR and GIT_WORK_TREE</param>
	/// <exception cref="System.IO.IOException">in case of IO problem</exception>
	public virtual void Create(bool bare, bool relativePaths) {
		FileBasedConfig cfg = GetConfig();
		if (cfg.File.Exists()) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().repositoryAlreadyExists, Directory));
		}
		FileUtils.Mkdirs(Directory, true);
		CoreConfig.HideDotFiles hideDotFiles = GetConfig().GetEnum<CoreConfig.HideDotFiles>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_HIDEDOTFILES, CoreConfig.HideDotFiles.DOTGITONLY);
		if (hideDotFiles != CoreConfig.HideDotFiles.FALSE && !IsBare && Directory.GetName().StartsWithOrdinal(".")) {
			FS.SetHidden(Directory, true);
		}
		refs.Create();
		objectDatabase.Create();
		FileUtils.Mkdir(new File(Directory, "branches"));
		//$NON-NLS-1$
		FileUtils.Mkdir(new File(Directory, "hooks"));
		//$NON-NLS-1$
		RefUpdate head = UpdateRef(Constants.HEAD);
		head.DisableRefLog();
		head.Link(Constants.R_HEADS + InitialBranch);
		// The active backend, not the config, decides the layout.
		bool reftable = refs is FileReftableDatabase;
		if (reftable) {
			CreateReftableCompatLayout();
		}
		bool fileMode;
		if (FS.SupportsExecute()) {
			File tmp = File.CreateTempFile("try", "execute", Directory);
			//$NON-NLS-1$ //$NON-NLS-2$
			FS.SetExecute(tmp, true);
			bool on = FS.CanExecute(tmp);
			FS.SetExecute(tmp, false);
			bool off = FS.CanExecute(tmp);
			FileUtils.Delete(tmp);
			fileMode = on && !off;
		}
		else {
			fileMode = false;
		}
		CoreConfig.SymLinks symLinks = CoreConfig.SymLinks.FALSE;
		if (FS.SupportsSymlinks()) {
			File tmp = new File(Directory, "tmplink");
			//$NON-NLS-1$
			try {
				FS.CreateSymLink(tmp, "target");
				//$NON-NLS-1$
				symLinks = null;
				FileUtils.Delete(tmp);
			}
			catch (System.IO.IOException e) {
				// Normally a java.nio.file.FileSystemException
			}
		}
		if (symLinks != null) {
			cfg.SetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_SYMLINKS, symLinks.Name().ToLowerCase(Locale.ROOT));
		}
		cfg.SetInt(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_REPO_FORMAT_VERSION, reftable ? 1 : 0);
		if (reftable) {
			cfg.SetString(ConfigConstants.CONFIG_EXTENSIONS_SECTION, null, ConfigConstants.CONFIG_KEY_REF_STORAGE, ConfigConstants.CONFIG_REF_STORAGE_REFTABLE);
		}
		cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_FILEMODE, fileMode);
		if (bare) {
			cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_BARE, true);
		}
		cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_LOGALLREFUPDATES, !bare);
		// Like C git, probe the file system instead of guessing from the OS
		File caseProbe = File.CreateTempFile("try", "case", Directory);
		//$NON-NLS-1$ //$NON-NLS-2$
		bool ignoreCase;
		try {
			ignoreCase = FS.Exists(new File(Directory, caseProbe.GetName().ToUpperCase(Locale.ROOT)));
		}
		finally {
			FileUtils.Delete(caseProbe, FileUtils.RETRY);
		}
		if (ignoreCase) {
			cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_IGNORECASE, true);
		}
		if (SystemReader.GetInstance().IsMacOS) {
			cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PRECOMPOSEUNICODE, true);
		}
		if (!bare) {
			File workTree = WorkTree;
			if (!Directory.GetParentFile().Equals(workTree)) {
				string workTreePath;
				string gitDirPath;
				if (relativePaths) {
					File canonGitDir = Directory.GetCanonicalFile();
					File canonWorkTree = WorkTree.GetCanonicalFile();
					workTreePath = GetRelativeDir(canonGitDir, canonWorkTree);
					gitDirPath = GetRelativeDir(canonWorkTree, canonGitDir);
				}
				else {
					workTreePath = WorkTree.GetAbsolutePath();
					gitDirPath = Directory.GetAbsolutePath();
				}
				cfg.SetString(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_WORKTREE, workTreePath);
				LockFile dotGitLockFile = new LockFile(new File(workTree, Constants.DOT_GIT));
				try {
					if (dotGitLockFile.Lock()) {
						dotGitLockFile.Write(Constants.Encode(Constants.GITDIR + gitDirPath));
						dotGitLockFile.Commit();
					}
				}
				finally {
					dotGitLockFile.Unlock();
				}
			}
		}
		cfg.Save();
	}

	/// <summary>Get the directory containing the objects owned by this repository</summary>
	/// <value>the directory containing the objects owned by this repository.</value>
	public virtual File ObjectsDirectory => objectDatabase.Directory;

	public override ObjectDirectory ObjectDatabase => objectDatabase;

	public override global::NGit.RefDatabase RefDatabase => refs;

	public override string Identifier {
		get {
			File directory = Directory;
			if (directory != null) {
				return directory.GetPath();
			}
			throw new System.InvalidOperationException();
		}
	}

	public override FileBasedConfig GetConfig() {
		try {
			_ = SystemReader.GetInstance().UserConfig;
			if (repoConfig.IsOutdated) {
				LoadRepoConfig();
			}
		}
		catch (System.IO.IOException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
		catch (ConfigInvalidException e) {
			throw new Sharpen.RuntimeException(Throwables.TextOf(e), e);
		}
		return repoConfig;
	}

	public override string GitwebDescription {
		get {
			string d;
			try {
				d = RawParseUtils.Decode(IO.ReadFully(DescriptionFile()));
			}
			catch (System.IO.FileNotFoundException err) {
				return null;
			}
			if (d != null) {
				d = d.TrimAscii();
				if (d.IsEmpty() || UNNAMED.Equals(d)) {
					return null;
				}
			}
			return d;
		}
		set {
			string old = GitwebDescription;
			if (Objects.Equals(old, value)) {
				return;
			}
			File path = DescriptionFile();
			LockFile @lock = new LockFile(path);
			if (!@lock.Lock()) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockError, path.GetAbsolutePath()));
			}
			try {
				string d = value;
				if (d != null) {
					d = d.TrimAscii();
					if (!d.IsEmpty()) {
						d += '\n';
					}
				}
				else {
					d = "";
					//$NON-NLS-1$
				}
				@lock.Write(Constants.Encode(d));
				@lock.Commit();
			}
			finally {
				@lock.Unlock();
			}
		}
	}

	private File DescriptionFile() {
		return new File(Directory, "description");
		//$NON-NLS-1$
	}

	/// <summary>Objects known to exist but not expressed by <c>#getAllRefs()</c>.</summary>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// When a repository borrows objects from another repository, it can
	/// advertise that it safely has that other repository's references, without
	/// exposing any other details about the other repository. This may help a
	/// client trying to push changes avoid pushing more than it needs to.
	/// </remarks>
	public override Set<ObjectId> GetAdditionalHaves() {
		return GetAdditionalHaves(null);
	}

	/// <summary>Objects known to exist but not expressed by <c>#getAllRefs()</c>.</summary>
	/// <param name="skips">Set of AlternateHandle Ids already seen</param>
	/// <returns>unmodifiable collection of other known objects.</returns>
	/// <exception cref="System.IO.IOException">if getting refs hits an IO error</exception>
	/// <remarks>
	/// When a repository borrows objects from another repository, it can
	/// advertise that it safely has that other repository's references, without
	/// exposing any other details about the other repository. This may help a
	/// client trying to push changes avoid pushing more than it needs to.
	/// </remarks>
	private Set<ObjectId> GetAdditionalHaves(Set<ObjectDirectory.AlternateHandle.Id> skips) {
		HashSet<ObjectId> r = new HashSet<ObjectId>();
		skips = objectDatabase.AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle d in objectDatabase.MyAlternates()) {
			if (d is ObjectDirectory.AlternateRepository && !skips.Contains(d.GetId())) {
				FileRepository repo;
				repo = ((ObjectDirectory.AlternateRepository)d).repository;
				foreach (Ref @ref in repo.RefDatabase.GetRefs()) {
					if (@ref.ObjectId != null) {
						r.Add(@ref.ObjectId);
					}
					if (@ref.PeeledObjectId != null) {
						r.Add(@ref.PeeledObjectId);
					}
				}
				r.AddAll(repo.GetAdditionalHaves(skips));
			}
		}
		return r;
	}

	/// <summary>Add a single existing pack to the list of available pack files.</summary>
	/// <param name="pack">path of the pack file to open.</param>
	/// <exception cref="System.IO.IOException">
	/// index file could not be opened, read, or is not recognized as
	///             a Git pack file index.
	/// </exception>
	public virtual void OpenPack(File pack) {
		objectDatabase.OpenPack(pack);
	}

	public override void ScanForRepoChanges() {
		RefDatabase.GetRefs();
		// This will look for changes to refs
		DetectIndexChanges();
	}

	/// <summary>Detect index changes.</summary>
	private void DetectIndexChanges() {
		if (IsBare) {
			return;
		}
		File indexFile = IndexFile;
		lock (snapshotLock) {
			if (snapshot == null) {
				snapshot = FileSnapshot.Save(indexFile);
				return;
			}
			if (!snapshot.IsModified(indexFile)) {
				return;
			}
		}
		NotifyIndexChanged(false);
	}

	public override void NotifyIndexChanged(bool @internal) {
		lock (snapshotLock) {
			snapshot = FileSnapshot.Save(IndexFile);
		}
		FireEvent<IndexChangedListener>(new IndexChangedEvent(@internal));
	}

	public override AttributesNodeProvider CreateAttributesNodeProvider() {
		return new FileRepository.AttributesNodeProviderImpl(this);
	}

	/// <summary>
	/// Implementation a <see cref="AttributesNodeProvider"/> for a
	/// <see cref="FileRepository"/>.
	/// </summary>
	internal class AttributesNodeProviderImpl : AttributesNodeProvider {
		internal AttributesNode infoAttributesNode;

		internal AttributesNode globalAttributesNode;

		/// <summary>Constructor.</summary>
		/// <param name="repo"><see cref="Repository"/> that will provide the attribute nodes.</param>
		protected internal AttributesNodeProviderImpl(Repository repo) {
			infoAttributesNode = new global::NGit.Internal.Storage.File.InfoAttributesNode(repo);
			globalAttributesNode = new global::NGit.Internal.Storage.File.GlobalAttributesNode(repo);
		}

		public virtual AttributesNode InfoAttributesNode {
			get {
				if (infoAttributesNode is global::NGit.Internal.Storage.File.InfoAttributesNode) {
					infoAttributesNode = ((global::NGit.Internal.Storage.File.InfoAttributesNode)infoAttributesNode).Load();
				}
				return infoAttributesNode;
			}
		}

		public virtual AttributesNode GlobalAttributesNode {
			get {
				if (globalAttributesNode is global::NGit.Internal.Storage.File.GlobalAttributesNode) {
					globalAttributesNode = ((global::NGit.Internal.Storage.File.GlobalAttributesNode)globalAttributesNode).Load();
				}
				return globalAttributesNode;
			}
		}

		internal static void LoadRulesFromFile(AttributesNode r, File attrs) {
			if (attrs.Exists()) {
				using (FileInputStream @in = new FileInputStream(attrs))
				{
					r.Parse(@in);
				}
			}
		}
	}

	private bool ShouldAutoDetach() {
		return GetConfig().GetBoolean(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_AUTODETACH, true);
	}

	public override void AutoGC(ProgressMonitor monitor) {
		GC gc = new GC(this);
		gc.SetProgressMonitor(monitor);
		gc.SetAuto(true);
		gc.SetBackground(ShouldAutoDetach());
		try {
			gc.Gc();
		}
		catch (ParseException e) {
			throw new JGitInternalException(JGitText.Get().gcFailed, e);
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().gcFailed, e);
		}
		catch (GitAPIException e) {
			throw new JGitInternalException(JGitText.Get().gcFailed, e);
		}
	}

	/// <summary>
	/// Converts the RefDatabase from reftable to RefDirectory. This operation is
	/// not atomic.
	/// </summary>
	/// <param name="writeLogs">whether to write reflogs</param>
	/// <param name="backup">
	/// whether to rename or delete the old storage files. If set to
	///            <c>true</c>, the reftable list is left in <c>refs.old</c>,
	///            and the <c>reftable/</c> dir is left alone. If set to
	///            <c>false</c>, the <c>reftable/</c> dir is removed, and
	///            <c>refs</c> file is removed.
	/// </param>
	/// <exception cref="System.IO.IOException">on IO problem</exception>
	internal virtual void ConvertToPackedRefs(bool writeLogs, bool backup) {
		File commonDirectory = CommonDirectory;
		List<Ref> all = FileReftableDatabase.GetRefsForConversion(refs);
		File packedRefs = new File(commonDirectory, Constants.PACKED_REFS);
		if (packedRefs.Exists()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().fileAlreadyExists, packedRefs.GetName()));
		}
		File refsFile = new File(commonDirectory, "refs");
		//$NON-NLS-1$
		File refsHeadsFile = new File(refsFile, "heads");
		//$NON-NLS-1$
		File headFile = new File(commonDirectory, Constants.HEAD);
		FileReftableDatabase oldDb = (FileReftableDatabase)refs;
		// Remove the dummy files that ensure compatibility with older git
		// versions (see convertToReftable). First make room for refs/heads/
		refsHeadsFile.Delete();
		// RefDirectory wants to create the refs/ directory from scratch, so
		// remove that too.
		refsFile.Delete();
		// remove HEAD so its previous invalid value doesn't cause issues.
		headFile.Delete();
		// This is not atomic, but there is no way to instantiate a RefDirectory
		// that is disconnected from the current repo.
		RefDirectory refDir = new RefDirectory(this);
		refs = refDir;
		refs.Create();
		ReflogWriter logWriter = refDir.NewLogWriter(true);
		List<Ref> symrefs = new ArrayList<Ref>();
		BatchRefUpdate bru = refs.NewBatchUpdate();
		foreach (Ref r in all) {
			if (r.IsSymbolic) {
				symrefs.Add(r);
			}
			else {
				bru.AddCommand(new ReceiveCommand(ObjectId.ZeroId(), r.ObjectId, r.Name));
			}
			if (writeLogs) {
				ReflogReader reflogReader = oldDb.GetReflogReader(r);
				List<ReflogEntry> logs = reflogReader.GetReverseEntries();
				Collections.Reverse(logs);
				foreach (ReflogEntry e in logs) {
					logWriter.Log(r.Name, e);
				}
			}
		}
		using (RevWalk rw = new RevWalk(this))
		{
			bru.Execute(rw, NullProgressMonitor.INSTANCE);
		}
		oldDb.Close();
		List<string> failed = new ArrayList<string>();
		foreach (ReceiveCommand cmd in bru.Commands) {
			if (cmd.GetResult() != ReceiveCommand.Result.OK) {
				failed.Add(cmd.RefName + ": " + cmd.GetResult());
				//$NON-NLS-1$
			}
		}
		if (!failed.IsEmpty()) {
			throw new System.IO.IOException(Strings.Format("%s: %s", JGitText.Get().failedToConvert, StringUtils.Join(failed, ", ")));
			//$NON-NLS-1$
		}
		foreach (Ref s in symrefs) {
			RefUpdate up = refs.NewUpdate(s.Name, false);
			up.DisableRefLog();
			up.IsForceUpdate = true;
			RefUpdate.Result res = up.Link(s.Target.Name);
			if (res != RefUpdate.Result.NEW && res != RefUpdate.Result.NO_CHANGE) {
				throw new System.IO.IOException(Strings.Format("ref %s: %s", s.Name, res));
				//$NON-NLS-1$
			}
		}
		if (!backup) {
			File reftableDir = new File(commonDirectory, Constants.REFTABLE);
			FileUtils.Delete(reftableDir, FileUtils.RECURSIVE | FileUtils.IGNORE_ERRORS);
		}
		repoConfig.Unset(ConfigConstants.CONFIG_EXTENSIONS_SECTION, null, ConfigConstants.CONFIG_KEY_REF_STORAGE);
		repoConfig.SetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_REPO_FORMAT_VERSION, 0);
		repoConfig.Save();
	}

	/// <summary>
	/// Converts the RefDatabase from RefDirectory to reftable. This operation is
	/// not atomic.
	/// </summary>
	/// <param name="writeLogs">whether to write reflogs</param>
	/// <param name="backup">
	/// whether to rename or delete the old storage files. If set to
	///            <c>true</c>, the loose refs are left in <c>refs.old</c>, the
	///            packed-refs in <c>packed-refs.old</c> and reflogs in
	///            <c>refs.old/</c>. HEAD is left in <c>HEAD.old</c> and also
	///            <c>.log</c> is appended to additional refs. If set to
	///            <c>false</c>, the <c>refs/</c> and <c>logs/</c> directories
	///            and <c>HEAD</c> and additional symbolic refs are removed.
	/// </param>
	/// <exception cref="System.IO.IOException">on IO problem</exception>
	internal virtual void ConvertToReftable(bool writeLogs, bool backup) {
		File commonDirectory = CommonDirectory;
		File directory = Directory;
		File reftableDir = new File(commonDirectory, Constants.REFTABLE);
		File headFile = new File(directory, Constants.HEAD);
		if (reftableDir.Exists() && FileUtils.HasFiles(reftableDir.ToPath())) {
			throw new System.IO.IOException(JGitText.Get().reftableDirExists);
		}
		// Ignore return value, as it is tied to temporary newRefs file.
		FileReftableDatabase.ConvertFrom(this, writeLogs);
		File refsFile = new File(commonDirectory, "refs");
		// non-atomic: remove old data.
		File packedRefs = new File(commonDirectory, Constants.PACKED_REFS);
		File logsDir = new File(commonDirectory, Constants.LOGS);
		List<string> additional = RefDatabase.GetAdditionalRefs().Stream().Map<string>(new FunctionLambda<Ref, string>((a0_) => a0_.Name)).Collect<List<string>, object>(Collectors.ToList<string>());
		additional.Add(Constants.HEAD);
		if (backup) {
			FileUtils.Rename(refsFile, new File(commonDirectory, "refs.old"));
			if (packedRefs.Exists()) {
				FileUtils.Rename(packedRefs, new File(commonDirectory, Constants.PACKED_REFS + ".old"));
			}
			if (logsDir.Exists()) {
				FileUtils.Rename(logsDir, new File(commonDirectory, Constants.LOGS + ".old"));
			}
			foreach (string r in additional) {
				FileUtils.Rename(new File(commonDirectory, r), new File(commonDirectory, r + ".old"));
			}
		}
		else {
			FileUtils.Delete(packedRefs, FileUtils.SKIP_MISSING);
			FileUtils.Delete(headFile, FileUtils.SKIP_MISSING);
			FileUtils.Delete(logsDir, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING);
			FileUtils.Delete(refsFile, FileUtils.RECURSIVE | FileUtils.SKIP_MISSING);
			foreach (string r in additional) {
				(new File(commonDirectory, r)).Delete();
			}
		}
		CreateReftableCompatLayout();
		repoConfig.SetString(ConfigConstants.CONFIG_EXTENSIONS_SECTION, null, ConfigConstants.CONFIG_KEY_REF_STORAGE, ConfigConstants.CONFIG_REF_STORAGE_REFTABLE);
		repoConfig.SetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_REPO_FORMAT_VERSION, 1);
		repoConfig.Save();
		refs.Close();
		refs = new FileReftableDatabase(this);
	}

	/// <summary>
	/// Writes the backward-compatibility layout for a reftable repository: a
	/// <c>refs/</c> directory, a dummy <c>HEAD</c>, and a <c>refs/heads</c>
	/// blocker file. The real HEAD and refs live in the reftable.
	/// </summary>
	/// <exception cref="System.IO.IOException">on IO problem</exception>
	private void CreateReftableCompatLayout() {
		File commonDirectory = CommonDirectory;
		File refsFile = new File(commonDirectory, "refs");
		File headFile = new File(Directory, Constants.HEAD);
		FileUtils.Mkdir(refsFile, true);
		// By putting in a dummy HEAD, old versions of Git still detect a repo
		// (that they can't read).
		using (OutputStream os = new FileOutputStream(headFile))
		{
			os.Write(Constants.EncodeASCII("ref: refs/heads/.invalid\n"));
		}
		// Some tools might write directly into .git/refs/heads/BRANCH. By
		// putting a file here, this fails spectacularly.
		using (OutputStream os = new FileOutputStream(new File(refsFile, Constants.HEADS)))
		{
			os.Write(Constants.EncodeASCII("this repository uses the reftable format\n"));
		}
	}

	/// <summary>Converts between ref storage formats.</summary>
	/// <param name="format">
	/// the format to convert to, either "reftable" or "files".
	///            "refdir" is accepted as a legacy alias for "files".
	/// </param>
	/// <param name="writeLogs">whether to write reflogs</param>
	/// <param name="backup">whether to make a backup of the old data</param>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	public virtual void ConvertRefStorage(string format, bool writeLogs, bool backup) {
		if (format.Equals("reftable")) {
			//$NON-NLS-1$
			if (refs is RefDirectory) {
				ConvertToReftable(writeLogs, backup);
			}
		}
		else if (ConfigConstants.CONFIG_REF_STORAGE_FILES.Equals(format) || format.Equals("refdir")) {
			//$NON-NLS-1$
			if (refs is FileReftableDatabase) {
				ConvertToPackedRefs(writeLogs, backup);
			}
		}
		else {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownRefStorageFormat, format));
		}
	}

	/// <summary>Convert the ref storage of this repository to the given format.</summary>
	/// <param name="format">target ref storage format.</param>
	/// <param name="writeLogs">whether to write reflogs to the new storage.</param>
	/// <param name="backup">whether to keep a backup of the old ref storage.</param>
	/// <exception cref="System.IO.IOException">on I/O problems.</exception>
	/// <remarks>
	/// Type-safe variant of
	/// <see cref="FileRepository.ConvertRefStorage"/>.
	/// </remarks>
	public virtual void ConvertRefStorage(RefStorageFormat format, bool writeLogs, bool backup) {
		ConvertRefStorage(format.ToConfigValue(), writeLogs, backup);
	}
}
