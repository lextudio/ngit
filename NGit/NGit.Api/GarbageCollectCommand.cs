/*
 * Copyright (C) 2012, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api;

using Sharpen;
using ConfigConstants = NGit.ConfigConstants;
using DfsGarbageCollector = NGit.Internal.Storage.Dfs.DfsGarbageCollector;
using DfsRepository = NGit.Internal.Storage.Dfs.DfsRepository;
using FileRepository = NGit.Internal.Storage.File.FileRepository;
using GC = NGit.Internal.Storage.File.GC;
using GcConfig = NGit.GcConfig;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using PackConfig = NGit.Storage.Pack.PackConfig;
using ProgressMonitor = NGit.ProgressMonitor;
using Repository = NGit.Repository;
using StoredConfig = NGit.StoredConfig;

/*
 * A class used to execute a {@code gc} command. It has setters for all
 * supported options and arguments of this command and a {@link #call()} method
 * to finally execute the command. Each instance of this class should only be
 * used for one invocation of the command (means: one call to {@link #call()})
 *
 * @since 2.2
 * @see <a href="http://www.kernel.org/pub/software/scm/git/docs/git-gc.html"
 *      >Git documentation about gc</a>
 */
public class GarbageCollectCommand : GitCommand<Properties> {
	/*
	 * Default value of maximum delta chain depth during aggressive garbage
	 * collection: {@value}
	 *
	 * @since 3.6
	 */
	public const int DEFAULT_GC_AGGRESSIVE_DEPTH = 250;

	/*
	 * Default window size during packing during aggressive garbage collection:
	 * * {@value}
	 *
	 * @since 3.6
	 */
	public const int DEFAULT_GC_AGGRESSIVE_WINDOW = 250;

	private ProgressMonitor monitor;

	private Instant expire;

	private PackConfig pconfig;

	private bool? packKeptObjects;

	private GcConfig gcConfig;

