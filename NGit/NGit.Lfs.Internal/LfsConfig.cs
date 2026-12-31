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

/// <summary>Encapsulate access to the <c>.lfsconfig</c>.</summary>
/// <seealso href="https://github.com/git-lfs/git-lfs/blob/main/docs/man/git-lfs-config.5.ronn"/>
/// <remarks>
/// <para>
/// According to the git lfs documentation the order to find the
/// <c>.lfsconfig</c> file is:
/// </para>
/// <list type="number">
/// <item><description>in the root of the working tree</description></item>
/// <item><description>in the index</description></item>
/// <item><description>in the HEAD; for bare repositories this is the only place that is
/// searched</description></item>
/// </list>
/// <para>
/// Values from the <c>.lfsconfig</c> are used only if not specified in another
/// git config file to allow local override without modifiction of a committed
/// file.
/// </para>
/// </remarks>
public class LfsConfig {
	private Repository db;

	private Config @delegate;

	/// <summary>Create a new instance of the LfsConfig.</summary>
	/// <param name="db">the associated repo</param>
	public LfsConfig(Repository db) {
		this.db = db;
	}

	/// <summary>Getter for the delegate to allow lazy initialization.</summary>
	/// <returns>the delegate <see cref="Config"/></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Config GetDelegate() {
		if (@delegate == null) {
			@delegate = this.Load();
		}
		return @delegate;
	}

	/// <summary>
	/// Read the .lfsconfig file from the repository
	///
	/// An empty config is returned be empty if no lfs config exists.
	/// </summary>
	/// <returns>The loaded lfs config</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Config Load() {
		Config result = null;
		if (!db.IsBare) {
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

	/// <summary>
	/// Try to read the lfs config from a file called .lfsconfig at the top level
	/// of the working tree.
	/// </summary>
	/// <returns>the config, or <c>null</c></returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Config LoadFromWorkingTree() {
		File lfsConfig = db.FS.Resolve(db.WorkTree, Constants.DOT_LFS_CONFIG);
		if (lfsConfig.IsFile()) {
			FileBasedConfig config = new FileBasedConfig(lfsConfig, db.FS);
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

	/// <summary>
	/// Try to read the lfs config from an entry called .lfsconfig contained in
	/// the index.
	/// </summary>
	/// <returns>the config, or <c>null</c> if the entry does not exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Config LoadFromIndex() {
		try {
			DirCacheEntry entry = db.ReadDirCache().GetEntry(Constants.DOT_LFS_CONFIG);
			if (entry != null) {
				return new BlobBasedConfig(null, db, entry.ObjectId);
			}
		}
		catch (ConfigInvalidException e) {
			throw new LfsConfigInvalidException(LfsText.Get().dotLfsConfigReadFailed, e);
		}
		return null;
	}

	/// <summary>
	/// Try to read the lfs config from an entry called .lfsconfig contained in
	/// the head revision.
	/// </summary>
	/// <returns>the config, or <c>null</c> if the file does not exist</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	private Config LoadFromHead() {
		try {
			using (RevWalk revWalk = new RevWalk(db))
			{
				ObjectId headCommitId = db.Resolve(global::NGit.Constants.HEAD);
				if (headCommitId == null) {
					return null;
				}
				RevCommit commit = revWalk.ParseCommit(headCommitId);
				RevTree tree = commit.Tree;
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

	/// <summary>Create an empty config as fallback to avoid null pointer checks.</summary>
	/// <returns>an empty config</returns>
	private Config EmptyConfig() {
		return new Config();
	}

	/// <summary>
	/// Get string value or null if not found.
	///
	/// First tries to find the value in the git config files. If not found tries
	/// to find data in .lfsconfig.
	/// </summary>
	/// <param name="section">the section</param>
	/// <param name="subsection">the subsection for the value</param>
	/// <param name="name">the key name</param>
	/// <returns>a String value from the config, <c>null</c> if not found</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetString(string section, string subsection, string name) {
		string result = db.GetConfig().GetString(section, subsection, name);
		if (result == null) {
			result = GetDelegate().GetString(section, subsection, name);
		}
		return result;
	}
}
