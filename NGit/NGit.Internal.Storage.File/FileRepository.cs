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
using RefDatabase = NGit.RefDatabase;
using RefStorageFormat = NGit.RefStorageFormat;
using RefUpdate = NGit.RefUpdate;
using ReflogEntry = NGit.ReflogEntry;
using ReflogReader = NGit.ReflogReader;
using Repository = NGit.Repository;
using RevWalk = NGit.Revwalk.RevWalk;
using StoredConfig = NGit.StoredConfig;
using StringUtils = NGit.Util.StringUtils;
using SystemReader = NGit.Util.SystemReader;

/*
 * Represents a Git repository. A repository holds all objects and refs used for
 * managing source code (could by any type of file, but source code is what
 * SCM's are typically used for).
 *
 * In Git terms all data is stored in GIT_DIR, typically a directory called
 * .git. A work tree is maintained unless the repository is a bare repository.
 * Typically the .git directory is located at the root of the work dir.
 *
 * <ul>
 * <li>GIT_DIR
 * 	<ul>
 * 		<li>objects/ - objects</li>
 * 		<li>refs/ - tags and heads</li>
 * 		<li>config - configuration</li>
 * 		<li>info/ - more configurations</li>
 * 	</ul>
 * </li>
 * </ul>
 * <p>
 * This class is thread-safe.
 * <p>
 * This implementation only handles a subtly undocumented subset of git features.
 */
public class FileRepository : Repository {
	private static readonly Logger LOG = LoggerFactory.GetLogger(typeof(FileRepository));

	private const string UNNAMED = "Unnamed repository; edit this file to name it for gitweb.";

	//$NON-NLS-1$
	private readonly FileBasedConfig repoConfig;

	private RefDatabase refs;

	private readonly ObjectDirectory objectDatabase;

	private readonly object snapshotLock = new object();

	// protected by snapshotLock
	private FileSnapshot snapshot;

	/*
	 * Construct a representation of a Git repository.
	 * <p>
	 * The work tree, object directory, alternate object directories and index
	 * file locations are deduced from the given git directory and the default
	 * rules by running
	 * {@link org.eclipse.jgit.storage.file.FileRepositoryBuilder}. This
	 * constructor is the same as saying:
	 *
	 * <pre>
	 * new FileRepositoryBuilder().setGitDir(gitDir).build()
	 * </pre>
	 *
	 * @param gitDir
	 *            GIT_DIR (the location of the repository metadata).
	 * @throws java.io.IOException
	 *             the repository appears to already exist but cannot be
	 *             accessed.
	 * @see FileRepositoryBuilder
	 */
	public FileRepository(File gitDir) : this((new FileRepositoryBuilder()).SetGitDir(gitDir).Setup()) {
	}

	/*
	 * A convenience API for {@link #FileRepository(File)}.
	 *
	 * @param gitDir
	 *            GIT_DIR (the location of the repository metadata).
	 * @throws java.io.IOException
	 *             the repository appears to already exist but cannot be
	 *             accessed.
	 * @see FileRepositoryBuilder
	 */
	public FileRepository(string gitDir) : this(new File(gitDir)) {
	}

