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
using GitAPIException = NGit.Api.Errors.GitAPIException;
using GitDateParser = NGit.Util.GitDateParser;
using GitTimeParser = NGit.Util.GitTimeParser;
using IProgressMonitor = NGit.IProgressMonitor;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using JGitText = NGit.Internal.JGitText;
using PackConfig = NGit.Storage.Pack.PackConfig;
using StoredConfig = NGit.StoredConfig;

/// <summary>
/// A class used to execute a <c>gc</c> command. It has setters for all
/// supported options and arguments of this command and a <c>call()</c> method
/// to finally execute the command. Each instance of this class should only be
/// used for one invocation of the command (means: one call to <c>call()</c>)
/// </summary>
/// <seealso href="http://www.kernel.org/pub/software/scm/git/docs/git-gc.html"/>
public class GarbageCollectCommand : GitCommand<Properties> {
	/// <summary>
	/// Default value of maximum delta chain depth during aggressive garbage
	/// collection:
	/// </summary>
	[Sharpen.JavaName("DEFAULT_GC_AGGRESSIVE_DEPTH")] public const int DefaultGcAggressiveDepth = 250;

	/// <summary>
	/// Default window size during packing during aggressive garbage collection:
	/// *
	/// </summary>
	[Sharpen.JavaName("DEFAULT_GC_AGGRESSIVE_WINDOW")] public const int DefaultGcAggressiveWindow = 250;

	private IProgressMonitor monitor;

	private Instant expire;

	private PackConfig pconfig;

	private bool? packKeptObjects;

	private GcConfig gcConfig;

	/// <summary>Constructor for GarbageCollectCommand.</summary>
	/// <param name="repo">a <see cref="global::NGit.Repository"/> object.</param>
	protected internal GarbageCollectCommand(global::NGit.Repository repo) : base(repo) {
		pconfig = new PackConfig(repo);
		gcConfig = repo.GetConfig().Get<GcConfig>(GcConfig.Key);
	}

	/// <summary>Set progress monitor</summary>
	/// <param name="monitor">a progress monitor</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetProgressMonitor(IProgressMonitor monitor) {
		this.monitor = monitor;
		return this;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified after <c>expire</c> will not be pruned. Only
	/// older objects may be pruned. If set to null then every object is a
	/// candidate for pruning. Use <see cref="GitDateParser"/> to
	/// parse time formats used by git gc.
	/// </summary>
	/// <param name="expire">minimal age of objects to be pruned.</param>
	/// <returns>this instance</returns>
	/// <remarks>Deprecated. use <see cref="GarbageCollectCommand.SetExpire"/> instead</remarks>
	public virtual GarbageCollectCommand SetExpire(Date expire) {
		if (expire != null) {
			this.expire = expire.ToInstant();
		}
		return this;
	}

	/// <summary>
	/// During gc() or prune() each unreferenced, loose object which has been
	/// created or modified after <c>expire</c> will not be pruned. Only
	/// older objects may be pruned. If set to null then every object is a
	/// candidate for pruning. Use <see cref="GitTimeParser"/> to
	/// parse time formats used by git gc.
	/// </summary>
	/// <param name="expire">minimal age of objects to be pruned.</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetExpire(Instant expire) {
		this.expire = expire;
		return this;
	}

	/// <summary>
	/// Whether to use aggressive mode or not. If set to true JGit behaves more
	/// similar to native git's "git gc --aggressive". If set to
	/// <c>true</c> compressed objects found in old packs are not reused
	/// but every object is compressed again. Configuration variables pack.window
	/// and pack.depth are set to 250 for this GC.
	/// </summary>
	/// <param name="aggressive">whether to turn on or off aggressive mode</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetAggressive(bool aggressive) {
		if (aggressive) {
			StoredConfig repoConfig = repo.GetConfig();
			pconfig.DeltaSearchWindowSize = repoConfig.GetInt(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyAggressiveWindow, DefaultGcAggressiveWindow);
			pconfig.MaxDeltaDepth = repoConfig.GetInt(ConfigConstants.ConfigGcSection, ConfigConstants.ConfigKeyAggressiveDepth, DefaultGcAggressiveDepth);
			pconfig.IsReuseObjects = false;
		}
		else {
			pconfig = new PackConfig(repo);
		}
		return this;
	}

	/// <summary>Whether to include objects in `.keep` packs when repacking.</summary>
	/// <param name="packKeptObjects">whether to include objects in `.keep` files when repacking.</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetPackKeptObjects(bool packKeptObjects) {
		this.packKeptObjects = Boolean.ValueOf(packKeptObjects);
		return this;
	}

	/// <summary>Whether to preserve old pack files instead of deleting them.</summary>
	/// <param name="preserveOldPacks">whether to preserve old pack files</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetPreserveOldPacks(bool preserveOldPacks) {
		if (pconfig == null) {
			pconfig = new PackConfig(repo);
		}
		pconfig.IsPreserveOldPacks = preserveOldPacks;
		return this;
	}

	/// <summary>Whether to prune preserved pack files in the preserved directory.</summary>
	/// <param name="prunePreserved">whether to prune preserved pack files</param>
	/// <returns>this instance</returns>
	public virtual GarbageCollectCommand SetPrunePreserved(bool prunePreserved) {
		if (pconfig == null) {
			pconfig = new PackConfig(repo);
		}
		pconfig.PrunePreserved = prunePreserved;
		return this;
	}

	/// <summary>Set the gc configuration</summary>
	/// <param name="gcConfig">the gc configuration</param>
	/// <returns><c>this</c></returns>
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

	/// <summary>Computes and returns the repository statistics.</summary>
	/// <value>the repository statistics</value>
	/// <exception cref="GitAPIException">thrown if the repository statistics cannot be computed</exception>
	public virtual Properties Statistics {
		get {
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