	/*
	 * Constructor for GarbageCollectCommand.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	protected internal GarbageCollectCommand(Repository repo) : base(repo) {
		pconfig = new PackConfig(repo);
		gcConfig = repo.GetConfig().Get<GcConfig>(GcConfig.KEY);
	}

	/*
	 * Set progress monitor
	 *
	 * @param monitor
	 *            a progress monitor
	 * @return this instance
	 */
	public virtual GarbageCollectCommand SetProgressMonitor(ProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified after <code>expire</code> will not be pruned. Only
	 * older objects may be pruned. If set to null then every object is a
	 * candidate for pruning. Use {@link org.eclipse.jgit.util.GitDateParser} to
	 * parse time formats used by git gc.
	 *
	 * @param expire
	 *            minimal age of objects to be pruned.
	 * @return this instance
	 * @deprecated use {@link #setExpire(Instant)} instead
	 */
	public virtual GarbageCollectCommand SetExpire(Date expire) {
		if (expire != null) {
			this.expire = expire.ToInstant();
		}
		return this;
	}

	/*
	 * During gc() or prune() each unreferenced, loose object which has been
	 * created or modified after <code>expire</code> will not be pruned. Only
	 * older objects may be pruned. If set to null then every object is a
	 * candidate for pruning. Use {@link org.eclipse.jgit.util.GitTimeParser} to
	 * parse time formats used by git gc.
	 *
	 * @param expire
	 *            minimal age of objects to be pruned.
	 * @return this instance
	 * @since 7.2
	 */
	public virtual GarbageCollectCommand SetExpire(Instant expire) {
		this.expire = expire;
		return this;
	}

	/*
	 * Whether to use aggressive mode or not. If set to true JGit behaves more
	 * similar to native git's "git gc --aggressive". If set to
	 * <code>true</code> compressed objects found in old packs are not reused
	 * but every object is compressed again. Configuration variables pack.window
	 * and pack.depth are set to 250 for this GC.
	 *
	 * @since 3.6
	 * @param aggressive
	 *            whether to turn on or off aggressive mode
	 * @return this instance
	 */
	public virtual GarbageCollectCommand SetAggressive(bool aggressive) {
		if (aggressive) {
			StoredConfig repoConfig = repo.GetConfig();
			pconfig.SetDeltaSearchWindowSize(repoConfig.GetInt(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_AGGRESSIVE_WINDOW, DEFAULT_GC_AGGRESSIVE_WINDOW));
			pconfig.SetMaxDeltaDepth(repoConfig.GetInt(ConfigConstants.CONFIG_GC_SECTION, ConfigConstants.CONFIG_KEY_AGGRESSIVE_DEPTH, DEFAULT_GC_AGGRESSIVE_DEPTH));
			pconfig.SetReuseObjects(false);
		}
		else {
			pconfig = new PackConfig(repo);
		}
		return this;
	}

	/*
	 * Whether to include objects in `.keep` packs when repacking.
	 *
	 * @param packKeptObjects
	 *            whether to include objects in `.keep` files when repacking.
	 * @return this instance
	 * @since 5.13.3
	 */
	public virtual GarbageCollectCommand SetPackKeptObjects(bool packKeptObjects) {
		this.packKeptObjects = Boolean.ValueOf(packKeptObjects);
		return this;
	}

	/*
	 * Whether to preserve old pack files instead of deleting them.
	 *
	 * @since 4.7
	 * @param preserveOldPacks
	 *            whether to preserve old pack files
	 * @return this instance
	 */
	public virtual GarbageCollectCommand SetPreserveOldPacks(bool preserveOldPacks) {
		if (pconfig == null) {
			pconfig = new PackConfig(repo);
		}
		pconfig.SetPreserveOldPacks(preserveOldPacks);
		return this;
	}

	/*
	 * Whether to prune preserved pack files in the preserved directory.
	 *
	 * @since 4.7
	 * @param prunePreserved
	 *            whether to prune preserved pack files
	 * @return this instance
	 */
	public virtual GarbageCollectCommand SetPrunePreserved(bool prunePreserved) {
		if (pconfig == null) {
			pconfig = new PackConfig(repo);
		}
		pconfig.SetPrunePreserved(prunePreserved);
		return this;
	}

	/*
	 * Set the gc configuration
	 *
	 * @param gcConfig
	 *            the gc configuration
	 * @return {@code this}
	 * @since 7.6
	 */
	public virtual GarbageCollectCommand SetGcConfig(GcConfig gcConfig) {
		this.gcConfig = gcConfig;
		return this;
	}

	public override Properties Call() {
		CheckCallable();
		try {
			if (repo is FileRepository) {
				GC gc = new GC((FileRepository)repo);
				gc.SetPackConfig(pconfig);
				gc.SetProgressMonitor(monitor);
				if (this.expire != null) {
					gc.SetExpire(expire);
				}
				if (this.packKeptObjects != null) {
					gc.SetPackKeptObjects(packKeptObjects.BooleanValue());
				}
				gc.SetGcConfig(gcConfig);
				try {
					gc.Gc().Get();
					return ToProperties(gc.GetStatistics());
				}
				catch (ParseException e) {
					throw new JGitInternalException(JGitText.Get().gcFailed, e);
				}
				catch (System.Threading.ThreadInterruptedException e) {
					throw new JGitInternalException(JGitText.Get().gcFailed, e);
				}
				catch (ExecutionException e) {
					throw new JGitInternalException(JGitText.Get().gcFailed, e);
				}
			}
			else if (repo is DfsRepository) {
				DfsGarbageCollector gc = new DfsGarbageCollector((DfsRepository)repo);
				gc.SetPackConfig(pconfig);
				gc.Pack(monitor);
				return new Properties();
			}
			else {
				throw new System.NotSupportedException(MessageFormat.Format(JGitText.Get().unsupportedGC, repo.GetType().ToString()));
			}
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().gcFailed, e);
		}
	}

	/*
	 * Computes and returns the repository statistics.
	 *
	 * @return the repository statistics
	 * @throws org.eclipse.jgit.api.errors.GitAPIException
	 *             thrown if the repository statistics cannot be computed
	 * @since 3.0
	 */
	public virtual Properties GetStatistics() {
		try {
			if (repo is FileRepository) {
				GC gc = new GC((FileRepository)repo);
				return ToProperties(gc.GetStatistics());
			}
			return new Properties();
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException(JGitText.Get().couldNotGetRepoStatistics, e);
		}
	}

	private static Properties ToProperties(GC.RepoStatistics stats) {
		Properties p = new Properties();
		p.Put("numberOfBitmaps", stats.numberOfBitmaps);
		//$NON-NLS-1$
		p.Put("numberOfLooseObjects", stats.numberOfLooseObjects);
		//$NON-NLS-1$
		p.Put("numberOfLooseRefs", stats.numberOfLooseRefs);
		//$NON-NLS-1$
		p.Put("numberOfPackedObjects", stats.numberOfPackedObjects);
		//$NON-NLS-1$
		p.Put("numberOfPackedRefs", stats.numberOfPackedRefs);
		//$NON-NLS-1$
		p.Put("numberOfPackFiles", stats.numberOfPackFiles);
		//$NON-NLS-1$
		p.Put("sizeOfLooseObjects", stats.sizeOfLooseObjects);
		//$NON-NLS-1$
		p.Put("sizeOfPackedObjects", stats.sizeOfPackedObjects);
		//$NON-NLS-1$
		return p;
	}
}