	/*
	 * Create a repository using the local file system.
	 *
	 * @param options
	 *            description of the repository's important paths.
	 * @throws java.io.IOException
	 *             the user configuration file or repository configuration file
	 *             cannot be accessed.
	 */
	public FileRepository(BaseRepositoryBuilder options) : base(options) {
		StoredConfig userConfig = null;
		try {
			userConfig = SystemReader.GetInstance().GetUserConfig();
		}
		catch (ConfigInvalidException e) {
			LOG.Error(e.Message, e);
			throw new System.IO.IOException(e.Message, e);
		}
		repoConfig = new FileBasedConfig(userConfig, GetFS().Resolve(GetCommonDirectory(), Constants.CONFIG), GetFS());
		LoadRepoConfig();
		repoConfig.AddChangeListener(new ConfigChangedListenerLambda((a0_) => this.FireEvent<ConfigChangedListener>(a0_)));
		long repositoryFormatVersion = GetConfig().GetLong(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_REPO_FORMAT_VERSION, 0);
		string reftype = repoConfig.GetString(ConfigConstants.CONFIG_EXTENSIONS_SECTION, null, ConfigConstants.CONFIG_KEY_REF_STORAGE);
		bool creating = !repoConfig.GetFile().Exists();
		string requestedFormat = options.GetRefStorageFormat();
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
		objectDatabase = new ObjectDirectory(repoConfig, options.GetObjectDirectory(), options.GetAlternateObjectDirectories(), GetFS(), new File(GetCommonDirectory(), Constants.SHALLOW));
		if (objectDatabase.Exists()) {
			if (repositoryFormatVersion > 1) {
				throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().unknownRepositoryFormat2, Long.ValueOf(repositoryFormatVersion)));
			}
		}
		if (!IsBare()) {
			snapshot = FileSnapshot.Save(GetIndexFile());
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

	/*
	 * {@inheritDoc}
	 * <p>
	 * Create a new Git repository initializing the necessary files and
	 * directories.
	 */
	public override void Create(bool bare) {
		Create(bare, false);
	}

	/*
	 * Create a new Git repository initializing the necessary files and
	 * directories.
	 *
	 * @param bare
	 *            if true, a bare repository (a repository without a working
	 *            directory) is created.
	 * @param relativePaths
	 *            if true, relative paths are used for GIT_DIR and GIT_WORK_TREE
	 * @throws IOException
	 *             in case of IO problem
	 */
	public virtual void Create(bool bare, bool relativePaths) {
		FileBasedConfig cfg = GetConfig();
		if (cfg.GetFile().Exists()) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().repositoryAlreadyExists, GetDirectory()));
		}
		FileUtils.Mkdirs(GetDirectory(), true);
		CoreConfig.HideDotFiles hideDotFiles = GetConfig().GetEnum<CoreConfig.HideDotFiles>(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_HIDEDOTFILES, CoreConfig.HideDotFiles.DOTGITONLY);
		if (hideDotFiles != CoreConfig.HideDotFiles.FALSE && !IsBare() && GetDirectory().GetName().StartsWithOrdinal(".")) {
			GetFS().SetHidden(GetDirectory(), true);
		}
		refs.Create();
		objectDatabase.Create();
		FileUtils.Mkdir(new File(GetDirectory(), "branches"));
		//$NON-NLS-1$
		FileUtils.Mkdir(new File(GetDirectory(), "hooks"));
		//$NON-NLS-1$
		RefUpdate head = UpdateRef(Constants.HEAD);
		head.DisableRefLog();
		head.Link(Constants.R_HEADS + GetInitialBranch());
		// The active backend, not the config, decides the layout.
		bool reftable = refs is FileReftableDatabase;
		if (reftable) {
			CreateReftableCompatLayout();
		}
		bool fileMode;
		if (GetFS().SupportsExecute()) {
			File tmp = File.CreateTempFile("try", "execute", GetDirectory());
			//$NON-NLS-1$ //$NON-NLS-2$
			GetFS().SetExecute(tmp, true);
			bool on = GetFS().CanExecute(tmp);
			GetFS().SetExecute(tmp, false);
			bool off = GetFS().CanExecute(tmp);
			FileUtils.Delete(tmp);
			fileMode = on && !off;
		}
		else {
			fileMode = false;
		}
		CoreConfig.SymLinks symLinks = CoreConfig.SymLinks.FALSE;
		if (GetFS().SupportsSymlinks()) {
			File tmp = new File(GetDirectory(), "tmplink");
			//$NON-NLS-1$
			try {
				GetFS().CreateSymLink(tmp, "target");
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
		File caseProbe = File.CreateTempFile("try", "case", GetDirectory());
		//$NON-NLS-1$ //$NON-NLS-2$
		bool ignoreCase;
		try {
			ignoreCase = GetFS().Exists(new File(GetDirectory(), caseProbe.GetName().ToUpperCase(Locale.ROOT)));
		}
		finally {
			FileUtils.Delete(caseProbe, FileUtils.RETRY);
		}
		if (ignoreCase) {
			cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_IGNORECASE, true);
		}
		if (SystemReader.GetInstance().IsMacOS()) {
			cfg.SetBoolean(ConfigConstants.CONFIG_CORE_SECTION, null, ConfigConstants.CONFIG_KEY_PRECOMPOSEUNICODE, true);
		}
		if (!bare) {
			File workTree = GetWorkTree();
			if (!GetDirectory().GetParentFile().Equals(workTree)) {
				string workTreePath;
				string gitDirPath;
				if (relativePaths) {
					File canonGitDir = GetDirectory().GetCanonicalFile();
					File canonWorkTree = GetWorkTree().GetCanonicalFile();
					workTreePath = GetRelativeDir(canonGitDir, canonWorkTree);
					gitDirPath = GetRelativeDir(canonWorkTree, canonGitDir);
				}
				else {
					workTreePath = GetWorkTree().GetAbsolutePath();
					gitDirPath = GetDirectory().GetAbsolutePath();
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

	/*
	 * Get the directory containing the objects owned by this repository
	 *
	 * @return the directory containing the objects owned by this repository.
	 */
	public virtual File GetObjectsDirectory() {
		return objectDatabase.GetDirectory();
	}

	public override ObjectDirectory GetObjectDatabase() {
		return objectDatabase;
	}

	public override RefDatabase GetRefDatabase() {
		return refs;
	}

	public override string GetIdentifier() {
		File directory = GetDirectory();
		if (directory != null) {
			return directory.GetPath();
		}
		throw new System.InvalidOperationException();
	}

	public override FileBasedConfig GetConfig() {
		try {
			SystemReader.GetInstance().GetUserConfig();
			if (repoConfig.IsOutdated()) {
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

	public override string GetGitwebDescription() {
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

	public override void SetGitwebDescription(string description) {
		string old = GetGitwebDescription();
		if (Objects.Equals(old, description)) {
			return;
		}
		File path = DescriptionFile();
		LockFile @lock = new LockFile(path);
		if (!@lock.Lock()) {
			throw new System.IO.IOException(MessageFormat.Format(JGitText.Get().lockError, path.GetAbsolutePath()));
		}
		try {
			string d = description;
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

	private File DescriptionFile() {
		return new File(GetDirectory(), "description");
		//$NON-NLS-1$
	}

	/*
	 * {@inheritDoc}
	 * <p>
	 * Objects known to exist but not expressed by {@code #getAllRefs()}.
	 * <p>
	 * When a repository borrows objects from another repository, it can
	 * advertise that it safely has that other repository's references, without
	 * exposing any other details about the other repository. This may help a
	 * client trying to push changes avoid pushing more than it needs to.
	 *
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public override Set<ObjectId> GetAdditionalHaves() {
		return GetAdditionalHaves(null);
	}

	/*
	 * Objects known to exist but not expressed by {@code #getAllRefs()}.
	 * <p>
	 * When a repository borrows objects from another repository, it can
	 * advertise that it safely has that other repository's references, without
	 * exposing any other details about the other repository. This may help a
	 * client trying to push changes avoid pushing more than it needs to.
	 *
	 * @param skips
	 *            Set of AlternateHandle Ids already seen
	 *
	 * @return unmodifiable collection of other known objects.
	 * @throws IOException
	 *             if getting refs hits an IO error
	 */
	private Set<ObjectId> GetAdditionalHaves(Set<ObjectDirectory.AlternateHandle.Id> skips) {
		HashSet<ObjectId> r = new HashSet<ObjectId>();
		skips = objectDatabase.AddMe(skips);
		foreach (ObjectDirectory.AlternateHandle d in objectDatabase.MyAlternates()) {
			if (d is ObjectDirectory.AlternateRepository && !skips.Contains(d.GetId())) {
				FileRepository repo;
				repo = ((ObjectDirectory.AlternateRepository)d).repository;
				foreach (Ref @ref in repo.GetRefDatabase().GetRefs()) {
					if (@ref.GetObjectId() != null) {
						r.Add(@ref.GetObjectId());
					}
					if (@ref.GetPeeledObjectId() != null) {
						r.Add(@ref.GetPeeledObjectId());
					}
				}
				r.AddAll(repo.GetAdditionalHaves(skips));
			}
		}
		return r;
	}

	/*
	 * Add a single existing pack to the list of available pack files.
	 *
	 * @param pack
	 *            path of the pack file to open.
	 * @throws java.io.IOException
	 *             index file could not be opened, read, or is not recognized as
	 *             a Git pack file index.
	 */
	public virtual void OpenPack(File pack) {
		objectDatabase.OpenPack(pack);
	}

	public override void ScanForRepoChanges() {
		GetRefDatabase().GetRefs();
		// This will look for changes to refs
		DetectIndexChanges();
	}

	/* Detect index changes. */
	private void DetectIndexChanges() {
		if (IsBare()) {
			return;
		}
		File indexFile = GetIndexFile();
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
			snapshot = FileSnapshot.Save(GetIndexFile());
		}
		FireEvent<IndexChangedListener>(new IndexChangedEvent(@internal));
	}

	public override AttributesNodeProvider CreateAttributesNodeProvider() {
		return new FileRepository.AttributesNodeProviderImpl(this);
	}

	/*
	 * Implementation a {@link AttributesNodeProvider} for a
	 * {@link FileRepository}.
	 *
	 * @author <a href="mailto:arthur.daussy@obeo.fr">Arthur Daussy</a>
	 *
	 */
	internal class AttributesNodeProviderImpl : AttributesNodeProvider {
		internal AttributesNode infoAttributesNode;

		internal AttributesNode globalAttributesNode;

		/*
		 * Constructor.
		 *
		 * @param repo
		 *            {@link Repository} that will provide the attribute nodes.
		 */
		protected internal AttributesNodeProviderImpl(Repository repo) {
			infoAttributesNode = new InfoAttributesNode(repo);
			globalAttributesNode = new GlobalAttributesNode(repo);
		}

		public virtual AttributesNode GetInfoAttributesNode() {
			if (infoAttributesNode is InfoAttributesNode) {
				infoAttributesNode = ((InfoAttributesNode)infoAttributesNode).Load();
			}
			return infoAttributesNode;
		}

		public virtual AttributesNode GetGlobalAttributesNode() {
			if (globalAttributesNode is GlobalAttributesNode) {
				globalAttributesNode = ((GlobalAttributesNode)globalAttributesNode).Load();
			}
			return globalAttributesNode;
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

	/*
	 * Converts the RefDatabase from reftable to RefDirectory. This operation is
	 * not atomic.
	 *
	 * @param writeLogs
	 *            whether to write reflogs
	 * @param backup
	 *            whether to rename or delete the old storage files. If set to
	 *            {@code true}, the reftable list is left in {@code refs.old},
	 *            and the {@code reftable/} dir is left alone. If set to
	 *            {@code false}, the {@code reftable/} dir is removed, and
	 *            {@code refs} file is removed.
	 * @throws IOException
	 *             on IO problem
	 */
	internal virtual void ConvertToPackedRefs(bool writeLogs, bool backup) {
		File commonDirectory = GetCommonDirectory();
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
			if (r.IsSymbolic()) {
				symrefs.Add(r);
			}
			else {
				bru.AddCommand(new ReceiveCommand(ObjectId.ZeroId(), r.GetObjectId(), r.GetName()));
			}
			if (writeLogs) {
				ReflogReader reflogReader = oldDb.GetReflogReader(r);
				List<ReflogEntry> logs = reflogReader.GetReverseEntries();
				Collections.Reverse(logs);
				foreach (ReflogEntry e in logs) {
					logWriter.Log(r.GetName(), e);
				}
			}
		}
		using (RevWalk rw = new RevWalk(this))
		{
			bru.Execute(rw, NullProgressMonitor.INSTANCE);
		}
		oldDb.Close();
		List<string> failed = new ArrayList<string>();
		foreach (ReceiveCommand cmd in bru.GetCommands()) {
			if (cmd.GetResult() != ReceiveCommand.Result.OK) {
				failed.Add(cmd.GetRefName() + ": " + cmd.GetResult());
				//$NON-NLS-1$
			}
		}
		if (!failed.IsEmpty()) {
			throw new System.IO.IOException(Strings.Format("%s: %s", JGitText.Get().failedToConvert, StringUtils.Join(failed, ", ")));
			//$NON-NLS-1$
		}
		foreach (Ref s in symrefs) {
			RefUpdate up = refs.NewUpdate(s.GetName(), false);
			up.DisableRefLog();
			up.SetForceUpdate(true);
			RefUpdate.Result res = up.Link(s.GetTarget().GetName());
			if (res != RefUpdate.Result.NEW && res != RefUpdate.Result.NO_CHANGE) {
				throw new System.IO.IOException(Strings.Format("ref %s: %s", s.GetName(), res));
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

	/*
	 * Converts the RefDatabase from RefDirectory to reftable. This operation is
	 * not atomic.
	 *
	 * @param writeLogs
	 *            whether to write reflogs
	 * @param backup
	 *            whether to rename or delete the old storage files. If set to
	 *            {@code true}, the loose refs are left in {@code refs.old}, the
	 *            packed-refs in {@code packed-refs.old} and reflogs in
	 *            {@code refs.old/}. HEAD is left in {@code HEAD.old} and also
	 *            {@code .log} is appended to additional refs. If set to
	 *            {@code false}, the {@code refs/} and {@code logs/} directories
	 *            and {@code HEAD} and additional symbolic refs are removed.
	 * @throws IOException
	 *             on IO problem
	 */
	internal virtual void ConvertToReftable(bool writeLogs, bool backup) {
		File commonDirectory = GetCommonDirectory();
		File directory = GetDirectory();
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
		List<string> additional = GetRefDatabase().GetAdditionalRefs().Stream().Map<string>(new FunctionLambda<Ref, string>((a0_) => a0_.GetName())).Collect<List<string>, object>(Collectors.ToList<string>());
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

	/*
	 * Writes the backward-compatibility layout for a reftable repository: a
	 * {@code refs/} directory, a dummy {@code HEAD}, and a {@code refs/heads}
	 * blocker file. The real HEAD and refs live in the reftable.
	 *
	 * @throws IOException
	 *             on IO problem
	 */
	private void CreateReftableCompatLayout() {
		File commonDirectory = GetCommonDirectory();
		File refsFile = new File(commonDirectory, "refs");
		File headFile = new File(GetDirectory(), Constants.HEAD);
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

	/*
	 * Converts between ref storage formats.
	 *
	 * @param format
	 *            the format to convert to, either "reftable" or "files".
	 *            "refdir" is accepted as a legacy alias for "files".
	 * @param writeLogs
	 *            whether to write reflogs
	 * @param backup
	 *            whether to make a backup of the old data
	 * @throws IOException
	 *             on I/O problems.
	 */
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

	/*
	 * Convert the ref storage of this repository to the given format.
	 * <p>
	 * Type-safe variant of
	 * {@link #convertRefStorage(String, boolean, boolean)}.
	 *
	 * @param format
	 *            target ref storage format.
	 * @param writeLogs
	 *            whether to write reflogs to the new storage.
	 * @param backup
	 *            whether to keep a backup of the old ref storage.
	 * @throws IOException
	 *             on I/O problems.
	 * @since 8.0
	 */
	public virtual void ConvertRefStorage(RefStorageFormat format, bool writeLogs, bool backup) {
		ConvertRefStorage(format.ToConfigValue(), writeLogs, backup);
	}
}
