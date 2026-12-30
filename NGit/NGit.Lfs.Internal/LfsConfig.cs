/*
 * Copyright (C) 2022, Matthias Fromme <mfromme@dspace.de>
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Lfs.Internal;

using Sharpen;
using BlobBasedConfig = NGit.BlobBasedConfig;
using Config = NGit.Config;
using ConfigInvalidException = NGit.Errors.ConfigInvalidException;
using Constants = NGit.Lfs.Lib.Constants;
using DirCacheEntry = NGit.Dircache.DirCacheEntry;
using FileBasedConfig = NGit.Storage.File.FileBasedConfig;
using LfsConfigInvalidException = NGit.Lfs.Errors.LfsConfigInvalidException;
using ObjectId = NGit.ObjectId;
using Repository = NGit.Repository;
using RevCommit = NGit.Revwalk.RevCommit;
using RevTree = NGit.Revwalk.RevTree;
using RevWalk = NGit.Revwalk.RevWalk;
using TreeWalk = NGit.Treewalk.TreeWalk;

/*
 * Encapsulate access to the {@code .lfsconfig}.
 * <p>
 * According to the git lfs documentation the order to find the
 * {@code .lfsconfig} file is:
 * </p>
 * <ol>
 * <li>in the root of the working tree</li>
 * <li>in the index</li>
 * <li>in the HEAD; for bare repositories this is the only place that is
 * searched</li>
 * </ol>
 * <p>
 * Values from the {@code .lfsconfig} are used only if not specified in another
 * git config file to allow local override without modifiction of a committed
 * file.
 * </p>
 *
 * @see <a href=
 *      "https://github.com/git-lfs/git-lfs/blob/main/docs/man/git-lfs-config.5.ronn">Configuration
 *      options for git-lfs</a>
 */
public class LfsConfig {
	private Repository db;

	private Config @delegate;

	/*
	 * Create a new instance of the LfsConfig.
	 *
	 * @param db
	 *            the associated repo
	 */
	public LfsConfig(Repository db) {
		this.db = db;
	}

	/*
	 * Getter for the delegate to allow lazy initialization.
	 *
	 * @return the delegate {@link Config}
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Config GetDelegate() {
		if (@delegate == null) {
			@delegate = this.Load();
		}
		return @delegate;
	}

	/*
	 * Read the .lfsconfig file from the repository
	 *
	 * An empty config is returned be empty if no lfs config exists.
	 *
	 * @return The loaded lfs config
	 *
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Config Load() {
		Config result = null;
		if (!db.IsBare()) {
			result = LoadFromWorkingTree();
			if (result == null) {
				result = LoadFromIndex();
			}
		}
		if (result == null) {
			result = LoadFromHead();
		}
		if (result == null) {
			result = EmptyConfig();
		}
		return result;
	}

	/*
	 * Try to read the lfs config from a file called .lfsconfig at the top level
	 * of the working tree.
	 *
	 * @return the config, or <code>null</code>
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Config LoadFromWorkingTree() {
		File lfsConfig = db.GetFS().Resolve(db.GetWorkTree(), Constants.DOT_LFS_CONFIG);
		if (lfsConfig.IsFile()) {
			FileBasedConfig config = new FileBasedConfig(lfsConfig, db.GetFS());
			try {
				config.Load();
				return config;
			}
			catch (ConfigInvalidException e) {
				throw new LfsConfigInvalidException(LfsText.Get().dotLfsConfigReadFailed, e);
			}
		}
		return null;
	}

	/*
	 * Try to read the lfs config from an entry called .lfsconfig contained in
	 * the index.
	 *
	 * @return the config, or <code>null</code> if the entry does not exist
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Config LoadFromIndex() {
		try {
			DirCacheEntry entry = db.ReadDirCache().GetEntry(Constants.DOT_LFS_CONFIG);
			if (entry != null) {
				return new BlobBasedConfig(null, db, entry.GetObjectId());
			}
		}
		catch (ConfigInvalidException e) {
			throw new LfsConfigInvalidException(LfsText.Get().dotLfsConfigReadFailed, e);
		}
		return null;
	}

	/*
	 * Try to read the lfs config from an entry called .lfsconfig contained in
	 * the head revision.
	 *
	 * @return the config, or <code>null</code> if the file does not exist
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private Config LoadFromHead() {
		try {
			using (RevWalk revWalk = new RevWalk(db))
			{
				ObjectId headCommitId = db.Resolve(global::NGit.Constants.HEAD);
				if (headCommitId == null) {
					return null;
				}
				RevCommit commit = revWalk.ParseCommit(headCommitId);
				RevTree tree = commit.GetTree();
				TreeWalk treewalk = TreeWalk.ForPath(db, Constants.DOT_LFS_CONFIG, tree);
				if (treewalk != null) {
					return new BlobBasedConfig(null, db, treewalk.GetObjectId(0));
				}
			}
		}
		catch (ConfigInvalidException e) {
			throw new LfsConfigInvalidException(LfsText.Get().dotLfsConfigReadFailed, e);
		}
		return null;
	}

	/*
	 * Create an empty config as fallback to avoid null pointer checks.
	 *
	 * @return an empty config
	 */
	private Config EmptyConfig() {
		return new Config();
	}

	/*
	 * Get string value or null if not found.
	 *
	 * First tries to find the value in the git config files. If not found tries
	 * to find data in .lfsconfig.
	 *
	 * @param section
	 *            the section
	 * @param subsection
	 *            the subsection for the value
	 * @param name
	 *            the key name
	 * @return a String value from the config, <code>null</code> if not found
	 * @throws IOException
	 *             if an IO error occurred
	 */
	public virtual string GetString(string section, string subsection, string name) {
		string result = db.GetConfig().GetString(section, subsection, name);
		if (result == null) {
			result = GetDelegate().GetString(section, subsection, name);
		}
		return result;
	}
}
